using System.Collections.Generic;
using System.Linq;
using OpenHellion.Net;
using OpenHellion.Network.Messages;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using ZeroGravity;
using ZeroGravity.LevelDesign;
using OpenHellion.Math;
using ZeroGravity.Objects;
using ZeroGravity.ShipComponents;
using Conditional = System.Diagnostics.ConditionalAttribute;

namespace OpenHellion.Diagnostics
{
	public static partial class WorldDiagnostics
	{
		public sealed class DiagnosticsState
		{
			public string Parent;
			public bool ParentKnown;
			public bool ParentIsVessel;
			public float ParentHealth;
			public float ParentMaxHealth;
			public long ParentDockedTo;
			public bool ParentLoaded;
			public Vector3 ParentVelocity;
			public Vector3 ParentAngularVelocity;
			public string Anchor;
			public string Room;
			public bool HasRoom;
			public float RoomAirPressure;
			public float RoomAirQuality;
			public string RoomPressurization;
			public bool RoomBreathable;
			public bool RoomFireCanBurn;
			public bool RoomUseGravity;
			public Vector3 RoomGravity;
			public Vector3 Gravity;
			public bool ZeroG;
			public bool Grounded;
			public bool Ragdolled;
			public bool GravityChangeRagdolled;
			public string ControlMode;
			public int Health;
			public Vector3 LocalPosition;
			public Vector3D SolarSystemPosition;
			public Vector3 Velocity;
			public int LatencyMs;
			public int MessagesReceived;
			public int Vessels;
			public int VesselsNotLoaded;
			public int DynamicObjects;
			public int Players;
			public readonly List<string> SystemProblems = new List<string>();
		}

		public const int ParentRow = 0;
		public const int AnchorRow = 1;
		public const int RoomRow = 2;
		public const int StateRow = 3;
		public const int ControlRow = 4;
		public const int HealthRow = 5;
		public const int GravityRow = 6;
		public const int LocalRow = 7;
		public const int SolarSystemRow = 8;
		public const int VelocityRow = 9;
		public const int ParentHealthRow = 10;
		public const int ParentDockingRow = 11;
		public const int ParentSceneRow = 12;
		public const int ParentVelocityRow = 13;
		public const int ParentSpinRow = 14;
		public const int RoomAirRow = 15;
		public const int RoomPressurizationRow = 16;
		public const int RoomGravityRow = 17;
		public const int LatencyRow = 18;
		public const int MessagesRow = 19;
		public const int ObjectsRow = 20;
		public const int RowCount = 21;

		private const float InvariantCheckIntervalSeconds = 2f;

		private const float SlowFrameSeconds = 0.1f;

		private const float MaxUprightDeviationDegrees = 10f;

		private const float ParentFlippingWindowSeconds = 2f;

		private const float MaxAnchorDisplacement = 0.01f;

		private const float MaxPlayerPivotGap = 1f;

		private const double ClockErrorLogIntervalSeconds = 30.0;

		[AutoStaticsCleanup]
		private static (long Guid, Vector3 Offset, float RelativeSpeed)[] _rebaseSnapshot;

		[AutoStaticsCleanup]
		private static long _rebaseFromAnchor;

		[AutoStaticsCleanup]
		private static bool _anchorWasDisplaced;

		[AutoStaticsCleanup]
		private static bool _playerPivotWasMissing;

		[AutoStaticsCleanup]
		private static float _nextInvariantCheckUnscaledTime;

		[AutoStaticsCleanup]
		private static double _clockErrorIntervalStartTime;

		[AutoStaticsCleanup]
		private static int _clockErrorMessageCount;

		[AutoStaticsCleanup]
		private static double _lowestClockMinusMessageTime;

		[AutoStaticsCleanup]
		private static double _highestClockMinusMessageTime;

