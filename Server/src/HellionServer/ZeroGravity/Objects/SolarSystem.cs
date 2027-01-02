using OpenHellion.State;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenHellion.Net;
using OpenHellion;
using OpenHellion.Data;
using OpenHellion.Math;
using OpenHellion.Network.Messages;
using OpenHellion.Simulation;
using OpenHellion.Utility;
using ZeroGravity.ShipComponents;
using ZeroGravity.Spawn;

namespace ZeroGravity.Objects;

public class SolarSystem
{
	public const double ViewRadius = 10000.0; // in meters

	private const double MaxSimulationDistance = 50.0; // in meters

	private const double OwnershipDuration = 5.0; // in seconds

	public readonly SolarSystemState State = new();

	private double _currentTime;

	private List<CelestialBody> _celestialBodies = new List<CelestialBody>();

	public bool CheckDestroyMarkedBodies;

	private double _timeCorrection;

#if DEBUG
	private double _previousPositionsTime;

	private readonly Dictionary<long, (long? ParentGuid, double Distance, double Eccentricity, double TimeSincePeriapsis, double OrbitalPeriod)> _vesselOrbitsBeforeUpdate = new();
#endif

	public double CurrentTime => _currentTime;

	public int ArtificialBodiesCount => Server.Instance.ArtificialBodiesCount;

	public SolarSystem()
	{
		EventSystem.AddListener<StateUpdateRequest>(StateUpdateRequestListener);
		EventSystem.AddListener<MoveObjectRequest>(MoveObjectRequestListener);
	}

	public CelestialBody GetCelestialBody(long guid)
	{
		return _celestialBodies.Find((CelestialBody m) => m.GUID == guid);
	}

	public CelestialBody FindCelestialBodyParent(Vector3D position)
	{
		CelestialBody foundBody = _celestialBodies[0];
		double currMinDistance = (_celestialBodies[0].Position - position).SqrMagnitude;
		for (int i = 1; i < _celestialBodies.Count; i++)
		{
			double tmpDistance = (_celestialBodies[i].Position - position).SqrMagnitude;
			if (tmpDistance < _celestialBodies[i].Orbit.GravityInfluenceRadiusSquared && tmpDistance < currMinDistance)
			{
				foundBody = _celestialBodies[i];
				currMinDistance = tmpDistance;
			}
		}
		return foundBody;
	}

	public void AddArtificialBody(ArtificialBody body)
	{
		if (Server.Instance.SpaceObjects.TryGet(body.Guid, out SpaceObject registered) && !ReferenceEquals(registered, body))
		{
			throw new System.InvalidOperationException($"{body.GetType().Name} cannot be added with GUID {body.Guid}, it already belongs to a {registered.GetType().Name}.");
		}
		Server.Instance.SpaceObjects.TryRemove(body.Guid, out _);
		Server.Instance.SpaceObjects.TryAdd(body.Guid, body, body.Position);
		Server.Instance.TrackArtificialBody(body);
	}

	public void RemoveArtificialBody(ArtificialBody body)
	{
		Server.Instance.UntrackArtificialBody(body);

		Server.Instance.SpaceObjects.TryGet(body.Guid, out SpaceObject registered);
		if (!ReferenceEquals(registered, body))
		{
			return;
		}

		Server.Instance.SpaceObjects.TryRemove(body.Guid, out _);
	}

	public void CalculatePositionsAfterTime(double time)
	{
		_currentTime = time;
		_timeCorrection = HiResTime.Milliseconds / 1000.0 - time;
		foreach (CelestialBody body in _celestialBodies)
		{
			body.Update();
		}
	}

	public void UpdateTime(double timeDelta)
	{
		_currentTime = HiResTime.Milliseconds / 1000.0 - _timeCorrection;
	}

	public async Task UpdatePositions()
	{
#if DEBUG
		bool checkJumps = _previousPositionsTime > 0.0;
		double solarDelta = _currentTime - _previousPositionsTime;
		_previousPositionsTime = _currentTime;
		_vesselOrbitsBeforeUpdate.Clear();
#endif
		foreach (CelestialBody body in _celestialBodies)
		{
			body.Update();
		}
		foreach (ArtificialBody ab in Server.Instance.ArtificialBodies)
		{
#if DEBUG
			if (checkJumps && ab is SpaceObjectVessel { IsDocked: false })
			{
				_vesselOrbitsBeforeUpdate[ab.Guid] = (ab.Orbit.Parent?.Guid, ab.Orbit.RelativePosition.Magnitude, ab.Orbit.Eccentricity, ab.Orbit.TimeSincePeriapsis, ab.Orbit.OrbitalPeriod);
			}
#endif
			await ab.Update();
		}
		foreach (ArtificialBody ab in Server.Instance.ArtificialBodies)
		{
			await ab.AfterUpdate();
			if (ab is SpaceObjectVessel { IsDocked: true })
			{
				Server.Instance.SpaceObjects.ClearPosition(ab.Guid);
			}
			else
			{
#if DEBUG
				if (checkJumps && ab is SpaceObjectVessel vessel && Server.SolarSystemTime - vessel.CreationSolarSystemTime > 5.0 && Server.Instance.SpaceObjects.TryGetPosition(ab.Guid, out Vector3D previous)
					&& (ab.Position - previous - ab.Velocity * solarDelta).Magnitude is var jump and > 10000.0)
				{
					string orbitBeforeUpdate = _vesselOrbitsBeforeUpdate.TryGetValue(ab.Guid, out var before)
						? $"parent {before.ParentGuid} at {before.Distance / 1000.0:F0} km, eccentricity {before.Eccentricity:F6}, time since periapsis {before.TimeSincePeriapsis:F1} of period {before.OrbitalPeriod:F1}"
						: "not recorded";
					Debug.State($"vessel {vessel.Guid} '{vessel.VesselRegistration}' jumped {jump / 1000.0:F0} km in one tick; age {Server.SolarSystemTime - vessel.CreationSolarSystemTime:F1} s, solar dt {solarDelta:F3}, tick dt {Server.Instance.DeltaTime:F3}, " +
						$"moved {(ab.Position - previous).Magnitude / 1000.0:F1} km at {ab.Velocity.Magnitude / 1000.0:F2} km/s ({ab.Orbit.RelativeVelocity.Magnitude / 1000.0:F2} km/s relative), " +
						$"parent {ab.Orbit.Parent.Guid} at {ab.Orbit.RelativePosition.Magnitude / 1000.0:F0} km, eccentricity {ab.Orbit.Eccentricity:F6}, " +
						$"time since periapsis {ab.Orbit.TimeSincePeriapsis:F1} of period {ab.Orbit.OrbitalPeriod:F1}, main {vessel.IsMainVessel}, docked {vessel.AllDockedVessels.Count}, " +
						$"course {ab.CurrentCourse != null}, stabilised to {ab.StabilizeToTargetObj?.Guid}, physics body {Server.Instance.Physics.Contains(vessel.Guid)}; " +
						$"orbit before this tick's update: {orbitBeforeUpdate}");
				}
#endif
				Server.Instance.SpaceObjects.SetPosition(ab.Guid, ab.Position);
			}
		}
		if (CheckDestroyMarkedBodies)
		{
			CheckDestroyMarkedBodies = false;
			List<ArtificialBody> markedBodies = [.. Server.Instance.ArtificialBodies.Where((ArtificialBody m) => m.MarkForDestruction)];
			foreach (ArtificialBody ab in markedBodies)
			{
				await Server.Instance.DestroyArtificialBody(ab);
			}
		}
	}

