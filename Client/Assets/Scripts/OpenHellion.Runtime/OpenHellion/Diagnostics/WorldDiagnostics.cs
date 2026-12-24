using System.Collections.Generic;
using System.Linq;
using OpenHellion.Net;
using UnityEngine;
using ZeroGravity.CharacterMovement;
using ZeroGravity.LevelDesign;
using OpenHellion.Math;
using ZeroGravity.Objects;
using Conditional = System.Diagnostics.ConditionalAttribute;

namespace OpenHellion.Diagnostics
{
	public static class WorldDiagnostics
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

		private const float StuckGravityChangeSeconds = 5f;

		private const float MaxAnchorDisplacement = 0.01f;

		private const float MaxPlayerPivotGap = 1f;

		private static (long Guid, Vector3 Offset, float RelativeSpeed)[] _rebaseSnapshot;

		private static long _rebaseFromAnchor;

		private static bool _anchorWasDisplaced;

		private static bool _playerPivotWasMissing;

		private static float _nextInvariantCheckUnscaledTime;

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

			bool recoveringFromGravityChange = player.FpsController.IsGravityChangeInProgress || !player.IsRagdollFinished;
			float secondsSinceGravityChangeStart = Time.time - player.FpsController.GravityChangeStartTime;
			DiagnosticsLog.Assert(!recoveringFromGravityChange || secondsSinceGravityChangeStart <= StuckGravityChangeSeconds,
				$"gravity change not recovered after {secondsSinceGravityChangeStart:F1} s: {DescribeGravityChange(player)}");

