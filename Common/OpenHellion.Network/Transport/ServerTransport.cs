// ServerTransport.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// Inspiration taken from WatsonTcp.
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using OpenHellion.Network.Messages;
using OpenHellion.Network.Serialisation;

namespace OpenHellion.Network.Transport
{
	/// <summary>
	/// 	Multi-connection game transport with framing for the server. Messages from all clients queue up and are dispatched in <see cref="Tick" /> and outgoing messages queue per client and are written in <see cref="Flush" />.
	/// </summary>
	/// <remarks>
	/// 	Needs TLS support. Insipred by WatsonTcp.
	/// </remarks>
	public sealed class ServerTransport
	{
		private const int UnreliableExpiryMilliseconds = 1000;

		private const int MaxMessageSize = 16000000;

		private const int MaxLogInRequestSize = 4096;

		private const int LoginTimeoutMilliseconds = 10000;

		// How long a closing socket keeps reading before it is forced shut.
		private const int CloseTimeoutMilliseconds = 500;

		private const int ListenBacklog = int.MaxValue;

		private readonly ConcurrentDictionary<long, ConnectionData> _connections = new ConcurrentDictionary<long, ConnectionData>();

		private readonly ConcurrentQueue<(long Guid, NetworkData Data)> _received = new ConcurrentQueue<(long, NetworkData)>();

		private readonly ConcurrentQueue<(long Guid, Exception Reason)> _disconnectQueue = new ConcurrentQueue<(long, Exception)>();

		private readonly ConcurrentQueue<(Socket Socket, NetworkStream Stream, LogInRequest Request)> _pendingLogins = new ConcurrentQueue<(Socket, NetworkStream, LogInRequest)>();

		private Socket _server;

		private readonly Func<LogInRequest, EndPoint, long[], Task<(long Guid, LogInResponse Response)>> _onLogin;

		private readonly Func<int> _maxConnections;

		private readonly Func<long, Exception, Task> _onDisconnected;

		private readonly Action<EndPoint, string> _onConnectionRejected;

		private readonly Action<long, Exception> _onMessageDiscarded;

		private readonly Action<long, Exception> _onError;

		public int ReceivedCount;

		public int SentCount;

		private readonly CancellationTokenSource _mainCancellationToken = new CancellationTokenSource();

		public int Connections => _connections.Count;

		private struct ConnectionData
		{
			internal Socket Socket;
			internal NetworkStream Stream;
			internal CancellationTokenSource CancellationToken;
			internal ConcurrentQueue<NetworkData> Outbound;
		}

		public ServerTransport(Func<LogInRequest, EndPoint, long[], Task<(long Guid, LogInResponse Response)>> onLogin, Func<int> maxConnections,
			Func<long, Exception, Task> onDisconnected, Action<EndPoint, string> onConnectionRejected,
			Action<long, Exception> onMessageDiscarded, Action<long, Exception> onError)
		{
			_onLogin = onLogin;
			_maxConnections = maxConnections;
			_onDisconnected = onDisconnected;
			_onConnectionRejected = onConnectionRejected;
			_onMessageDiscarded = onMessageDiscarded;
			_onError = onError;
		}

		public void Start(int port)
		{
			_server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
			{
				Blocking = true,
			};
			_server.Bind(new IPEndPoint(IPAddress.Any, port));
			_server.Listen(ListenBacklog);

			CancellationToken token = _mainCancellationToken.Token;
			Task.Run(() => AcceptConnections(token));
		}

		private async Task AcceptConnections(CancellationToken token)
		{
			while (!token.IsCancellationRequested)
			{
				Socket handler;
				try
				{
					await Task.Delay(5, token);
					handler = await _server.AcceptAsync();
				}
				catch (Exception ex) when (ex is OperationCanceledException || ex is ObjectDisposedException || ex is SocketException)
				{
					break;
				}

				_ = ReadLoginRequest(handler, token);
			}
		}

		private async Task ReadLoginRequest(Socket socket, CancellationToken serverToken)
		{
			EndPoint remoteEndPoint = socket.RemoteEndPoint;
			NetworkStream stream = null;
			using var loginDeadline = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
			loginDeadline.CancelAfter(LoginTimeoutMilliseconds);
			string rejectionReason;
			try
			{
				stream = new NetworkStream(socket, true);
				NetworkData firstMessage = await ProtoSerialiser.Unpack(stream, MaxLogInRequestSize, loginDeadline.Token);
				if (firstMessage is LogInRequest request)
				{
					_pendingLogins.Enqueue((socket, stream, request));
					return;
				}

				rejectionReason = $"First message was {firstMessage?.GetType().Name ?? "empty"}, not a login request.";
			}
			catch (OperationCanceledException)
			{
				rejectionReason = serverToken.IsCancellationRequested
					? "Server is stopping."
					: $"No login request within {LoginTimeoutMilliseconds / 1000} s.";
			}
			catch (Exception ex)
			{
				rejectionReason = $"Login request could not be read: {ex.Message}";
			}

			_onConnectionRejected(remoteEndPoint, rejectionReason);
			CloseSocket(socket, stream);
		}