	/// <summary>
	/// 	Get the guids of a list of bodies and their child objects (commonly docked vessels).
	/// </summary>
	public HashSet<long> GetPlayerView(Player player, ArtificialBody mustInclude,
		List<ArtificialBody> bodiesInRange)
	{
		if (mustInclude != null && !bodiesInRange.Contains(mustInclude))
		{
			bodiesInRange.Add(mustInclude);
		}

		HashSet<long> view = [];
		List<ItemId> items = [];
		foreach (ArtificialBody body in bodiesInRange)
		{
			view.Add(body.Guid);
			if (body is SpaceObjectVessel vessel)
			{
				foreach (SpaceObjectVessel memberVessel in vessel.AllVessels)
				{
					view.Add(memberVessel.Guid);
					State.AddDescendants(memberVessel.Guid, items);
					foreach (long corpseGuid in memberVessel.Corpses)
					{
						view.Add(corpseGuid);
						State.AddDescendants(corpseGuid, items);
					}
					foreach (Player crewPlayer in memberVessel.VesselCrew)
					{
						view.Add(crewPlayer.FakeGuid);
						AddCarriedItemsToState(crewPlayer, player, items);
					}
				}
			}
			else if (body is Pivot { Child: { } child })
			{
				view.Add(child.Key);
				if (child is Player pivotPlayer)
				{
					AddCarriedItemsToState(pivotPlayer, player, items);
				}
				else
				{
					State.AddDescendants(child.Key, items);
				}
			}
		}

		foreach (ItemId item in items)
		{
			view.Add(State.Guid(item));
		}
		view.Remove(player.FakeGuid);

		return view;
	}

	private void AddCarriedItemsToState(Player owner, Player viewer, List<ItemId> items)
	{
		List<ItemId> carried = [];
		State.AddDescendants(owner.Key, carried);
		items.AddRange(carried.Where(m => Server.Instance.GetDynamicObject(State.Guid(m)).IsVisibleTo(viewer)));
	}

	/// <summary>
	/// 	Runs a client's request against the state. Whatever it changes reaches the clients as a delta.
	/// </summary>
	private async Task StateUpdateRequestListener(NetworkData data)
	{
		StateUpdateRequest request = (StateUpdateRequest)data;
		Player sender = Server.Instance.GetPlayer(data.Sender);
		if (sender == null || Server.Instance.GetDynamicObject(request.Subject) is not { Item: { } item } dynamicObject)
		{
			Debug.LogWarning("Command for an object that does not exist", request.Type, request.Subject, "sender", data.Sender);
			return;
		}

		ItemId row = dynamicObject.Row;
		ItemLocation location = State.Location(row);
		ItemLocation holder = location;
		while (holder.Kind is LocationKind.ItemSlot or LocationKind.Inventory && State.TryGetItem(holder.ParentKey, out ItemId container))
		{
			holder = State.Location(container);
		}
		bool reachable = (holder.Kind != LocationKind.Inventory || holder.ParentKey == sender.Key || Server.Instance.ResolveKey(holder.ParentKey) is not Player)
			&& !(item is PortableTurret turret && turret.IsHostileTo(sender));
		bool held = location.Kind == LocationKind.Inventory && (location.ParentKey == sender.Key || location.ParentKey == sender.PlayerInventory.CurrentOutfit?.GUID);

		try
		{
			switch (request.Type)
			{
				case StateUpdateRequest.CommandType.MoveToInventory when reachable && Server.Instance.ResolveKey(request.Target) == sender:
					dynamicObject.PickedUp();
					sender.PlayerInventory.AddItemToInventory(item, request.Slot);
					break;
				case StateUpdateRequest.CommandType.MoveToItemSlot when reachable && Server.Instance.GetItem(request.Target) is { Slots: { } slots } && slots.TryGetValue(request.Slot, out ItemSlot slot):
					dynamicObject.PickedUp();
					slot.FitItem(item);
					break;
				case StateUpdateRequest.CommandType.MoveToAttachPoint when reachable && Server.Instance.GetVessel(request.Target) is { } vessel && vessel.AttachPoints.TryGetValue(request.Slot, out VesselAttachPoint point) && point.CanFitItem(item):
					vessel.AttachItem(item, request.Slot);
					break;
				case StateUpdateRequest.CommandType.Drop when reachable && location.IsSlot:
					dynamicObject.Place(Server.Instance.GetSpaceObject(request.Target), sender, request.Position, request.Rotation, request.Velocity, request.Torque, request.ThrowForce);
					break;
				case StateUpdateRequest.CommandType.SetHelmetLight when held && item is Helmet helmet && (!request.Value || helmet.BatteryPower > float.Epsilon):
					State.SetLightOn(row, request.Value);
					break;
				case StateUpdateRequest.CommandType.SetHelmetVisor when held && item is Helmet { IsVisorToggleable: true }:
					State.SetVisorOn(row, request.Value);
					break;
				case StateUpdateRequest.CommandType.SetWeaponMod when held && item is Weapon weapon:
					weapon.CurrentModIndex = request.Number;
					break;
				case StateUpdateRequest.CommandType.SetRepairToolActive when held && item is RepairTool:
					State.SetActive(row, request.Value);
					break;
				case StateUpdateRequest.CommandType.SetGrenadeActive when held && item is Grenade grenade && request.Value != State.Active(row):
					grenade.SetActive(request.Value, sender);
					break;
				case StateUpdateRequest.CommandType.UseMedpack when held && item is Medpack { IsDestroyScheduled: false } medpack:
					sender.HealOverTime(medpack.RegenRate, medpack.MaxHp / medpack.RegenRate);
					medpack.DestroyAfter(2.5);
					break;
				case StateUpdateRequest.CommandType.UseHackingTool when held && item is DisposableHackingTool hackingTool:
					await hackingTool.Use();
					break;
				case StateUpdateRequest.CommandType.UseCanister when held && item is Canister canister && sender.CurrentJetpack is { } jetpack:
					foreach (CargoCompartmentData tank in jetpack.Compartments.Where(m => m.AllowOnlyOneType))
					{
						CargoCompartmentData source = canister.GetCompartment();
						foreach (CargoResourceData resource in source.Resources.Where(m => m.Quantity > 0f && tank.AllowedResources.Contains(m.ResourceType)))
						{
							float moved = await jetpack.ChangeQuantityByAsync(tank.ID, resource.ResourceType, resource.Quantity);
							await canister.ChangeQuantityByAsync(source.ID, resource.ResourceType, 0f - moved);
						}
					}
					break;
			}
		}
		catch (System.Exception ex)
		{
			Debug.LogError("Command threw", request.Type, dynamicObject.Guid, dynamicObject.ItemType, "sender", data.Sender, ex);
		}
	}