		public static bool TryGather(out DiagnosticsState state)
		{
			state = null;
			MyPlayer player = MyPlayer.Instance;
			if (player == null || !player.PlayerReady)
			{
				return false;
			}

			World world = player.World;
			SpaceObject parent = player.Parent;
			state = new DiagnosticsState
			{
				Parent = Describe(parent),
				ParentKnown = parent != null && world.TryGetSpaceObject(parent.Guid, out SpaceObject _),
				Anchor = Describe(world.TryGetSpaceObject(world.AnchorGuid, out ArtificialBody anchor) ? anchor : null) +
				         (anchor == null ? $" ({world.AnchorGuid})" : ""),
				Gravity = parent != null ? Quaternion.Inverse(parent.transform.rotation) * player.Gravity : player.Gravity,
				ZeroG = player.FpsController.IsZeroG,
				Grounded = player.FpsController.IsGrounded,
				Ragdolled = player.IsRagdolled,
				GravityChangeRagdolled = player.FpsController.IsGravityChangeRagdolled,
				ControlMode = player.ShipControlMode.ToString(),
				Health = player.Health,
				LocalPosition = player.transform.position,
				SolarSystemPosition = world.SolarSystemPosition(player.transform.position),
				Velocity = player.FpsController.Velocity,
				LatencyMs = world.LatencyMs,
				MessagesReceived = NetworkController.MessagesReceived,
				DynamicObjects = world.AllDynamicObjects.Count(),
				Players = world.AllPlayers.Count()
			};

			if (parent is SpaceObjectVessel parentVessel)
			{
				state.ParentIsVessel = true;
				state.ParentHealth = parentVessel.Health;
				state.ParentMaxHealth = parentVessel.MaxHealth;
				state.ParentDockedTo = parentVessel.DockedToVessel != null ? parentVessel.DockedToVessel.Guid : 0;
				state.ParentLoaded = parentVessel.SceneObjectsLoaded;

				foreach (SubSystem subSystem in parentVessel.SubSystems.Values)
				{
					AddSystemProblem(state.SystemProblems, subSystem, subSystem.DebugInfo);
				}

				foreach (Generator generator in parentVessel.Generators.Values)
				{
					AddSystemProblem(state.SystemProblems, generator, generator.DebugInfo);
				}

				foreach (ResourceContainer container in parentVessel.ResourceContainers.Values)
				{
					if (container.IsInUse && container.Capacity > 0f && container.Quantity <= 0f)
					{
						state.SystemProblems.Add($"{container.name}  empty");
					}
				}

				foreach (SceneTriggerRoom vesselRoom in parentVessel.RoomTriggers.Values)
				{
					if (vesselRoom.Breach || vesselRoom.Fire || vesselRoom.GravityMalfunction)
					{
						state.SystemProblems.Add($"{(string.IsNullOrEmpty(vesselRoom.RoomName) ? vesselRoom.name : vesselRoom.RoomName)}" +
						                         $"{(vesselRoom.Breach ? "  breach" : "")}{(vesselRoom.Fire ? "  fire" : "")}" +
						                         $"{(vesselRoom.GravityMalfunction ? "  gravity malfunction" : "")}");
					}
				}

				void AddSystemProblem(List<string> systemProblems, VesselSystem system, string debugInfo)
				{
					if (system.SecondaryStatus is not (SystemSecondaryStatus.Malfunction or SystemSecondaryStatus.Defective))
					{
						return;
					}

					string reason = (debugInfo ?? "").Replace($"Vessel {parentVessel.Guid}\n", "").Trim().Replace("\n", "; ");
					systemProblems.Add($"{system.name}  {system.SecondaryStatus.ToString().ToLowerInvariant()}" +
					                         $"{(system.AutoRestart ? "  auto-restart" : "")}{(reason.Length > 0 ? $"  {reason}" : "")}");
				}
			}

			if (parent is ArtificialBody parentBody)
			{
				state.ParentVelocity = parentBody.Velocity;
				state.ParentAngularVelocity = parentBody.AngularVelocity;
			}

			SceneTriggerRoom room = player.CurrentRoomTrigger;
			state.HasRoom = room != null;
			state.Room = room != null ? $"{room.RoomName} ({room.InSceneID})" : "none";
			if (room != null)
			{
				state.RoomAirPressure = room.AirPressure;
				state.RoomAirQuality = room.AirQuality;
				state.RoomPressurization = room.PressurizationStatus.ToString();
				state.RoomBreathable = room.IsAirOk;
				state.RoomFireCanBurn = room.FireCanBurn;
				state.RoomUseGravity = room.UseGravity;
				state.RoomGravity = room.GravityForce;
			}

			foreach (SpaceObjectVessel vessel in world.AllArtificialBodies.OfType<SpaceObjectVessel>())
			{
				state.Vessels++;
				if (!vessel.SceneObjectsLoaded)
				{
					state.VesselsNotLoaded++;
				}
			}

			return true;
		}