			bool playerStateSettled = FlightRecorder.CountSince(FlightRecorder.FlightEventKind.PlayerStateChanged, player.Guid, now - InvariantCheckIntervalSeconds) == 0;
			if (playerStateSettled && !player.FpsController.IsZeroG && player.FpsController.IsGrounded && !recoveringFromGravityChange &&
			    player.Gravity.sqrMagnitude > 0.0001f)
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

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void RecordGravityChange(MyPlayer player, string step)
		{
			string detail = $"{step} | {DescribeGravityChange(player)}";
			DiagnosticsLog.Write("gravity change: " + detail);
			FlightRecorder.Record(FlightRecorder.FlightEventKind.GravityChange, player.Guid, 0, detail);
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void RecordGravityChangePhysicsStep(MyPlayer player)
		{
			float secondsSinceGravityChangeStart = Time.time - player.FpsController.GravityChangeStartTime;
			bool loggingEveryPhysicsStep = secondsSinceGravityChangeStart <= StuckGravityChangeSeconds;
			bool crossedWholeSecond = Mathf.FloorToInt(secondsSinceGravityChangeStart) != Mathf.FloorToInt(secondsSinceGravityChangeStart - Time.fixedDeltaTime);
			if (loggingEveryPhysicsStep || crossedWholeSecond)
			{
				DiagnosticsLog.Write("gravity change: physics step | " + DescribeGravityChange(player));
			}
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void RecordRagdollStartOverlaps(MyPlayer player)
		{
			IReadOnlyList<Collider> ragdollColliders = player.RagdollComponent.RagdollColliders;
			Quaternion toParentFrame = player.Parent != null ? Quaternion.Inverse(player.Parent.transform.rotation) : Quaternion.identity;
			List<string> overlapDescriptions = new List<string>();
			float deepestPenetration = 0f;

			for (int boneIndex = 0; boneIndex < ragdollColliders.Count; boneIndex++)
			{
				Collider boneCollider = ragdollColliders[boneIndex];
				Transform boneTransform = boneCollider.transform;
				Bounds searchBounds = boneCollider.bounds;
				searchBounds.Expand(0.2f);

				foreach (Collider otherCollider in Physics.OverlapBox(searchBounds.center, searchBounds.extents, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore))
				{
					bool otherIsRagdollBone = ragdollColliders.Contains(otherCollider);
					if (otherCollider == boneCollider || otherIsRagdollBone
					    || Physics.GetIgnoreCollision(boneCollider, otherCollider)
					    || Physics.GetIgnoreLayerCollision(boneCollider.gameObject.layer, otherCollider.gameObject.layer))
					{
						continue;
					}

					if (Physics.ComputePenetration(boneCollider, boneTransform.position, boneTransform.rotation,
						    otherCollider, otherCollider.transform.position, otherCollider.transform.rotation,
						    out Vector3 separationDirection, out float penetrationDistance))
					{
						deepestPenetration = Mathf.Max(deepestPenetration, penetrationDistance);
						string otherOwner = otherCollider.transform.IsChildOf(player.transform) ? "own" : otherCollider.transform.root.name;
						overlapDescriptions.Add($"{boneCollider.name} vs {otherCollider.name} ({LayerMask.LayerToName(otherCollider.gameObject.layer)}, {otherOwner}) " +
						                        $"{penetrationDistance:F3} m along {toParentFrame * separationDirection:F2}");
					}
				}

				for (int otherBoneIndex = boneIndex + 1; otherBoneIndex < ragdollColliders.Count; otherBoneIndex++)
				{
					Collider otherBoneCollider = ragdollColliders[otherBoneIndex];
					bool jointedWithoutCollision =
						(boneCollider.TryGetComponent(out Joint boneJoint) && boneJoint.connectedBody == otherBoneCollider.attachedRigidbody && !boneJoint.enableCollision)
						|| (otherBoneCollider.TryGetComponent(out Joint otherBoneJoint) && otherBoneJoint.connectedBody == boneCollider.attachedRigidbody && !otherBoneJoint.enableCollision);
					if (jointedWithoutCollision || Physics.GetIgnoreCollision(boneCollider, otherBoneCollider))
					{
						continue;
					}

					if (Physics.ComputePenetration(boneCollider, boneTransform.position, boneTransform.rotation,
						    otherBoneCollider, otherBoneCollider.transform.position, otherBoneCollider.transform.rotation,
						    out Vector3 separationDirection, out float penetrationDistance))
					{
						deepestPenetration = Mathf.Max(deepestPenetration, penetrationDistance);
						overlapDescriptions.Add($"{boneCollider.name} vs own bone {otherBoneCollider.name} {penetrationDistance:F3} m along {toParentFrame * separationDirection:F2}");
					}
				}
			}

			DiagnosticsLog.Write($"ragdoll start overlaps: {overlapDescriptions.Count}, deepest {deepestPenetration:F3} m | {string.Join("; ", overlapDescriptions)}");
		}

		private static string DescribeGravityChange(MyPlayer player)
		{
			MyCharacterController controller = player.FpsController;
			CameraController cameraController = controller.CameraController;
			RagdollHelper ragdollHelper = player.RagdollComponent;
			Animator animator = player.animHelper.MainAnimator;
			Quaternion toParentFrame = player.Parent != null ? Quaternion.Inverse(player.Parent.transform.rotation) : Quaternion.identity;
			Transform movementReportFrame = player.Parent != null ? player.Parent.TransferableObjectsRoot.transform : null;
			Transform hips = player.animHelper.GetBone(AnimatorHelper.HumanBones.Hips);
			Rigidbody fastestBone = ragdollHelper.RagdollRigidBodies.OrderByDescending(bone => bone.linearVelocity.sqrMagnitude).First();
			AnimatorStateInfo baseLayerState = animator.GetCurrentAnimatorStateInfo(0);
			string baseLayerClips = string.Join("+", animator.GetCurrentAnimatorClipInfo(0).Select(clipInfo => clipInfo.clip.name));
			string nextBaseLayerClips = string.Join("+", animator.GetNextAnimatorClipInfo(0).Select(clipInfo => clipInfo.clip.name));

			return $"since start {Time.time - controller.GravityChangeStartTime:F2} s, " +
			       $"in progress {controller.IsGravityChangeInProgress}, ragdoll path {controller.IsGravityChangeRagdolled}, " +
			       $"lerp {controller.GravityChangeLerpProgress:F2}, ragdoll timer {controller.GravityChangeRagdollSeconds:F2}, tumbled {controller.HasTumbled}, " +
			       $"zero-g {controller.IsZeroG}, grounded {controller.IsGrounded}, on ladder {controller.IsOnLadder}, interact layer {player.InIteractLayer}, " +
			       $"player ragdolled {player.IsRagdolled}, ragdoll finished {player.IsRagdollFinished}, " +
			       $"ragdoll helper {ragdollHelper.RagdollStateName} enabled {ragdollHelper.enabled} camera follows ragdoll {ragdollHelper.IsCameraFollowingRagdoll} was ragdolled {ragdollHelper.WasRagdolled}, " +
			       $"movement {controller.IsMovementEnabled}, camera movement {cameraController.IsMovementEnabled}, camera on head bone {cameraController.IsCameraAttachedToHeadBone}, " +
			       $"up vs gravity {Vector3.Angle(controller.transform.up, -player.Gravity):F0} deg, " +
			       $"gravity {toParentFrame * player.Gravity:F2} old {toParentFrame * player.OldGravity:F2} in parent frame, " +
			       $"chest velocity {controller.RagdollChestRigidbody.linearVelocity.magnitude:F2}, " +
			       $"fastest bone {fastestBone.name} velocity {toParentFrame * fastestBone.linearVelocity:F2} in parent frame, " +
			       (movementReportFrame != null
				       ? $"controller {movementReportFrame.InverseTransformPoint(controller.transform.position):F2} hips {movementReportFrame.InverseTransformPoint(hips.position):F2} in reported frame, "
				       : "") +
			       $"base layer {baseLayerClips} t {baseLayerState.normalizedTime:F2} in transition {animator.IsInTransition(0)} to {nextBaseLayerClips}, " +
			       $"parent {Describe(player.Parent)}";
		}
	}
}