	private Task MoveObjectRequestListener(NetworkData data)
	{
		MoveObjectRequest request = (MoveObjectRequest)data;
		if (Server.Instance.GetPlayer(data.Sender) is not { EnvironmentReady: true, IsAlive: true, Parent: not null } sender
			|| Server.Instance.GetSpaceObject(request.Guid) is not SpaceObjectTransferable { Parent: ArtificialBody previousParent } movedObject
			|| movedObject is not IClientOwnable ownable || movedObject is DynamicObject { IsAttached: true })
		{
			return Task.CompletedTask;
		}

		if (ownable.OwnerId != sender.FakeGuid && (IsOwnershipActive(ownable) || !request.IsSimulated || request.ParentGuid != previousParent.Guid))
		{
			ownable.LastChangeTime = CurrentTime;
			return Task.CompletedTask;
		}

		ownable.LastChangeTime = CurrentTime;

		bool isFloating = request.ParentGuid == PivotGuid.FromChildGuid(movedObject.Guid);
		ArtificialBody body = !isFloating
			? Server.Instance.GetVessel(request.ParentGuid)
			: previousParent is SpaceObjectVessel vesselLeft ? vesselLeft.MainVessel : previousParent;
		Vector3D position;
		QuaternionD rotation;
		Vector3D velocity;
		Vector3D angularVelocity;
		try
		{
			position = request.Position.ToVector3D();
			rotation = request.Rotation.ToQuaternionD();
			velocity = request.Velocity.ToVector3D();
			angularVelocity = request.AngularVelocity.ToVector3D();
		}
		catch (System.ArgumentException ex)
		{
			Debug.LogWarning("Refused malformed object movement", movedObject.Guid, "sender", sender.Guid, ex.Message);
			if (ownable.OwnerId == sender.FakeGuid)
			{
				ownable.OwnerId = 0;
				ownable.IsSimulated = false;
			}
			return Task.CompletedTask;
		}

		Vector3D worldPosition = body switch
		{
			null => Vector3D.Zero,
			SpaceObjectVessel vessel when !isFloating => vessel.Position + vessel.Rotation * vessel.StructureToLocalPosition(position),
			_ => body.Position + position
		};
		if (body == null || (sender.Position - worldPosition).Magnitude > MaxSimulationDistance)
		{
			Debug.LogWarning("Refused object movement", movedObject.Guid, "sender", sender.Guid, "parent", request.ParentGuid, "position", position);
			if (ownable.OwnerId == sender.FakeGuid)
			{
				ownable.OwnerId = 0;
				ownable.IsSimulated = false;
			}
			return Task.CompletedTask;
		}

		if (movedObject is DynamicObject dynamicObject)
		{
			if (isFloating)
			{
				dynamicObject.Float(body);
			}
			else
			{
				dynamicObject.MoveTo(new ItemLocation(LocationKind.Loose, body.Guid, 0));
			}
			dynamicObject.LastSenderTime = System.DateTime.UtcNow;
		}
		else if (isFloating ? previousParent is SpaceObjectVessel : body != previousParent)
		{
			movedObject.Parent = isFloating ? new Pivot(movedObject, body) : body;
			if (previousParent is Pivot)
			{
				RemoveArtificialBody(previousParent);
			}
		}

		long ownerId = request.IsSimulated ? sender.FakeGuid : 0;
		if (ownable.OwnerId != ownerId)
		{
			Debug.State($"{movedObject.ObjectType} {movedObject.Guid} owner {ownable.OwnerId} -> {ownerId}, reported by {sender.FakeGuid}");
			ownable.OwnedSince = CurrentTime;
		}
		movedObject.LocalPosition = position;
		movedObject.LocalRotation = rotation;
		ownable.LocalVelocity = velocity;
		ownable.AngularVelocity = angularVelocity;
		ownable.IsSimulated = request.IsSimulated;
		ownable.OwnerId = ownerId;
		return Task.CompletedTask;
	}

	private bool IsOwnershipActive(IClientOwnable ownable)
	{
		return ownable.OwnerId != 0 && CurrentTime - ownable.OwnedSince < OwnershipDuration;
	}