		private async Task LoginEnd(Socket socket, NetworkStream stream, NetworkData response)
		{
			try
			{
				byte[] packedResponse = ProtoSerialiser.Pack(response);
				using var writeDeadline = new CancellationTokenSource(LoginTimeoutMilliseconds);
				await stream.WriteAsync(packedResponse, 0, packedResponse.Length, writeDeadline.Token);
			}
			catch (Exception ex) when (ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException)
			{
			}
			finally
			{
				CloseSocket(socket, stream);
			}
		}

		private static void CloseSocket(Socket handler, NetworkStream stream)
		{
			try
			{
				handler.Shutdown(SocketShutdown.Both);
			}
			catch (SocketException)
			{
			}
			finally
			{
				if (stream != null)
				{
					stream.Close();
				}
				else
				{
					handler.Close();
				}
			}
		}

		private async Task ReceiveMessages(long guid, ConnectionData data)
		{
			while (true)
			{
				try
				{
					NetworkData networkData = await ProtoSerialiser.Unpack(data.Stream, MaxMessageSize, data.CancellationToken.Token);
					networkData.Sender = guid;

					if (networkData.ExpirationUtc == default || DateTime.UtcNow <= networkData.ExpirationUtc)
					{
						_received.Enqueue((guid, networkData));
					}
					else
					{
						_onMessageDiscarded(guid, new TimeoutException("Expired; the loop is behind, or the clocks disagree."));
					}
				}
				catch (Exception ex) when (ex is ArgumentException || ex is InvalidDataException)
				{
					// The frame was whole, so the connection is still in sync; only this message is lost.
					_onMessageDiscarded(guid, ex);
				}
				catch (ObjectDisposedException)
				{
					// Our own Disconnect closed the stream; nothing to report.
					break;
				}
				catch (Exception ex)
				{
					// Connection reset (IOException/SocketException) or closed by the remote host.
					CloseConnection(guid, ex);
					break;
				}
			}
		}

		public async Task Tick(Func<NetworkData, Task> invoke, Func<NetworkData, Task<NetworkData>> answerSyncRequest)
		{
			while (_pendingLogins.TryDequeue(out var pendingLogIn))
			{
				EndPoint remoteEndPoint = pendingLogIn.Socket.RemoteEndPoint;
				long guid = 0;
				LogInResponse response = new LogInResponse { Status = NetworkData.MessageStatus.Failure };
				if (_connections.Count >= _maxConnections())
				{
					_onConnectionRejected(remoteEndPoint, "Maximum number of players exceeded.");
				}
				else
				{
					try
					{
						(guid, response) = await _onLogin(pendingLogIn.Request, remoteEndPoint, _connections.Keys.ToArray());
					}
					catch (Exception ex)
					{
						_onConnectionRejected(remoteEndPoint, $"Login failed: {ex}");
					}
				}

				response.SyncResponse = true;
				response.ConversationGuid = pendingLogIn.Request.ConversationGuid;

				if (guid != 0)
				{
					var connection = new ConnectionData
					{
						Socket = pendingLogIn.Socket,
						Stream = pendingLogIn.Stream,
						CancellationToken = CancellationTokenSource.CreateLinkedTokenSource(_mainCancellationToken.Token),
						Outbound = new ConcurrentQueue<NetworkData>()
					};

					if (_connections.TryAdd(guid, connection))
					{
						Send(guid, response);
						_ = Task.Run(() => ReceiveMessages(guid, connection));
						continue;
					}

					_onConnectionRejected(remoteEndPoint, "Got connection with guid already logged in.");
					connection.CancellationToken.Dispose();
					response.Status = NetworkData.MessageStatus.Failure;
				}

				_ = LoginEnd(pendingLogIn.Socket, pendingLogIn.Stream, response);
			}

			while (_received.TryDequeue(out var received))
			{
				Interlocked.Increment(ref ReceivedCount);
				try
				{
					if (received.Data.SyncRequest)
					{
						NetworkData response = await answerSyncRequest(received.Data);
						response.ConversationGuid = received.Data.ConversationGuid;
						response.SyncResponse = true;
						Send(received.Guid, response);
					}
					else
					{
						await invoke(received.Data);
					}
				}
				catch (Exception ex)
				{
					_onError(received.Guid, ex);
					if (received.Data.SyncRequest)
					{
						Send(received.Guid, new NetworkData
						{
							Status = NetworkData.MessageStatus.Internal,
							ConversationGuid = received.Data.ConversationGuid,
							SyncResponse = true
						});
					}
				}
			}

			while (_disconnectQueue.TryDequeue(out var disconnected))
			{
				try
				{
					await _onDisconnected(disconnected.Guid, disconnected.Reason);
				}
				catch (Exception ex)
				{
					_onError(disconnected.Guid, ex);
				}
			}
		}

