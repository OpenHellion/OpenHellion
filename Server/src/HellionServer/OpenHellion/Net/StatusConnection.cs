using System;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using OpenHellion.IO;
using OpenHellion.Math;
using OpenHellion.Network.Messages;
using ZeroGravity;
using ZeroGravity.Objects;
using OpenHellion.Network.Serialisation;
using OpenHellion.Social;

namespace OpenHellion.Net;

public class StatusConnection
{
	private const int MAX_MESSAGE_SIZE = 100000;

	private const int RequestTimeoutMilliseconds = 10000;

	// TODO not persisted (replace when social is rebuilt)
	private static readonly long ServerId = Random.Shared.NextInt64(1, long.MaxValue);

	private readonly Socket _socket;

	private Thread _listeningThread;

	public StatusConnection(Socket soc)
	{
		_socket = soc;
	}

	public void Start()
	{
		_listeningThread = new Thread(Listen)
		{
			IsBackground = true
		};
		_listeningThread.Start();
	}

	public void Stop()
	{
		_socket.Close();
	}

	private async void Listen()
	{
		try
		{
			using var requestDeadline = new CancellationTokenSource(RequestTimeoutMilliseconds);
			NetworkData data = await ProtoSerialiser.Unpack(new NetworkStream(_socket), MAX_MESSAGE_SIZE, requestDeadline.Token);
			string ipAddress = _socket.RemoteEndPoint.ToString().Split(":".ToCharArray(), 2)[0];

			switch (data)
			{
				case null:
					return;
				case ServerShutDownMessage msg:
				{
					if (Server.Instance.IsAddressAutorized(ipAddress))
					{
						Server.Restart = msg.Restrat;
						Server.CleanRestart = msg.CleanRestart;
						Server.SavePersistenceDataOnShutdown = (!Server.Restart && Server.PersistenceSaveInterval > 0.0) || (Server.Restart && !Server.CleanRestart);
						Server.IsRunning = false;
					}

					return;
				}
				case DeleteCharacterRequest dcr:
				{
					// TODO: Anyone who can reach this port could otherwise delete any character they can name.
					if (!Server.Instance.IsAddressAutorized(ipAddress))
					{
						Debug.LogInfo("Refused character deletion from unauthorized address.", ipAddress);
						return;
					}

					Server.Instance.DeleteCharacter(dcr.PlayerId);
					return;
				}
				case ServerStatusRequest ssr:
				{
					bool isPrivate = !Server.ServerPassword.IsNullOrEmpty();
					Player player = !isPrivate && ssr.PlayerId is not null
						? Server.Instance.GetPlayerFromPlayerId(ssr.PlayerId)
						: null;

					_socket.Send(await ProtoSerialiser.Pack(new ServerStatusResponse
					{
						Name = Server.ServerName,
						Description = Server.ServerDescription,
						CurrentPlayers = (short)NetworkController.Connections,
						AlivePlayers = (short)Server.Instance.AllPlayers.Count(static (Player m) => m.IsAlive),
						MaxPlayers = (short)NetworkController.MaxPlayers,
						Hash = Server.CombinedHash,
						IsPrivate = isPrivate,
						CharacterName = player?.DisplayName,
						ServerId = ServerId
					}));
					return;
				}
				case JoinInfoRequest jir:
				{
					bool passwordAccepted = Server.ServerPassword.IsNullOrEmpty() || jir.Password == Server.ServerPassword;
					Player player = passwordAccepted && jir.PlayerId is not null
						? Server.Instance.GetPlayerFromPlayerId(jir.PlayerId)
						: null;

					_socket.Send(await ProtoSerialiser.Pack(CreateJoinInfoResponse(passwordAccepted, player)));
					return;
				}
				case CreateCharacterRequest ccr:
				{
					bool passwordAccepted = Server.ServerPassword.IsNullOrEmpty() || ccr.Password == Server.ServerPassword;
					Player player = null;
					if (passwordAccepted && Guid.TryParse(ccr.PlayerId, out Guid parsedPlayerId) && ccr.CharacterData is not null && !ccr.CharacterData.DisplayName.IsNullOrEmpty())
					{
						player = Server.Instance.GetPlayerFromPlayerId(ccr.PlayerId);
						if (player is null && !UsernameRules.IsValid(ccr.Username))
						{
							Debug.LogWarning("Refused to create character, invalid username.", ccr.Username);
						}
						else if (player is null)
						{
							long guid = GUIDFactory.PlayerIdToGuid(parsedPlayerId);
							Debug.Log("Creating character.", guid, ccr.Username, ccr.CharacterData.DisplayName);
							player = await Player.CreatePlayerAsync(guid, Vector3D.Zero, QuaternionD.Identity, ccr.CharacterData.DisplayName, ccr.Username, ccr.PlayerId,
								ccr.CharacterData.Gender, ccr.CharacterData.HeadType, ccr.CharacterData.HairType);
						}
					}

					_socket.Send(await ProtoSerialiser.Pack(CreateJoinInfoResponse(passwordAccepted, player)));
					return;
				}
				case LatencyTestMessage:
					_socket.Send(await ProtoSerialiser.Pack(data));
					return;
			}
		}
		catch (OperationCanceledException)
		{
			Debug.LogWarning($"Status connection sent no request within {RequestTimeoutMilliseconds / 1000} s.", _socket.RemoteEndPoint);
		}
		catch (SocketException)
		{
			Debug.LogError("Error when trying to listen to status connection, socket failed.");
		}
		catch (Exception ex)
		{
			Debug.LogException(ex);
		}
		finally
		{
			Stop();
		}
	}

	private static JoinInfoResponse CreateJoinInfoResponse(bool passwordAccepted, Player player)
	{
		return new JoinInfoResponse
		{
			PasswordAccepted = passwordAccepted,
			CharacterData = player is null
				? null
				: new CharacterData
				{
					DisplayName = player.DisplayName,
					Gender = player.Gender,
					HeadType = player.HeadType,
					HairType = player.HairType
				},
			IsAlive = player is { IsAlive: true },
			CanContinue = player?.AuthorizedSpawnPoint is not null,
			SpawnPointsList = player is null ? null : Server.Instance.GetAvailableSpawnPoints(player)
		};
	}
}