	private static bool CanSimulate(Player player, SpaceObjectTransferable simulatedObject)
	{
		return player is { EnvironmentReady: true, IsAlive: true, Parent: not null }
			&& (player.Position - simulatedObject.Position).Magnitude <= MaxSimulationDistance;
	}

	private void UpdateOwnerAndAddMovement<T>(Player player, T ownable, List<MovementMessage.TransformInfo> movements) where T : SpaceObjectTransferable, IClientOwnable
	{
		long previousOwnerId = ownable.OwnerId;
		if (ownable.OwnerId != 0 && !CanSimulate(Server.Instance.GetSpaceObject(ownable.OwnerId) as Player, ownable))
		{
			ownable.OwnerId = 0;
		}

		// Clients switch off the colliders of hulls the player is not aboard.
		if (ownable.OwnerId == 0 && ownable.IsSimulated && CanSimulate(player, ownable)
			&& (ownable.Parent is not SpaceObjectVessel vessel || (player.Parent as SpaceObjectVessel)?.MainVessel == vessel.MainVessel))
		{
			ownable.OwnerId = player.FakeGuid;
		}

		if (ownable.OwnerId != previousOwnerId)
		{
			ownable.LastChangeTime = CurrentTime;
			ownable.OwnedSince = CurrentTime;
			Debug.State($"{ownable.ObjectType} {ownable.Guid} owner {previousOwnerId} -> {ownable.OwnerId}, handed over");
		}

		if (ownable.OwnerId == 0 && ownable.Parent is Pivot pivot && ownable.LocalVelocity != Vector3D.Zero)
		{
			pivot.AdjustPositionAndVelocity(Vector3D.Zero, pivot.Rotation * ownable.LocalVelocity);
			ownable.LocalVelocity = Vector3D.Zero;
		}

		if (ownable.OwnerId != player.FakeGuid && ownable.LastChangeTime < player.LastMovementMessageSolarSystemTime)
		{
			return;
		}

		movements.Add(new MovementMessage.TransformInfo
		{
			Guid = ownable.Guid,
			ParentGuid = ownable.Parent.Guid,
			Position = ownable.LocalPosition.ToFloatArray(),
			Rotation = ownable.LocalRotation.ToFloatArray(),
			Velocity = ownable.LocalVelocity.ToFloatArray(),
			AngularVelocity = ownable.AngularVelocity.ToFloatArray(),
			OwnerId = ownable.OwnerId == player.FakeGuid || IsOwnershipActive(ownable) ? ownable.OwnerId : 0
		});
	}

	/// <summary>
	/// 	Applies the consequences of every item that moved since the changes were last cleared.
	/// </summary>
	public void ApplyLocationChanges()
	{
		foreach (ItemId row in State.ChangedItems.ToArray())
		{
			if (!State.IsAlive(row) || (State.Changes(row) & ItemChanges.Location) == 0 || Server.Instance.GetDynamicObject(State.Guid(row)) is not { } dynamicObject)
			{
				continue;
			}

			ItemLocation previous = State.PreviousLocation(row);
			ItemLocation location = State.Location(row);
			foreach (ItemLocation slot in new[] { previous, location })
			{
				if (State.AttachPointTypeAt(slot) == AttachPointType.MachineryPartSlot
					&& Server.Instance.GetVessel(slot.ParentKey)?.MainDistributionManager?.GetVesselComponentByPartSlot(new VesselObjectID(slot.ParentKey, slot.SlotId)) is { } component)
				{
					component.StatusChanged = true;
				}
			}
			if (dynamicObject.Item is Canister canister && State.AttachPointTypeAt(location) == AttachPointType.ResourcesAutoTransferPoint && Server.Instance.GetVessel(location.ParentKey) is Ship)
			{
				canister.AutoTransferResources();
			}
			if (location.Kind != LocationKind.Floating && Server.Instance.GetSpaceObject(PivotGuid.FromChildGuid(dynamicObject.Guid)) is Pivot pivot)
			{
				RemoveArtificialBody(pivot);
			}
			if (location.IsSlot)
			{
				dynamicObject.OwnerId = 0;
				dynamicObject.IsSimulated = false;
			}
			dynamicObject.LastChangeTime = Server.SolarSystemTime;
			if (dynamicObject.Item != null)
			{
				dynamicObject.Item.AttachmentChangeTime = Server.SolarSystemTime;
			}
		}
	}

	/// <summary>
	/// 	Sends every player the changed fields of the items in their view, then forgets the changes.
	/// </summary>
	public async Task SendStateMessages(Player[] players)
	{
		List<DynamicObjectInfo> deltas = [];
		foreach (ItemId item in State.ChangedItems.ToArray())
		{
			if (!State.IsAlive(item) || Server.Instance.GetDynamicObject(State.Guid(item)) is not { } dynamicObject)
			{
				continue;
			}

			ItemChanges changes = State.Changes(item);
			ItemChanges statChanges = changes & ~(ItemChanges.Location | ItemChanges.Impulse);
			DynamicObjectInfo delta = new()
			{
				GUID = dynamicObject.Guid
			};
			if (changes != statChanges && dynamicObject.Parent != null)
			{
				delta.AttachData = dynamicObject.GetCurrAttachData();
				System.Numerics.Vector3 velocity = State.Velocity(item);
				System.Numerics.Vector3 torque = State.Torque(item);
				System.Numerics.Vector3 throwForce = State.ThrowForce(item);
				delta.AttachData.Velocity = velocity == default ? null : [velocity.X, velocity.Y, velocity.Z];
				delta.AttachData.Torque = torque == default ? null : [torque.X, torque.Y, torque.Z];
				delta.AttachData.ThrowForce = throwForce == default ? null : [throwForce.X, throwForce.Y, throwForce.Z];
			}
			if (statChanges != ItemChanges.None && dynamicObject.Item != null)
			{
				delta.Stats = dynamicObject.Item.NewStats();
				dynamicObject.Item.FillStats(delta.Stats, statChanges);
			}
			if (delta.AttachData != null || delta.Stats != null)
			{
				deltas.Add(delta);
			}
		}
		State.ClearChanges();

		foreach (Player player in players)
		{
			DynamicObjectInfo[] known = [.. deltas.Where(m => player.KnownView.Contains(m.GUID))];
			if (known.Length > 0)
			{
				await NetworkController.SendAsync(player.Guid, new StateUpdateMessage
				{
					DynamicObjects = known
				});
			}
		}
	}

