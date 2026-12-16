using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using OpenHellion.IO;
using ZeroGravity;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;
using OpenHellion.Network.Transport;
using OpenHellion.Social.Discovery;

namespace OpenHellion.Net;

public static class NetworkController
{
	private static readonly ServerTransport _transport;

	private static StatusConnectionListener _statusPortConnectionListener;

	private static CancellationTokenSource _lanAnnouncementCancellation;

	public static int MaxPlayers = 100;

	public static int ReceivedCount => _transport.ReceivedCount;

	public static int SentCount => _transport.SentCount;

	public static int Connections => _transport.Connections;

	static NetworkController()
	{
		_transport = new ServerTransport(OnLogin, maxConnections: () => MaxPlayers, OnDisconnected,
			OnConnectionRejected, OnMessageDiscarded, OnError);
		EventSystem.AddListener<LogOutRequest>(LogOutRequestListener);
	}

	private static async Task<(long Guid, LogInResponse Response)> OnLogin(LogInRequest request, EndPoint remoteEndPoint, long[] connectedGuids)
	{
		static (long, LogInResponse) Reject(string reason)
		{
			Debug.LogInfo("Rejected login.", reason);
			return (0, new LogInResponse { Status = NetworkData.MessageStatus.Failure });
		}

		Debug.LogInfo("Received login request.", request.PlayerId, remoteEndPoint);

		if (request.ClientHash != Server.CombinedHash)
		{
			return Reject($"client hash {request.ClientHash} does not match server hash {Server.CombinedHash}");
		}

		if (!Server.ServerPassword.IsNullOrEmpty() && request.Password != Server.ServerPassword)
		{
			return Reject("wrong server password");
		}

		if (!Guid.TryParse(request.PlayerId, out Guid parsedPlayerId))
		{
			return Reject($"player id {request.PlayerId} is not a valid guid");
		}

		long guid = GUIDFactory.PlayerIdToGuid(parsedPlayerId);
		if (connectedGuids.Contains(guid))
		{
			return Reject($"client with guid {guid} is already connected");
		}

		var player = await Server.Instance.GetConnectingPlayerAsync(guid);
		if (player is null)
		{
			return Reject($"no character exists for id {request.PlayerId}");
		}

		if (!player.PlayerReady || !player.EnvironmentReady)
		{
			player.Initialize = true;
		}

		player.ConnectToNetworkController();

		return (guid, new LogInResponse
		{
			Status = NetworkData.MessageStatus.Success,
			GUID = player.FakeGuid,
			Data = new CharacterData
			{
				DisplayName = player.DisplayName,
				Gender = player.Gender,
				HairType = player.HairType,
				HeadType = player.HeadType
			},
			ServerTime = Server.Instance.SolarSystem.CurrentTime,
			IsAlive = player.IsAlive,
			DebrisFields = Server.Instance.GetDebrisFieldsDetails(),
			ItemsIngredients = StaticData.ItemsIngredients,
			Quests = StaticData.QuestsData,
			ExposureRange = StaticData.SolarSystem.ExposureRange,
			VesselExposureValues = StaticData.SolarSystem.VesselExposureValues,
			PlayerExposureValues = StaticData.SolarSystem.PlayerExposureValues,
			VesselDecayRateMultiplier = Server.VesselDecayRateMultiplier
		});
	}

	public static void Start()
	{
		_statusPortConnectionListener = new StatusConnectionListener();
		_statusPortConnectionListener.Start(Server.StatusPort);
		_transport.Start(Server.GamePort);
		_lanAnnouncementCancellation = new CancellationTokenSource();
		LanDiscovery.Announce(Server.GamePort, Server.StatusPort, OnLanAnnouncementFailed, _lanAnnouncementCancellation.Token)
			.ContinueWith(static announcing => Debug.LogError("Stopped announcing the server on the local network.", announcing.Exception),
				TaskContinuationOptions.OnlyOnFaulted);
		Debug.Log("Started looking for connections.");
	}

	private static async Task LogOutRequestListener(NetworkData data)
	{
		await _transport.PrioritySend(data.Sender, new LogOutResponse
		{
			Sender = 0L,
			Status = NetworkData.MessageStatus.Success,
		});
		DisconnectClient(data.Sender);
	}


	public static bool HasConnectedClients => _transport.Connections > 0;

	public static Task Tick()
	{
		return _transport.Tick(EventSystem.Invoke, EventSystem.InvokeSyncRequest);
	}

	public static Task Flush()
	{
		return _transport.Flush();
	}

	/// <summary>
	/// 	Get a list of all the players on the server.
	/// </summary>
	public static Player[] GetAllConnectedPlayers()
	{
		return (from guid in _transport.ConnectedGuids() select Server.Instance.GetPlayer(guid)).ToArray();
	}

