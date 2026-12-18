// ClientTransport.cs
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
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using OpenHellion.Network.Messages;
using OpenHellion.Network.Serialisation;

namespace OpenHellion.Network.Transport
{
	/// <summary>
	/// 	Single-connection game transport with framing for the client. Received messages queue on a socket thread and
	/// 	are handed out in <see cref="Tick" />.
	/// </summary>
	/// <remarks>
	/// 	Does not support TLS. Insipred by WatsonTcp.
	/// </remarks>
	public sealed class ClientTransport
	{
		private const int DefaultTimeoutMilliseconds = 4000;

		private const int UnreliableExpiryMilliseconds = 1000;

		private const int MaxMessageSize = 16000000;

		private readonly Action<Exception> _onDisconnected;
		private Socket _client;
		private NetworkStream _connectionStream;
		private volatile bool _isConnectionOpen;
		private volatile bool _disconnectPending;
		private bool _disconnectRaised;
		private Exception _disconnectReason;

		public int ReceivedCount;
		public int DroppedCount;

		private readonly ConcurrentQueue<(NetworkData Data, DateTime ReceivedUtc)> _inboundQueue = new ConcurrentQueue<(NetworkData, DateTime)>();

		private readonly ConcurrentQueue<Exception> _malformedMessages = new ConcurrentQueue<Exception>();

		private readonly ConcurrentQueue<(NetworkData Data, Exception Reason)> _unserialisableMessages = new ConcurrentQueue<(NetworkData, Exception)>();

		private readonly BlockingCollection<NetworkData> _outboundQueue = new BlockingCollection<NetworkData>();

		// Requests awaiting a matching sync response from the server, keyed by conversation.
		private readonly ConcurrentDictionary<Guid, PendingRequest> _pendingRequests = new ConcurrentDictionary<Guid, PendingRequest>();

		private readonly CancellationTokenSource _cancellationToken = new CancellationTokenSource();

		private sealed class PendingRequest
		{
			public TaskCompletionSource<NetworkData> Completion;
			public DateTime ExpiresUtc;
		}

		public ClientTransport(Action<Exception> onDisconnected)
		{
			_onDisconnected = onDisconnected;
		}

		/// <summary>
		/// 	Establish a connection to a specified game server.
		/// </summary>
		public async Task Connect(string host, int port)
		{
			IPAddress[] hostAddresses = Array.FindAll(await Dns.GetHostAddressesAsync(host), address => address.AddressFamily == AddressFamily.InterNetwork);
			if (hostAddresses.Length == 0)
			{
				throw new SocketException((int)SocketError.HostNotFound);
			}

			_client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
			{
				Blocking = true
			};

			await _client.ConnectAsync(hostAddresses, port);

			_connectionStream = new NetworkStream(_client, true);
			_isConnectionOpen = true;

			CancellationToken token = _cancellationToken.Token;
			_ = Task.Run(() => ListenLoop(token));
			NetworkStream stream = _connectionStream;
			new Thread(() => WriteLoop(stream, token)) { IsBackground = true, Name = "ClientTransport writer" }.Start();
		}

		private async Task ListenLoop(CancellationToken token)
		{
			while (_isConnectionOpen)
			{
				try
				{
					NetworkData networkData = await ProtoSerialiser.Unpack(_connectionStream, MaxMessageSize, token);
					_inboundQueue.Enqueue((networkData, DateTime.UtcNow));
				}
				catch (OperationCanceledException)
				{
					// Expected when the connection is being torn down.
					break;
				}
				catch (Exception ex) when (ex is ArgumentException || ex is InvalidDataException)
				{
					// Malformed or oversized message; log it and keep listening.
					_malformedMessages.Enqueue(ex);
				}
				catch (Exception ex)
				{
					// Connection reset (IOException/SocketException) or closed by the remote host.
					CloseConnection(ex);
					break;
				}
			}
		}

		private void WriteLoop(NetworkStream stream, CancellationToken token)
		{
			using MemoryStream batch = new MemoryStream();
			try
			{
				while (_outboundQueue.TryTake(out NetworkData data, Timeout.Infinite, token))
				{
					batch.SetLength(0);
					do
					{
						try
						{
							byte[] packedData = ProtoSerialiser.Pack(data);
							batch.Write(packedData, 0, packedData.Length);
						}
						catch (Exception ex)
						{
							_unserialisableMessages.Enqueue((data, ex));
						}
					}
					while (_outboundQueue.TryTake(out data));

					if (batch.Length > 0)
					{
						stream.Write(batch.GetBuffer(), 0, (int)batch.Length);
					}
				}

				CloseConnection(null);
			}
			catch (OperationCanceledException)
			{
				// The connection was closed elsewhere.
			}
			catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
			{
				CloseConnection(ex);
			}
		}