	/// <summary>
	/// 	Sends the pilot the authoritative state of the vessel they are flying. This goes out far more
	/// 	often than <see cref="MovementMessage"/> because the piloted vessel is the client's anchor:
	/// 	its world position is what places every other body on screen.
	/// </summary>
	public async Task SendPilotStateMessageToPlayer(Player player)
	{
		if (player.Parent is not Ship ship || !player.IsDrivingShip)
		{
			return;
		}

		SpaceObjectVessel mainVessel = ship.MainVessel;
		await NetworkController.SendAsync(player.Guid, new ShipThrustStateMessage
		{
			VesselGuid = mainVessel.Guid,
			LastProcessedInputSequence = ship.LastProcessedInputSequence,
			WorldPosition = mainVessel.Position.ToArray(),
			Velocity = mainVessel.Velocity.ToFloatArray(),
			Rotation = mainVessel.Rotation.ToFloatArray(),
			AngularVelocity = (mainVessel.AngularVelocity * (System.Math.PI / 180.0)).ToFloatArray(),
		});
	}

	/// <summary>
	/// 	Updates each player's navigation map contacts from what their radar hears, then sends them every vessel they
	/// 	know of: live vessels they can see or always know, last known snapshots and unidentified spheres.
	/// </summary>
	public async Task UpdateAndSendNavigationMaps(IEnumerable<Player> players)
	{
		double now = Server.SolarSystemTime;

		foreach (Player player in players)
		{
			Dictionary<long, KnownVesselsMessage.KnownVessel> knownVessels = [];
			HashSet<long> personallyKnownVesselGuids = [];
			SpaceObjectVessel occupiedMainVessel = (player.Parent as SpaceObjectVessel)?.MainVessel;
			if (occupiedMainVessel != null)
			{
				personallyKnownVesselGuids.Add(occupiedMainVessel.Guid);
			}
			if (player.AuthorizedSpawnPoint?.Ship.MainVessel is { } home)
			{
				personallyKnownVesselGuids.Add(home.Guid);
			}
			List<KnownVesselsMessage.QuestTriggerStation> activeQuestTriggerStations = [];
			foreach (QuestTrigger trigger in player.Quests.SelectMany((Quest m) => m.QuestTriggers).Where((QuestTrigger m) => m.Status == QuestStatus.Active))
			{
				long stationMainVesselGuid = trigger.GetDetails().StationMainVesselGUID;
				activeQuestTriggerStations.Add(new KnownVesselsMessage.QuestTriggerStation
				{
					QuestID = trigger.Quest.ID,
					TriggerID = trigger.ID,
					StationMainVesselGUID = stationMainVesselGuid
				});
				if (Server.Instance.TryGetSpaceObject(stationMainVesselGuid, out SpaceObject questObject) && questObject is SpaceObjectVessel questVessel)
				{
					personallyKnownVesselGuids.Add(questVessel.MainVessel.Guid);
				}
			}

			SubSystemRadar radar = SubSystemRadar.FindUsable(player.Parent);
			double sensitivityMultiplier = radar?.GetSensitivityMultiplier() ?? 0.0;
			foreach (SpaceObjectVessel vessel in Server.Instance.AllVessels)
			{
				if (!vessel.IsMainVessel)
				{
					continue;
				}

				if (personallyKnownVesselGuids.Contains(vessel.Guid) || (!vessel.IsDebrisFragment && (vessel.IsAlwaysVisible || vessel.IsDistressSignalActive
					|| vessel.AllVessels.Any((SpaceObjectVessel module) => module.AuthorizedPersonel.Any((AuthorizedPerson person) => person.PlayerId == player.PlayerId)))))
				{
					KnownVesselsMessage.KnownVessel knownVessel = vessel.DescribeForNavigationMap(vessel.Orbit, vessel.GetCompoundSignature(), isTracked: true);
					if (vessel == occupiedMainVessel && vessel.CurrentCourse is { IsInProgress: true } course)
					{
						knownVessel.Warp = new KnownVesselsMessage.WarpInProgress
						{
							ReferenceBodyGuid = course.WarpPath.ReferenceBody.Guid,
							StartPosition = course.WarpPath.StartPosition.ToArray(),
							EndPosition = course.WarpPath.EndPosition.ToArray(),
							StartTime = course.WarpPath.StartTime,
							EndTime = course.WarpPath.EndTime
						};
					}
					knownVessels[vessel.Guid] = knownVessel;
				}
				else if (vessel.IsWarping)
				{
					player.LastKnownVessels.Remove(vessel.Guid);
				}
				else if (radar != null && !vessel.IsDebrisFragment && radar.DetectsPassively(vessel, sensitivityMultiplier))
				{
					LastKnownVessel heardVessel = vessel.RememberForNavigationMap(now);
					knownVessels[vessel.Guid] = vessel.DescribeForNavigationMap(heardVessel.LastKnownOrbit, heardVessel.LastKnownSignature, isTracked: true);
					player.LastKnownVessels[vessel.Guid] = heardVessel;
					player.UnidentifiedRadarEchoes.Remove(vessel.Guid);
				}
			}

			foreach ((long vesselGuid, LastKnownVessel lastKnownVessel) in player.LastKnownVessels.ToList())
			{
				if (knownVessels.ContainsKey(vesselGuid))
				{
					continue;
				}

				SpaceObjectVessel vessel = Server.Instance.GetVessel(vesselGuid);
				if (vessel == null && lastKnownVessel.SpawnRuleId != 0)
				{
					vessel = Server.Instance.AllVessels.FirstOrDefault((SpaceObjectVessel m) => m.IsMainVessel && m.SpawnRuleId == lastKnownVessel.SpawnRuleId);
				}
				if (vessel == null || vessel.Guid != vesselGuid)
				{
					player.LastKnownVessels.Remove(vesselGuid);
					if (vessel == null || knownVessels.ContainsKey(vessel.Guid) || !player.LastKnownVessels.TryAdd(vessel.Guid, lastKnownVessel))
					{
						continue;
					}
				}

				lastKnownVessel.LastKnownOrbit.UpdateOrbit(now);
				if (radar != null)
				{
					double lastKnownRange = radar.GetPassiveRange(lastKnownVessel.LastKnownSignature, sensitivityMultiplier);
					if ((lastKnownVessel.LastKnownOrbit.Position - radar.ParentVessel.Position).SqrMagnitude <= lastKnownRange * lastKnownRange)
					{
						player.LastKnownVessels.Remove(vessel.Guid);
						continue;
					}
				}
				knownVessels[vessel.Guid] = vessel.DescribeForNavigationMap(lastKnownVessel.LastKnownOrbit, lastKnownVessel.LastKnownSignature, isTracked: false);
			}

			List<KnownVesselsMessage.UnidentifiedContact> unidentifiedContacts = [];
			foreach ((long vesselGuid, UnidentifiedRadarEcho echo) in player.UnidentifiedRadarEchoes.ToList())
			{
				double remainingLifetime = echo.CreatedSolarSystemTime + UnidentifiedRadarEcho.LifetimeSeconds - now;
				if (remainingLifetime <= 0.0)
				{
					player.UnidentifiedRadarEchoes.Remove(vesselGuid);
					continue;
				}
				if (knownVessels.ContainsKey(vesselGuid))
				{
					continue;
				}
				unidentifiedContacts.Add(new KnownVesselsMessage.UnidentifiedContact
				{
					Centre = echo.SphereCentre.ToArray(),
					Radius = echo.SphereRadius,
					RemainingLifetimeSeconds = (float)remainingLifetime
				});
			}

			await NetworkController.SendAsync(player.Guid, new KnownVesselsMessage
			{
				Vessels = [.. knownVessels.Values],
				UnidentifiedContacts = [.. unidentifiedContacts],
				ActiveQuestTriggerStations = [.. activeQuestTriggerStations]
			});
		}
	}