		private static string Describe(SpaceObject spaceObject) => spaceObject switch
		{
			null => "none",
			Pivot pivot => $"Pivot of {pivot.ChildType} ({pivot.Guid})",
			SpaceObjectVessel { CustomName: { Length: > 0 } customName } vessel => $"{vessel.GetType().Name} '{customName}' ({vessel.Guid})",
			_ => $"{spaceObject.GetType().Name} '{spaceObject.name}' ({spaceObject.Guid})"
		};

		public static string Row(DiagnosticsState state, int row) => row switch
		{
			ParentRow => $"parent   {state.Parent}",
			AnchorRow => $"anchor   {state.Anchor}",
			RoomRow => $"room     {state.Room}",
			StateRow => $"state    {(state.ZeroG ? "zero-g" : "1g")} {(state.Grounded ? "grounded" : "airborne")}{(state.Ragdolled ? " ragdolled" : "")}{(state.GravityChangeRagdolled ? " gravity-change-ragdoll" : "")}",
			ControlRow => $"control  {state.ControlMode}",
			HealthRow => $"health   {state.Health}",
			GravityRow => $"gravity  {state.Gravity:F2} in parent frame",
			LocalRow => $"local    {state.LocalPosition:F2}",
			SolarSystemRow => $"solar    {state.SolarSystemPosition.ToString("F1")}",
			VelocityRow => $"velocity {state.Velocity:F2} |{state.Velocity.magnitude:F2}|",
			ParentHealthRow => state.ParentIsVessel ? $"health   {state.ParentHealth:F0}/{state.ParentMaxHealth:F0}" : "health   n/a",
			ParentDockingRow => !state.ParentIsVessel ? "docking  n/a" : state.ParentDockedTo != 0 ? $"docking  docked to {state.ParentDockedTo}" : "docking  not docked",
			ParentSceneRow => !state.ParentIsVessel ? "scene    n/a" : state.ParentLoaded ? "scene    loaded" : "scene    not loaded",
			ParentVelocityRow => $"velocity {state.ParentVelocity:F2} |{state.ParentVelocity.magnitude:F2}|",
			ParentSpinRow => $"spin     {state.ParentAngularVelocity:F3} |{state.ParentAngularVelocity.magnitude:F3}|",
			RoomAirRow => state.HasRoom ? $"air      pressure {state.RoomAirPressure:F2} quality {state.RoomAirQuality:F2}" : "air      no room",
			RoomPressurizationRow => state.HasRoom
				? $"status   {state.RoomPressurization}{(state.RoomBreathable ? " breathable" : " unbreathable")}{(state.RoomFireCanBurn ? " fire-can-burn" : "")}"
				: "status   no room",
			RoomGravityRow => !state.HasRoom ? "gravity  no room" : state.RoomUseGravity ? $"gravity  on {state.RoomGravity:F2}" : "gravity  off",
			LatencyRow => $"latency  {state.LatencyMs} ms",
			MessagesRow => $"messages {state.MessagesReceived} received",
			ObjectsRow => $"objects  {state.Vessels} vessels ({state.VesselsNotLoaded} not loaded), {state.DynamicObjects} items, {state.Players} players",
			_ => string.Empty
		};

		public static bool IsLogged(int row) => row is <= GravityRow or ParentHealthRow or ParentDockingRow or ParentSceneRow
			or RoomAirRow or RoomPressurizationRow or RoomGravityRow or ObjectsRow;