		/// <summary>
		/// 	Dispatch everything received since the last tick on the main thread.
		/// </summary>
		public void Tick(Action<NetworkData> dispatchEvent, Action<NetworkData, TimeSpan> onExpiredMessage, Action<Exception> onMalformedMessage,
			Action<NetworkData, Exception> onUnserialisableMessage, Action<Guid> onInvalidSyncResponseMessage)
		{
			while (_malformedMessages.TryDequeue(out Exception malformedMessage))
			{
				onMalformedMessage(malformedMessage);
			}

			while (_unserialisableMessages.TryDequeue(out (NetworkData Data, Exception Reason) unserialisable))
			{
				onUnserialisableMessage(unserialisable.Data, unserialisable.Reason);
				if (unserialisable.Data.SyncRequest && _pendingRequests.TryRemove(unserialisable.Data.ConversationGuid, out PendingRequest pending))
				{
					pending.Completion.TrySetException(unserialisable.Reason);
				}
			}

			while (_inboundQueue.TryDequeue(out (NetworkData Data, DateTime ReceivedUtc) received))
			{
				NetworkData data = received.Data;
				if (data.SyncResponse)
				{
					if (_pendingRequests.TryRemove(data.ConversationGuid, out PendingRequest pending))
					{
						pending.Completion.TrySetResult(data);
					}
					else
					{
						onInvalidSyncResponseMessage(data.ConversationGuid);
					}
				}
				else if (data.ExpirationUtc == default || received.ReceivedUtc <= data.ExpirationUtc)
				{
					dispatchEvent(data);
				}
				else
				{
					DroppedCount++;
					onExpiredMessage(data, received.ReceivedUtc - data.ExpirationUtc);
				}

				ReceivedCount++;
			}

			// Fail pending request on the main thread so their
			// awaiting callers resume here rather than on a socket thread.
			if (!_pendingRequests.IsEmpty)
			{
				foreach (var entry in _pendingRequests)
				{
					if (_disconnectPending)
					{
						if (_pendingRequests.TryRemove(entry.Key, out PendingRequest pending))
						{
							pending.Completion.TrySetResult(null);
						}
					}
					else if (DateTime.UtcNow >= entry.Value.ExpiresUtc && _pendingRequests.TryRemove(entry.Key, out PendingRequest pending))
					{
						pending.Completion.TrySetException(new TimeoutException("A response to a synchronous request was not received within the timeout window."));
					}
				}
			}

			// Notify game code of a disconnect on the main thread.
			if (_disconnectPending && !_disconnectRaised)
			{
				_disconnectRaised = true;
				_onDisconnected(_disconnectReason);
			}
		}

		public void Send(NetworkData data, Delivery delivery = Delivery.Reliable)
		{
			if (!_isConnectionOpen || _outboundQueue.IsAddingCompleted)
			{
				return;
			}

			data.ExpirationUtc = delivery == Delivery.Unreliable ? DateTime.UtcNow.AddMilliseconds(UnreliableExpiryMilliseconds) : default;
			_outboundQueue.Add(data);
		}

		public Task<NetworkData> SendReceiveAsync(NetworkData data, int timeoutMilliseconds = DefaultTimeoutMilliseconds)
		{
			if (!_isConnectionOpen || _outboundQueue.IsAddingCompleted)
			{
				return Task.FromResult<NetworkData>(null);
			}

			data.SyncRequest = true;
			data.ExpirationUtc = default;

			PendingRequest pending = new PendingRequest
			{
				Completion = new TaskCompletionSource<NetworkData>(),
				ExpiresUtc = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds)
			};
			_pendingRequests[data.ConversationGuid] = pending;
			_outboundQueue.Add(data);

			return pending.Completion.Task;
		}

		public void Disconnect()
		{
			_outboundQueue.CompleteAdding();
		}

		public void DisconnectImmediate()
		{
			_isConnectionOpen = false;
			_connectionStream?.Close();
			_cancellationToken.Cancel();
		}

		private void CloseConnection(Exception reason)
		{
			if (!_isConnectionOpen)
			{
				return;
			}

			_isConnectionOpen = false;
			_disconnectReason = reason;
			_disconnectPending = true;
			try
			{
				_client?.Shutdown(SocketShutdown.Both);
			}
			catch (SocketException)
			{
				// Ignored.
			}
			finally
			{
				_connectionStream?.Close();
			}
			_cancellationToken.Cancel();
			_client = null;
			_connectionStream = null;
		}
	}
}