	public async Task SendMovementMessageToPlayer(Player player)
	{
		ArtificialBody anchor = Server.Instance.TryGetSpaceObject(player.AnchorGuid, out SpaceObject anchorObject)
			? anchorObject as ArtificialBody
			: null;
		if (anchor == null)
		{
			Debug.LogError($"Player {player.Guid} has anchor {player.AnchorGuid}, which is not a registered artificial body. Parent {player.Parent?.Guid}. No movement message sent.");
			return;
		}

		List<ArtificialBody> bodiesInRange = Server.Instance.SpaceObjects.QueryRadius<ArtificialBody>(player.Position, ViewRadius);
		player.KnownView = GetPlayerView(player, anchor, bodiesInRange);

		MovementMessage movementMessage = new MovementMessage
		{
			AnchorGuid = anchor.Guid,
			ParentGuid = player.Parent.Guid,
			PlayerAnimationData = player.AnimationData,
			OriginWorldPosition = anchor.Position.ToArray(),
			SolarSystemTime = CurrentTime,
			VisibleObjects = [.. player.KnownView],
			ArtificialBodiesMovement = [],
			OtherPlayersMovement = [],
			CorpsesMovement = [],
			DynamicObjectsMovement = [],
		};

		if (player.NeedsTransformCorrection())
		{
			movementMessage.PlayerPosition = player.LocalPosition.ToFloatArray();
			movementMessage.PlayerRotation = player.LocalRotation.ToFloatArray();
			movementMessage.PlayerVelocity = player.LocalVelocity.ToFloatArray();
		}

		SubSystemRadar radar = player.IsDrivingShip ? SubSystemRadar.FindUsable(player.Parent) : null;
		if (radar != null)
		{
			double sensitivityMultiplier = radar.GetSensitivityMultiplier();
			List<MovementMessage.RadarContact> radarContacts = [];
			foreach (SpaceObjectVessel vessel in Server.Instance.AllVessels)
			{
				if (!vessel.IsMainVessel || vessel.IsDebrisFragment || vessel.IsWarping || vessel == radar.ParentVessel.MainVessel
					|| !radar.DetectsPassively(vessel, sensitivityMultiplier))
				{
					continue;
				}
				radarContacts.Add(new MovementMessage.RadarContact
				{
					Guid = vessel.Guid,
					Position = (vessel.Position - anchor.Position).ToFloatArray(),
					Velocity = (vessel.Velocity - anchor.Velocity).ToFloatArray()
				});
			}
			movementMessage.RadarContacts = [.. radarContacts];
		}

		foreach (ArtificialBody artificialBody in bodiesInRange)
		{
			MovementMessage.TransformInfo bodyTransform = new()
			{
				Guid = artificialBody.Guid,
				Position = (artificialBody.Position - anchor.Position).ToFloatArray(),
				Rotation = artificialBody.Rotation.ToFloatArray(),
				Velocity = (artificialBody.Velocity - anchor.Velocity).ToFloatArray(),
				AngularVelocity = (artificialBody.AngularVelocity * (System.Math.PI / 180.0)).ToFloatArray(),
			};

			if (artificialBody.StabilizeToTargetObj is not null)
			{
				bodyTransform.StabiliseToTargetGuid = artificialBody.StabilizeToTargetObj.Guid;
				bodyTransform.StabilisationOffset = artificialBody.StabilizeToTargetRelPosition.ToFloatArray();
			}

			movementMessage.ArtificialBodiesMovement.Add(bodyTransform);

			if (artificialBody is SpaceObjectVessel vessel)
			{
				foreach (SpaceObjectVessel memberVessel in vessel.AllVessels)
				{
					foreach (Player crewPlayer in memberVessel.VesselCrew)
					{
						if (!crewPlayer.PlayerReady || crewPlayer.Guid == player.Guid)
						{
							continue;
						}

						MovementMessage.OtherPlayerInfo playerInfo = new()
						{
							Guid = crewPlayer.FakeGuid,
							ParentGuid = crewPlayer.Parent.Guid,
							Position = crewPlayer.LocalPosition.ToFloatArray(),
							Rotation = crewPlayer.LocalRotation.ToFloatArray(),
							FreeLookX = crewPlayer.FreeLookX,
							FreeLookY = crewPlayer.FreeLookY,
							MouseLook = crewPlayer.MouseLook,
							AnimationData = crewPlayer.AnimationData,
							RagdollData = crewPlayer.RagdollData,
							JetpackDirection = crewPlayer.JetpackDirection
						};

						movementMessage.OtherPlayersMovement.Add(playerInfo);
					}

					foreach (long corpseGuid in memberVessel.Corpses)
					{
						if (Server.Instance.SpaceObjects.TryGet(corpseGuid, out SpaceObject obj) && obj is Corpse corpse)
						{
							UpdateOwnerAndAddMovement(player, corpse, movementMessage.CorpsesMovement);
						}
					}

					foreach (DynamicObject dynamicObject in Server.Instance.ItemsInSpaceObject(memberVessel))
					{
						UpdateOwnerAndAddMovement(player, dynamicObject, movementMessage.DynamicObjectsMovement);
					}
				}
			}
			else if (artificialBody is Pivot { ObjectType: SpaceObjectType.PlayerPivot } pivot)
			{
				Player otherPlayer = pivot.Child as Player;
				if (otherPlayer.PlayerReady && otherPlayer.Guid != player.Guid)
				{
					MovementMessage.OtherPlayerInfo playerInfo = new()
					{
						Guid = otherPlayer.FakeGuid,
						ParentGuid = pivot.Guid,
						Position = otherPlayer.LocalPosition.ToFloatArray(),
						Rotation = otherPlayer.LocalRotation.ToFloatArray(),
						FreeLookX = otherPlayer.FreeLookX,
						FreeLookY = otherPlayer.FreeLookY,
						MouseLook = otherPlayer.MouseLook,
						AnimationData = otherPlayer.AnimationData,
						RagdollData = otherPlayer.RagdollData,
						JetpackDirection = otherPlayer.JetpackDirection?.Select(d => d).ToArray()
					};

					movementMessage.OtherPlayersMovement.Add(playerInfo);
				}
			}
			else if (artificialBody is Pivot { Child: DynamicObject floatingItem })
			{
				UpdateOwnerAndAddMovement(player, floatingItem, movementMessage.DynamicObjectsMovement);
			}
			else if (artificialBody is Pivot { Child: Corpse floatingCorpse })
			{
				UpdateOwnerAndAddMovement(player, floatingCorpse, movementMessage.CorpsesMovement);
			}
		}

		player.LastMovementMessageSolarSystemTime = CurrentTime;
		await NetworkController.SendAsync(player.Guid, movementMessage);
	}