		public void Send(long guid, NetworkData data, Delivery delivery = Delivery.Reliable)
		{
			if (_connections.TryGetValue(guid, out var connectionData))
			{
				data.ExpirationUtc = delivery == Delivery.Unreliable ? DateTime.UtcNow.AddMilliseconds(UnreliableExpiryMilliseconds) : default;
				connectionData.Outbound.Enqueue(data);
			}
		}

		public void SendToAll(NetworkData data, long skipPlayerGuid = 0L, Delivery delivery = Delivery.Reliable)
		{
			data.ExpirationUtc = delivery == Delivery.Unreliable ? DateTime.UtcNow.AddMilliseconds(UnreliableExpiryMilliseconds) : default;
			foreach (var connection in _connections)
			{
				if (connection.Key != skipPlayerGuid)
				{
					connection.Value.Outbound.Enqueue(data);
				}
			}
		}

		public async Task PrioritySend(long guid, NetworkData data)
		{
			if (!_connections.TryGetValue(guid, out var connectionData))
			{
				_onMessageDiscarded(guid, new InvalidOperationException($"Priority {data.GetType().Name} to a disconnected client."));
				return;
			}

			while (connectionData.Outbound.TryDequeue(out _))
			{
			}

			data.ExpirationUtc = default;

			byte[] packedData;
			try
			{
				packedData = ProtoSerialiser.Pack(data);
			}
			catch (Exception ex)
			{
				_onError(guid, new InvalidOperationException($"Dropping a priority {data.GetType().Name} for client {guid} that could not be serialised.", ex));
				return;
			}

			try
			{
				await connectionData.Stream.WriteAsync(packedData, 0, packedData.Length, connectionData.CancellationToken.Token).ConfigureAwait(false);
				Interlocked.Increment(ref SentCount);
			}
			catch (Exception ex) when (ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException)
			{
				CloseConnection(guid, ex);
			}
		}

		public Task Flush()
		{
			return Task.WhenAll(_connections.ToArray().Select(connection => FlushConnection(connection.Key, connection.Value)));
		}

		private async Task FlushConnection(long guid, ConnectionData connection)
		{
			if (connection.Outbound.IsEmpty)
			{
				return;
			}

			using MemoryStream batch = new MemoryStream();
			while (connection.Outbound.TryDequeue(out NetworkData data))
			{
				byte[] packedData;
				try
				{
					packedData = ProtoSerialiser.Pack(data);
				}
				catch (Exception ex)
				{
					_onError(guid, new InvalidOperationException($"Dropping a {data.GetType().Name} for client {guid} that could not be serialised.", ex));
					continue;
				}
				batch.Write(packedData, 0, packedData.Length);
				Interlocked.Increment(ref SentCount);
			}

			try
			{
				await connection.Stream.WriteAsync(batch.GetBuffer(), 0, (int)batch.Length, connection.CancellationToken.Token).ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException)
			{
				CloseConnection(guid, ex);
			}
		}

		public bool IsConnected(long guid)
		{
			return _connections.ContainsKey(guid);
		}

		public long[] ConnectedGuids()
		{
			return _connections.Keys.ToArray();
		}

		// Disconnect a client with the provided id.
		public void Disconnect(long guid)
		{
			CloseConnection(guid, null);
		}

		/// <summary>
		/// 	Disconnects all clients.
		/// </summary>
		public void DisconnectAll()
		{
			foreach (long guid in _connections.Keys.ToArray())
			{
				CloseConnection(guid, null);
			}
		}

		public void Stop()
		{
			_mainCancellationToken.Cancel();
			DisconnectAll();
			_server.Close();
		}

		private void CloseConnection(long guid, Exception reason)
		{
			if (!_connections.TryRemove(guid, out ConnectionData connection))
			{
				return;
			}

			_disconnectQueue.Enqueue((guid, reason));
			connection.CancellationToken.Cancel();

			Task.Run(() =>
			{
				try
				{
					connection.Socket.Shutdown(SocketShutdown.Send);
					connection.Socket.ReceiveTimeout = CloseTimeoutMilliseconds;

					byte[] drain = new byte[4096];
					Stopwatch drainTime = Stopwatch.StartNew();
					while (drainTime.ElapsedMilliseconds < CloseTimeoutMilliseconds && connection.Socket.Receive(drain) > 0)
					{
					}
				}
				catch (Exception)
				{
					// The peer is already gone, which is the state this was closing towards anyway.
				}
				finally
				{
					try { connection.Stream.Close(); } catch (Exception) { }
					try { connection.Socket.Close(); } catch (Exception) { }
				}
			});
		}
	}
}