	/// <summary>
	/// 	Send data to a client with specified guid.
	/// </summary>
	/// <param name="guid">Guid of client.</param>
	/// <param name="data">Data to send.</param>
	public static Task SendAsync(long guid, NetworkData data, Delivery delivery = Delivery.Reliable)
	{
		_transport.Send(guid, data, delivery);
		return Task.CompletedTask;
	}

	/// <summary>
	/// 	Send a message to all clients.<br />
	/// 	You can choose to skip one player.
	/// </summary>
	/// <param name="data">The data to send.</param>
	/// <param name="skipPlayerGuid">Guid of a player to skip.</param>
	public static Task SendToAllAsync(NetworkData data, long skipPlayerGuid = 0L, Delivery delivery = Delivery.Reliable)
	{
		_transport.SendToAll(data, skipPlayerGuid, delivery);
		return Task.CompletedTask;
	}

	/// <summary>
	/// 	Sends a provided network message to clients that have the provided space object in view.
	/// </summary>
	/// <param name="spaceObjects">The clients that have this space object in view will receive the message.</param>
	// TODO sending multiple spaceObjects might cause issues, and is only really used by SendToClientsViewingParents.
	public static async Task SendToClientsViewing(NetworkData data, long skipPlayerGuid = 0L, params SpaceObject[] spaceObjects)
	{
		if (spaceObjects.Length == 0 || !HasConnectedClients)
		{
			return;
		}
		foreach (Player player in GetAllConnectedPlayers())
		{
			if (player != null && player.Guid != skipPlayerGuid && player.IsAlive && player.EnvironmentReady && spaceObjects.Any(m => m != null && player.KnownView.Contains(m.Guid)))
			{
				await SendAsync(player.Guid, data);
			}
		}
	}

	[Obsolete("Probably a symptom of bad design")]
	// TODO Will be made deprecated if space stations (now collections of ships), are added as its own space object type.
	public static async Task SendToClientsViewingParents(NetworkData data, SpaceObject spaceObject, long skipPlayerGuid = 0L, int depth = 4)
	{
		List<SpaceObject> parents = new List<SpaceObject>
		{
			spaceObject
		};

		SpaceObject parent = spaceObject.Parent;
		while (parent != null && depth > 0)
		{
			parents.Add(parent);
			parent = parent.Parent;
			depth--;
		}
		await SendToClientsViewing(data, skipPlayerGuid, parents.ToArray());
	}

	/// <summary>
	/// 	Simple check to see if a client is connected.
	/// </summary>
	public static bool IsPlayerConnected(long guid)
	{
		return _transport.IsConnected(guid);
	}

	/// <summary>
	/// 	Disconnect currently connected client.<br />
	/// 	Terminates their connection and logs them out of the game.
	/// </summary>
	public static void DisconnectClient(long guid)
	{
		_transport.Disconnect(guid);
	}

	/// <summary>
	/// 	Disconnect all currently connected clients.<br />
	/// 	Terminates their connection and logs them out of the game.
	/// </summary>
	public static void DisconnectAllClients()
	{
		_transport.DisconnectAll();
	}

	private static void OnConnectionRejected(EndPoint remoteEndPoint, string reason)
	{
		Debug.LogWarning(reason, remoteEndPoint);
	}

	private static void OnMessageDiscarded(long guid, Exception reason)
	{
		Debug.LogWarning($"Discarding a message from client {guid}: {reason.Message}");
	}

	private static void OnError(long guid, Exception fault)
	{
		Debug.LogError($"Network fault for client {guid}.", fault);
	}

	private static void OnLanAnnouncementFailed(IPAddress interfaceAddress, SocketException fault)
	{
		Debug.LogWarning("Could not announce the server on the local network through", interfaceAddress, fault.Message);
	}

	private static async Task OnDisconnected(long guid, Exception reason)
	{
		if (reason is IOException || reason is OperationCanceledException)
		{
			Debug.Log("Connection closed, disconnecting client", guid, reason.Message);
		}
		else if (reason != null)
		{
			Debug.LogError("Unhandled fault in the connection, disconnecting client", guid, reason);
		}

		var player = Server.Instance.GetPlayer(guid);
		if (player is null)
		{
			Debug.LogError("Disconnected client has no player.", guid);
			return;
		}

		await player.RemovePlayerFromTrigger();
		player.LogoutDisconnectReset();
		player.DisconnectFromNetworkController();

		Debug.LogInfo("Player disconnected:", player.DisplayName, guid);
	}

	public static void Stop()
	{
		DisconnectAllClients();
		_lanAnnouncementCancellation.Cancel();
		_statusPortConnectionListener.Stop();
		_transport.Stop();
		Debug.Log("Stopped looking for connections.");
	}
}