	public void InitializeData()
	{
		Debug.Log("Initialising celestial boldies data...");
		foreach (CelestialBodyData cbd in StaticData.SolarSystem.CelestialBodies)
		{
			CelestialBody newBody = new CelestialBody(cbd.GUID);
			newBody.Set(cbd.ParentGUID == 0 ? null : GetCelestialBody(cbd.ParentGUID), cbd.Mass, cbd.Radius, cbd.RotationPeriod, cbd.Eccentricity, cbd.SemiMajorAxis, cbd.Inclination, cbd.ArgumentOfPeriapsis, cbd.LongitudeOfAscendingNode, CurrentTime);
			newBody.AsteroidGasBurstTimeMin = cbd.AsteroidGasBurstTimeMin;
			newBody.AsteroidGasBurstTimeMax = cbd.AsteroidGasBurstTimeMax;
			newBody.AsteroidResources = cbd.AsteroidResources.ToList();
			newBody.RadarSensitivityInSphereOfInfluence = cbd.RadarSensitivityInSphereOfInfluence;
			_celestialBodies.Add(newBody);
		}
	}

	public ArtificialBody[] GetArtificialBodies()
	{
		return [.. Server.Instance.ArtificialBodies];
	}

	public List<SpaceObjectVessel> GetVesselsInRange(Vector3D position, double radius, long selfGuid)
	{
		return Server.Instance.SpaceObjects.QueryRadius<SpaceObjectVessel>(position, radius, selfGuid);
	}

	public List<ArtificialBody> GetArtificialBodiesInRange(Vector3D position, double radius, long selfGuid)
	{
		return Server.Instance.SpaceObjects.QueryRadius<ArtificialBody>(position, radius, selfGuid);
	}

	public List<SpaceObject> GetNearbySpaceObjects(Vector3D position, double radius)
	{
		return Server.Instance.SpaceObjects.QueryRadius(position, radius);
	}

	public SpaceObjectVessel NearestSpaceObjectVessel(Vector3D position, double radius)
	{
		return Server.Instance.SpaceObjects.FindNearestNeighbour<SpaceObjectVessel>(position, radius);
	}

	public List<CelestialBody> GetCelestialBodies()
	{
		return _celestialBodies;
	}