		public static bool IsInvalid(DiagnosticsState state, int row) => row switch
		{
			ParentRow => !state.ParentKnown,
			GravityRow => !float.IsFinite(state.Gravity.sqrMagnitude),
			LocalRow => !float.IsFinite(state.LocalPosition.sqrMagnitude),
			SolarSystemRow => !double.IsFinite(state.SolarSystemPosition.X + state.SolarSystemPosition.Y + state.SolarSystemPosition.Z),
			VelocityRow => !float.IsFinite(state.Velocity.sqrMagnitude),
			ParentVelocityRow => !float.IsFinite(state.ParentVelocity.sqrMagnitude),
			ParentSpinRow => !float.IsFinite(state.ParentAngularVelocity.sqrMagnitude),
			_ => false
		};

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void SnapshotBeforeRebase(World world, MyPlayer player)
		{
			Vector3 playerVelocity = player.FpsController.Velocity;
			_rebaseFromAnchor = world.AnchorGuid;
			_rebaseSnapshot = world.AllArtificialBodies
				.Select(body => (body.Guid, body.transform.position - player.transform.position, (body.Velocity - playerVelocity).magnitude))
				.ToArray();
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void AssertRebaseKeptRelativePositions(World world, MyPlayer player)
		{
			if (_rebaseSnapshot == null)
			{
				return;
			}

			foreach ((long guid, Vector3 offset, float relativeSpeed) in _rebaseSnapshot)
			{
				if (world.TryGetSpaceObject(guid, out ArtificialBody body))
				{
					float error = (body.transform.position - player.transform.position - offset).magnitude;
					DiagnosticsLog.Assert(error <= 1f + relativeSpeed * 0.5f,
						$"anchor {_rebaseFromAnchor} -> {world.AnchorGuid} moved {guid} by {error:F2} m relative to the player");
				}
			}

			_rebaseSnapshot = null;
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void AssertAnchorAtOrigin(World world)
		{
			bool anchorIsTopLevel = world.TryGetSpaceObject(world.AnchorGuid, out ArtificialBody anchor) &&
			                        anchor.transform.parent == world.SpaceObjectsRoot.transform;
			bool anchorDisplaced = anchorIsTopLevel && anchor.transform.localPosition.magnitude > MaxAnchorDisplacement;
			DiagnosticsLog.Assert(!anchorDisplaced || _anchorWasDisplaced,
				$"anchor {Describe(anchor)} is {(anchorDisplaced ? anchor.transform.localPosition : Vector3.zero):F2} away from the origin");
			_anchorWasDisplaced = anchorDisplaced;
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void RecordPlayerPivotGap(World world, MyPlayer player, MovementMessage movementMessage, float snapshotAgeSeconds)
		{
			if (player.Parent is not Pivot pivot || pivot.Guid != movementMessage.ParentGuid || movementMessage.ArtificialBodiesMovement == null)
			{
				_playerPivotWasMissing = false;
				return;
			}

			MovementMessage.TransformInfo pivotOnServer = movementMessage.ArtificialBodiesMovement.FirstOrDefault(body => body.Guid == pivot.Guid);
			MovementMessage.TransformInfo previousAnchorOnServer = movementMessage.ArtificialBodiesMovement.FirstOrDefault(body => body.Guid == world.AnchorGuid);
			bool pivotMissing = pivotOnServer.Position == null || pivotOnServer.Velocity == null;
			if (pivotMissing != _playerPivotWasMissing)
			{
				DiagnosticsLog.Write($"player pivot {pivot.Guid} {(pivotMissing ? "missing from" : "back in")} the movement message");
				_playerPivotWasMissing = pivotMissing;
			}

			if (pivotMissing || previousAnchorOnServer.Position == null || previousAnchorOnServer.Velocity == null)
			{
				return;
			}

			Vector3 serverOffsetFromPreviousAnchor = pivotOnServer.Position.ToVector3() - previousAnchorOnServer.Position.ToVector3() +
			                                         (pivotOnServer.Velocity.ToVector3() - previousAnchorOnServer.Velocity.ToVector3()) * snapshotAgeSeconds;
			Vector3 gap = pivot.transform.localPosition - serverOffsetFromPreviousAnchor;
			if (gap.magnitude > MaxPlayerPivotGap)
			{
				DiagnosticsLog.Write($"player pivot {pivot.Guid} drawn {gap.magnitude:F2} m from the server position: drawn {pivot.transform.localPosition:F2}, " +
				                     $"server {serverOffsetFromPreviousAnchor:F2}, player in pivot {player.transform.localPosition:F2}, " +
				                     $"player corrected {movementMessage.PlayerPosition != null}, anchor {world.AnchorGuid} -> {movementMessage.AnchorGuid}");
			}
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void RecordSolarSystemClockError(World world, double messageSolarSystemTime)
		{
			double now = Time.realtimeSinceStartupAsDouble;
			if (_clockErrorMessageCount > 0 && now - _clockErrorIntervalStartTime >= ClockErrorLogIntervalSeconds)
			{
				DiagnosticsLog.Write($"solar system clock minus message time: lowest {_lowestClockMinusMessageTime * 1000.0:F0} ms, " +
				                     $"highest {_highestClockMinusMessageTime * 1000.0:F0} ms, {_clockErrorMessageCount} messages in " +
				                     $"{now - _clockErrorIntervalStartTime:F0} s, latency {world.LatencyMs} ms");
				_clockErrorMessageCount = 0;
			}

			double clockMinusMessageTime = world.SolarSystem.UnbufferedCurrentTime - messageSolarSystemTime;
			if (_clockErrorMessageCount == 0)
			{
				_clockErrorIntervalStartTime = now;
				_lowestClockMinusMessageTime = clockMinusMessageTime;
				_highestClockMinusMessageTime = clockMinusMessageTime;
			}

			_clockErrorMessageCount++;
			_lowestClockMinusMessageTime = System.Math.Min(_lowestClockMinusMessageTime, clockMinusMessageTime);
			_highestClockMinusMessageTime = System.Math.Max(_highestClockMinusMessageTime, clockMinusMessageTime);
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void CheckInvariantsPeriodically(MyPlayer player)
		{
			float now = Time.unscaledTime;
			if (Time.unscaledDeltaTime > SlowFrameSeconds)
			{
				FlightRecorder.Record(FlightRecorder.FlightEventKind.SlowFrame, 0, 0, $"{Time.unscaledDeltaTime * 1000f:F0} ms");
			}

			if (now < _nextInvariantCheckUnscaledTime)
			{
				return;
			}

			float previousInvariantCheckUnscaledTime = _nextInvariantCheckUnscaledTime - InvariantCheckIntervalSeconds;
			_nextInvariantCheckUnscaledTime = now + InvariantCheckIntervalSeconds;

			bool playerStateSettled = FlightRecorder.CountSince(FlightRecorder.FlightEventKind.PlayerStateChanged, player.Guid, now - InvariantCheckIntervalSeconds) == 0;
			if (playerStateSettled && !player.FpsController.IsZeroG && player.FpsController.IsGrounded && !player.IsRagdolled &&
			    !player.FpsController.IsGravityChangeRagdolled && player.Gravity.sqrMagnitude > 0.0001f)
			{
				float deviation = Vector3.Angle(player.transform.up, -player.Gravity);
				DiagnosticsLog.Assert(deviation <= MaxUprightDeviationDegrees,
					$"player stands {deviation:F0} degrees off upright in 1g on {Describe(player.Parent)}");
			}

			FlightRecorder.FlightEvent[] latestParentChanges = FlightRecorder.LatestEvents(FlightRecorder.FlightEventKind.ParentChanged, player.Guid, 2);
			if (latestParentChanges.Length == 2)
			{
				FlightRecorder.FlightEvent leavingParentChange = latestParentChanges[0];
				FlightRecorder.FlightEvent returningParentChange = latestParentChanges[1];
				bool returnedToParentJustLeft = leavingParentChange.OtherGuid == (player.Parent?.Guid ?? 0);
				float secondsAwayFromParent = returningParentChange.UnscaledTime - leavingParentChange.UnscaledTime;
				bool returnedSincePreviousCheck = returningParentChange.UnscaledTime > previousInvariantCheckUnscaledTime;
				DiagnosticsLog.Assert(!returnedToParentJustLeft || !returnedSincePreviousCheck || secondsAwayFromParent > ParentFlippingWindowSeconds,
					$"player parent flipped from {Describe(player.Parent)} to {returningParentChange.OtherGuid} and back within {secondsAwayFromParent:F1} s");
			}
		}
	}
}