	public void GetSpawnPosition(double objectRadius, bool checkPosition, out Vector3D position, out Vector3D velocity, out QuaternionD rotation, List<long> nearArtificialBodyGUIDs, List<long> celestialBodyGUIDs, Vector3D? positionOffset, Vector3D? velocityAtPosition, QuaternionD? localRotation, double distanceFromSurfacePercMin, double distanceFromSurfacePercMax, SpawnRuleOrbit spawnRuleOrbit, double celestialBodyDeathDistanceMultiplier, double artificialBodyDistanceCheck, out OrbitParameters orbit)
	{
		position = Vector3D.Zero;
		velocity = Vector3D.Zero;
		rotation = QuaternionD.Identity;
		orbit = null;
		CelestialBody parentBody = null;
		ArtificialBody ab = null;
		if (nearArtificialBodyGUIDs is { Count: > 0 })
		{
			SpaceObject so = nearArtificialBodyGUIDs.Count != 1 ? Server.Instance.GetSpaceObject(nearArtificialBodyGUIDs[MathHelper.RandomRange(0, nearArtificialBodyGUIDs.Count)]) : Server.Instance.GetSpaceObject(nearArtificialBodyGUIDs[0]);
			if (so is ArtificialBody body)
			{
				ab = body;
			}
			else if (so is Player)
			{
				ab = so.Parent as ArtificialBody;
			}
			if (ab != null)
			{
				parentBody = ab.ParentCelestialBody;
				position = ab.Position - parentBody.Position + (positionOffset.HasValue ? positionOffset.Value : Vector3D.Zero);
				velocity = ab.Orbit.RelativeVelocity;
				if (position.SqrMagnitude > parentBody.Orbit.GravityInfluenceRadiusSquared * 0.9)
				{
					Vector3D.ClampMagnitude(position, parentBody.Orbit.GravityInfluenceRadiusSquared * 0.9);
				}
				if (localRotation.HasValue)
				{
					rotation = localRotation.Value;
				}
			}
		}
		if (parentBody == null && spawnRuleOrbit != null)
		{
			parentBody = GetCelestialBody((long)spawnRuleOrbit.CelestialBody);
			orbit = spawnRuleOrbit.GenerateRandomOrbit(parentBody);
			position = orbit.RelativePosition;
			velocity = orbit.RelativeVelocity;
			if (localRotation.HasValue)
			{
				rotation = localRotation.Value;
			}
		}
		if (parentBody == null)
		{
			if (celestialBodyGUIDs is { Count: > 0 })
			{
				parentBody = celestialBodyGUIDs.Count != 1 ? Server.Instance.SolarSystem.GetCelestialBody(celestialBodyGUIDs[MathHelper.RandomRange(0, celestialBodyGUIDs.Count)]) : Server.Instance.SolarSystem.GetCelestialBody(celestialBodyGUIDs[0]);
			}
			if (parentBody == null)
			{
				parentBody = Server.Instance.SolarSystem.GetCelestialBody(MathHelper.RandomRange(1, 20));
			}
			if (positionOffset.HasValue)
			{
				position = positionOffset.Value + positionOffset.Value.Normalized * parentBody.Orbit.Radius;
				if (parentBody.GUID == 1 && position.SqrMagnitude > 897587224200.0)
				{
					Vector3D.ClampMagnitude(position, parentBody.Orbit.GravityInfluenceRadiusSquared * 0.9);
				}
				else if (parentBody.GUID != 1 && position.SqrMagnitude > parentBody.Orbit.GravityInfluenceRadiusSquared * 0.9)
				{
					Vector3D.ClampMagnitude(position, parentBody.Orbit.GravityInfluenceRadiusSquared * 0.9);
				}
				if (!velocityAtPosition.HasValue)
				{
					Vector3D tangent1 = Vector3D.Cross(position.Normalized, Vector3D.Forward);
					Vector3D tangent2 = Vector3D.Cross(position.Normalized, Vector3D.Up);
					velocityAtPosition = !(tangent1.SqrMagnitude > tangent2.SqrMagnitude) ? new Vector3D?(tangent2.Normalized * parentBody.Orbit.RandomOrbitVelocityMagnitudeAtDistance(position.Magnitude)) : new Vector3D?(tangent1.Normalized * parentBody.Orbit.RandomOrbitVelocityMagnitudeAtDistance(position.Magnitude));
				}
				velocity = velocityAtPosition.Value;
			}
			else
			{
				double distance = parentBody.GUID != 1 ? parentBody.Orbit.Radius + (parentBody.Orbit.GravityInfluenceRadius - parentBody.Orbit.Radius) * MathHelper.RandomRange(distanceFromSurfacePercMin, distanceFromSurfacePercMax) : parentBody.Orbit.Radius + (483940704314.0 - parentBody.Orbit.Radius) * MathHelper.RandomRange(0.1, 1.0);
				position = new Vector3D(0.0 - distance, 0.0, 0.0);
				velocity = Vector3D.Back * parentBody.Orbit.RandomOrbitVelocityMagnitudeAtDistance(distance);
				QuaternionD randomRot2 = MathHelper.RandomRotation();
				position = randomRot2 * position;
				velocity = randomRot2 * velocity;
			}
			if (localRotation.HasValue)
			{
				rotation = localRotation.Value;
			}
			else
			{
				rotation = MathHelper.RandomRotation();
			}
		}
		double rotatePivotAngle = -100.0 / position.Magnitude * (180.0 / System.Math.PI);
		position += parentBody.Position;
		int positionIteration = 0;
		if (checkPosition)
		{
			int spawnPointClear;
			do
			{
				spawnPointClear = 0;
				foreach (CelestialBody cb in _celestialBodies)
				{
					if (cb.Orbit.IsOrbitValid && cb.GUID != 1 && cb.Position.DistanceSquared(position) < System.Math.Pow(cb.Orbit.Radius + Server.CelestialBodyDeathDistance * celestialBodyDeathDistanceMultiplier + objectRadius, 2.0))
					{
						spawnPointClear = 2;
						break;
					}
				}
				if (spawnPointClear == 0)
				{
					foreach (SpaceObjectVessel tmp in Server.Instance.AllVessels)
					{
						if (!tmp.IsDocked && tmp.Position.DistanceSquared(position) < System.Math.Pow(tmp.Radius + objectRadius + artificialBodyDistanceCheck, 2.0))
						{
							spawnPointClear = 1;
							break;
						}
					}
				}
				if (spawnPointClear != 0)
				{
					if (spawnRuleOrbit != null && positionIteration < 20)
					{
						OrbitParameters orb = spawnRuleOrbit.GenerateRandomOrbit(parentBody);
						position = orb.Position;
						velocity = orb.RelativeVelocity;
					}
					if (ab != null && spawnPointClear == 1 && positionIteration < 80)
					{
						position = MathHelper.RotateAroundPivot(position, parentBody.Position, new Vector3D(0.0, rotatePivotAngle, 0.0));
						velocity = MathHelper.RotateAroundPivot(velocity, Vector3D.Zero, new Vector3D(0.0, rotatePivotAngle, 0.0));
					}
					else
					{
						Vector3D randExtraRot = new Vector3D(MathHelper.RandomRange(0.0, 359.99), MathHelper.RandomRange(0.0, 359.99), MathHelper.RandomRange(0.0, 359.99));
						position = MathHelper.RotateAroundPivot(position, parentBody.Position, randExtraRot);
						velocity = MathHelper.RotateAroundPivot(velocity, Vector3D.Zero, randExtraRot);
					}
				}
				positionIteration++;
			}
			while (spawnPointClear != 0 && positionIteration < 100);
		}
		velocity += parentBody.Velocity;
	}
}
