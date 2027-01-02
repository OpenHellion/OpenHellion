using System;
using System.Collections.Generic;
using System.Linq;
using OpenHellion;
using UnityEngine;
using UnityEngine.Serialization;
using OpenHellion.Data;
using ZeroGravity.LevelDesign;
using OpenHellion.Math;
using OpenHellion.Network.Messages;
using ZeroGravity.ShipComponents;

namespace ZeroGravity.Objects
{
	public abstract class SpaceObjectVessel : ArtificialBody
	{
		public enum VesselObjectType
		{
			SubSystem = 1,
			Generator,
			RoomTrigger,
			ResourceContainer,
			Door,
			SceneTriggerExecutor,
			AttachPoint,
			DockingPort,
			SpawnPoint,
			NameTag,
			RepairPoint
		}

		public GameObject RootObject;

		public Dictionary<int, SubSystem> SubSystems = new Dictionary<int, SubSystem>();

		public Dictionary<int, Generator> Generators = new Dictionary<int, Generator>();

		public Dictionary<int, SceneTriggerRoom> RoomTriggers = new Dictionary<int, SceneTriggerRoom>();

		public Dictionary<int, ResourceContainer> ResourceContainers = new Dictionary<int, ResourceContainer>();

		public Dictionary<int, SceneDoor> Doors = new Dictionary<int, SceneDoor>();

		[FormerlySerializedAs("SceneTriggerExecutors")]
		public Dictionary<int, SceneTriggerExecutor>
			SceneTriggerExecutors = new Dictionary<int, SceneTriggerExecutor>();

		public Dictionary<int, BaseSceneAttachPoint> AttachPoints = new Dictionary<int, BaseSceneAttachPoint>();

		public Dictionary<int, SceneDockingPort> DockingPorts = new Dictionary<int, SceneDockingPort>();

		public Dictionary<int, SceneSpawnPoint> SpawnPoints = new Dictionary<int, SceneSpawnPoint>();

		public Dictionary<int, SceneNameTag> NameTags = new Dictionary<int, SceneNameTag>();

		public Dictionary<int, VesselRepairPoint> RepairPoints = new Dictionary<int, VesselRepairPoint>();

		public List<SceneVesselEmblem> Emblems = new List<SceneVesselEmblem>();

		public List<DamagePointData> DamagePoints = new List<DamagePointData>();

		public float Mass;

		public SpaceObjectVessel DockedToMainVessel;

		public SpaceObjectVessel DockedToVessel;

		public List<SpaceObjectVessel> DockedVessels = new List<SpaceObjectVessel>();

		public Vector3 RelativePosition = Vector3.zero;

		public Quaternion RelativeRotation = Quaternion.identity;

		public float Temperature;

		public float Health;

		public float Armor;

		public AnimationCurve DamagePointEffectFrequency;

		public double? SelfDestructSolarSystemTime;

		public SubSystemEngine Engine;

		public SubSystemRCS RCS;

		public SubSystemFTL FTLEngine;

		public GeneratorCapacitor Capacitor;

		public SceneCargoBay CargoBay;

		public List<SpaceObjectVessel> AllDockedVessels = new List<SpaceObjectVessel>();

		public VesselBaseSystem VesselBaseSystem;

		public static double VesselDecayRateMultiplier = 1.0;

		protected List<Collider> OptimizationColliders;

		protected List<Collider> DontOptimizeColliders;

		public bool DockingControlsDisabled;

		public bool SecurityPanelsLocked;

		public string VesselRegistration;

		public string VesselName;

		public string Tag;

		public long SpawnRuleId;

		public GameScenes.SceneId SceneId;

		public bool IsDebrisFragment;

		private float posDifferenceCheck = 3.33E-05f;

		private float rotDifferenceCheck = 1E-08f;

		internal bool OffSpeedHelper = true;

		private const float OcclusionDistanceHysteresis = 5f;

		private ZeroOccluder _playerInsideOccluder;

		private ZeroOccluder _playerOutsideOccluder;

		private bool _isHiddenByDistance;

		private readonly List<Renderer> _renderersHiddenByDistance = new List<Renderer>();

		private readonly List<Light> _lightsHiddenByDistance = new List<Light>();

		public float MaxHealth { get; protected set; }

		public bool EngineOnLine => Engine != null && Engine.Status == SystemStatus.Online;

		public bool HasPower => VesselBaseSystem == null || VesselBaseSystem.Status == SystemStatus.Online;

		public bool OptimizationEnabled { get; private set; }

		public bool IsWarpOnline { get; protected set; }

		public SubSystemRadar RadarSystem { get; protected set; }

		public bool IsDocked => DockedToMainVessel != null;

		public bool IsMainVessel => MainVessel == this;

		public SpaceObjectVessel MainVessel => !(DockedToMainVessel != null) ? this : DockedToMainVessel;

		public virtual string Name => VesselRegistration.IsNullOrEmpty()
			? name
			: VesselRegistration + " " + VesselName;

		public virtual string CustomName
		{
			get
			{
				if (!VesselName.IsNullOrEmpty())
				{
					return VesselName;
				}

				if (!VesselRegistration.IsNullOrEmpty())
				{
					return VesselRegistration;
				}

				return Localization.UnknownObject;
			}
		}

		public string CommandVesselName
		{
			get
			{
				SpaceObjectVessel commandVessel =
					MainVessel.AllDockedVessels.FirstOrDefault((SpaceObjectVessel m) =>
						m.SceneId == GameScenes.SceneId.AltCorp_Command_Module);
				if (commandVessel != null)
				{
					return commandVessel.CustomName;
				}

				return MainVessel.CustomName;
			}
		}

		public List<SpaceObjectVessel> AllVessels
		{
			get
			{
				List<SpaceObjectVessel> list = new List<SpaceObjectVessel>();
				list.Add(MainVessel);
				list.AddRange(MainVessel.AllDockedVessels);
				return list;
			}
		}

		public override Vector3 Velocity => IsMainVessel ? base.Velocity : MainVessel.Velocity;

		public bool IsStation
		{
			get
			{
				return AllDockedVessels.Count > 0 && AllDockedVessels.FirstOrDefault((SpaceObjectVessel m) =>
					m.SceneId == GameScenes.SceneId.AltCorp_Command_Module) != null;
			}
		}

		public bool IsOutpost
		{
			get
			{
				return AllDockedVessels.Count > 0 && AllDockedVessels.FirstOrDefault((SpaceObjectVessel m) =>
					m.SceneId == GameScenes.SceneId.AltCorp_Command_Module) == null;
			}
		}

		public bool IsOutpostOrStation => AllDockedVessels.Count > 0;

		public float ExposureDamage =>
			World.GetVesselExposureDamage(World.SolarSystemPosition(MainVessel.transform.position).Magnitude);

		protected override bool ShouldSetLocalTransform => !IsDocked && base.ShouldSetLocalTransform;

		protected override bool ShouldUpdateTransform => !IsDocked;

		public bool SoundObjectsEnabled { get; private set; }

		private object GetVesselObject(VesselObjectType objectType, int inSceneID)
		{
			try
			{
				switch (objectType)
				{
					case VesselObjectType.SubSystem:
						return SubSystems[inSceneID];
					case VesselObjectType.Generator:
						return Generators[inSceneID];
					case VesselObjectType.RoomTrigger:
						return RoomTriggers[inSceneID];
					case VesselObjectType.ResourceContainer:
						return ResourceContainers[inSceneID];
					case VesselObjectType.Door:
						return Doors[inSceneID];
					case VesselObjectType.SceneTriggerExecutor:
						return SceneTriggerExecutors[inSceneID];
					case VesselObjectType.AttachPoint:
						return AttachPoints[inSceneID];
					case VesselObjectType.DockingPort:
						return DockingPorts[inSceneID];
					case VesselObjectType.SpawnPoint:
						return SpawnPoints[inSceneID];
					case VesselObjectType.NameTag:
						return NameTags[inSceneID];
					case VesselObjectType.RepairPoint:
						return RepairPoints[inSceneID];
					default:
						Debug.LogError("Cannot get structure object. Unsupported object type." + objectType + inSceneID);
						return null;
				}
			}
			catch
			{
				Debug.LogError("Cannot get structure object. Object ID not found." + objectType + inSceneID);
				return null;
			}
		}

		public T GetVesselObject<T>(int inSceneID)
		{
			try
			{
				if (typeof(SubSystem).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.SubSystem, inSceneID);
				}

				if (typeof(Generator).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.Generator, inSceneID);
				}

				if (typeof(SceneTriggerRoom).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.RoomTrigger, inSceneID);
				}

				if (typeof(ResourceContainer).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.ResourceContainer, inSceneID);
				}

				if (typeof(SceneDoor).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.Door, inSceneID);
				}

				if (typeof(SceneTriggerExecutor).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.SceneTriggerExecutor, inSceneID);
				}

				if (typeof(BaseSceneAttachPoint).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.AttachPoint, inSceneID);
				}

				if (typeof(SceneDockingPort).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.DockingPort, inSceneID);
				}

				if (typeof(SceneSpawnPoint).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.SpawnPoint, inSceneID);
				}

				if (typeof(SceneNameTag).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.NameTag, inSceneID);
				}

				if (typeof(VesselRepairPoint).IsAssignableFrom(typeof(T)))
				{
					return (T)GetVesselObject(VesselObjectType.RepairPoint, inSceneID);
				}

				return default(T);
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
				return default(T);
			}
		}

		public T GetStructureObject<T>(int inSceneID)
		{
			return GetVesselObject<T>(inSceneID);
		}

		public List<SceneTriggerRoom> GetRoomTriggers()
		{
			return new List<SceneTriggerRoom>(RoomTriggers.Values);
		}

		public abstract void ChangeStats(Vector3? thrust = null, Vector3? rotation = null,
			Vector3? autoStabilize = null, float? engineThrustPercentage = null, SubSystemDetails subSystem = null,
			GeneratorDetails generator = null, RoomDetails roomTrigger = null, DoorDetails door = null,
			SceneTriggerExecutorDetails sceneTriggerExecutor = null, SceneDockingPortDetails dockingPort = null,
			AttachPointDetails attachPoint = null, long? stabilizationTarget = null, SpawnPointStats spawnPoint = null,
			float? selfDestructTime = null, string emblemId = null);

		public void RecreateDockedVesselsTree()
		{
			DockedToMainVessel = null;
			DockedToVessel = null;
			RecreateDockedVesselsTree(this, null);
		}

		private void RecreateDockedVesselsTree(SpaceObjectVessel mainVessel, SpaceObjectVessel parentVessel)
		{
			AllDockedVessels.Clear();
			DockedVessels.Clear();
			foreach (SceneDockingPort value in DockingPorts.Values)
			{
				if (value.DockedToPort != null && value.DockedToPort.ParentShip != parentVessel)
				{
					SpaceObjectVessel parentShip = value.DockedToPort.ParentShip;
					parentShip.DockedToMainVessel = mainVessel;
					parentShip.DockedToVessel = this;
					parentShip.TargetPosition = null;
					parentShip.TargetRotation = null;
					parentShip.SetVelocity(Vector3.zero, Vector3.zero);
					mainVessel.AllDockedVessels.Add(parentShip);
					DockedVessels.Add(parentShip);
					parentShip.RecreateDockedVesselsTree(mainVessel, this);
				}
			}
		}

		public void ResetDockedToVessel()
		{
			foreach (SpaceObjectVessel dockedVessel in DockedVessels)
			{
				dockedVessel.DockedToVessel = this;
				dockedVessel.ResetDockedToVessel();
			}
		}

		public void SetMainVesselForChldren(SpaceObjectVessel newMainVessel)
		{
			foreach (SpaceObjectVessel dockedVessel in DockedVessels)
			{
				if (!newMainVessel.AllDockedVessels.Contains(dockedVessel))
				{
					dockedVessel.DockedToMainVessel = newMainVessel;
					newMainVessel.AllDockedVessels.Add(dockedVessel);
					dockedVessel.SetMainVesselForChldren(newMainVessel);
				}
			}
		}

		public void DbgLogDockedVesseslTree()
		{
			SpaceObjectVessel spaceObjectVessel = null;
			if (IsDocked)
			{
				spaceObjectVessel = DockedToMainVessel;
			}
			else if (AllDockedVessels.Count > 0)
			{
				spaceObjectVessel = this;
			}

			if (spaceObjectVessel != null)
			{
				spaceObjectVessel.DbgLogDockedVesslesTreeWorker(1);
			}
		}

		private void DbgLogDockedVesslesTreeWorker(int padding)
		{
			foreach (SpaceObjectVessel dockedVessel in DockedVessels)
			{
				dockedVessel.DbgLogDockedVesslesTreeWorker(padding + 1);
			}
		}

		public virtual void OnSceneLoaded()
		{
		}

		public virtual bool IsPlayerAuthorized(Player pl)
		{
			return true;
		}

		public virtual bool IsPlayerAuthorizedOrNoSecurity(Player pl)
		{
			return true;
		}

		public virtual bool IsPlayerAuthorizedOrFreeSecurity(Player pl)
		{
			return true;
		}

		private void RecalculateDifferenceChecks()
		{
			if (!(MyPlayer.Instance == null) && !(MyPlayer.Instance.transform == null))
			{
				float num = (transform.position - MyPlayer.Instance.transform.position).magnitude -
				            (float)Radius;
				if (num < 100f)
				{
					posDifferenceCheck = 1E-08f;
				}
				else if (num < 1000f)
				{
					posDifferenceCheck = 0.001f;
				}
				else if (num < 1500f)
				{
					posDifferenceCheck = num / 1000f;
				}
				else
				{
					posDifferenceCheck = num / 500f;
				}
			}
		}

		protected override bool PositionAndRotationPhysicsCheck(ref Vector3? nextPos, ref Quaternion? nextRot)
		{
			return (nextPos.HasValue &&
			        !nextPos.Value.IsEpsilonEqual(transform.localPosition, posDifferenceCheck)) ||
			       (nextRot.HasValue &&
			        !nextRot.Value.IsEpsilonEqual(transform.localRotation, rotDifferenceCheck));
		}

		public override void UpdateArtificialBodyPosition(bool updateChildren)
		{
			base.UpdateArtificialBodyPosition(updateChildren);
			if (updateChildren)
			{
				foreach (SpaceObjectVessel allDockedVessel in AllDockedVessels)
				{
					allDockedVessel.UpdateArtificialBodyPosition(updateChildren: false);
				}
			}
		}

		protected override void MoveGeometryRigidbodies(bool updateChildren)
		{
			base.MoveGeometryRigidbodies(updateChildren);
			if (ArtificialRigidbody != null)
			{
				// Attached items have their own rigidbody, which would otherwise follow the hull a physics step late.
				GeometryRoot.transform.GetPositionAndRotation(out Vector3 hullPosition, out Quaternion hullRotation);
				GeometryPlaceholder.transform.GetPositionAndRotation(out Vector3 newHullPosition, out Quaternion newHullRotation);
				Quaternion hullTurn = newHullRotation * Quaternion.Inverse(hullRotation);
				foreach (BaseSceneAttachPoint attachPoint in AttachPoints.Values)
				{
					if (attachPoint.Item != null)
					{
						attachPoint.Item.transform.parent.GetPositionAndRotation(out Vector3 slotPosition, out Quaternion slotRotation);
						attachPoint.Item.DynamicObj.RigidBody.position = newHullPosition + hullTurn * (slotPosition - hullPosition);
						attachPoint.Item.DynamicObj.RigidBody.rotation = hullTurn * slotRotation;
					}
				}
			}

			if (updateChildren)
			{
				foreach (SpaceObjectVessel allDockedVessel in AllDockedVessels)
				{
					allDockedVessel.MoveGeometryRigidbodies(updateChildren: false);
				}
			}
		}

		protected override void UpdatePositionAndRotation(bool setLocalPositionAndRotation)
		{
			if (!IsDocked && setLocalPositionAndRotation)
			{
				RecalculateDifferenceChecks();
			}

			base.UpdatePositionAndRotation(setLocalPositionAndRotation);
			UpdateDistanceOcclusion();
		}

		protected void FindOccluders()
		{
			foreach (ZeroOccluder occluder in GeometryRoot.GetComponentsInChildren<ZeroOccluder>(includeInactive: true))
			{
				if (occluder.OccluderType == ZeroOccluder.Type.PlayerInside)
				{
					_playerInsideOccluder = occluder;
				}
				else
				{
					_playerOutsideOccluder = occluder;
				}
			}
		}

		public void UpdateOcclusion()
		{
			if (MyPlayer.Instance == null)
			{
				return;
			}

			ShowGeometryHiddenByDistance();

			bool isPlayerInAssembly = MyPlayer.Instance.Parent is SpaceObjectVessel playerVessel && playerVessel.MainVessel == MainVessel;
			if (isPlayerInAssembly)
			{
				if (_playerOutsideOccluder != null)
				{
					_playerOutsideOccluder.ShowOccludedObjects(true);
				}

				if (_playerInsideOccluder != null && !IsPlayerInRoomOpenToOutside())
				{
					_playerInsideOccluder.ShowOccludedObjects(false);
				}
			}
			else
			{
				if (_playerInsideOccluder != null)
				{
					_playerInsideOccluder.ShowOccludedObjects(true);
				}

				if (_playerOutsideOccluder != null)
				{
					_playerOutsideOccluder.ShowOccludedObjects(false);
				}
			}

			UpdateDistanceOcclusion();
		}

		private void UpdateDistanceOcclusion()
		{
			if (!SceneObjectsLoaded || MyPlayer.Instance == null)
			{
				return;
			}

			float hideDistance = World.ModuleOcclusionDistance + (_isHiddenByDistance ? 0f : OcclusionDistanceHysteresis);
			bool shouldHide = MyPlayer.Instance.Parent is SpaceObjectVessel playerVessel && playerVessel != this &&
			                  playerVessel.MainVessel == MainVessel && !IsPlayerInRoomOpenToOutside() &&
			                  (MyPlayer.Instance.transform.position - transform.position).sqrMagnitude > hideDistance * hideDistance;
			if (shouldHide == _isHiddenByDistance)
			{
				return;
			}

			if (!shouldHide)
			{
				ShowGeometryHiddenByDistance();
				return;
			}

			_isHiddenByDistance = true;

			HashSet<Component> itemComponents = new HashSet<Component>();
			foreach (DynamicObject item in GeometryRoot.GetComponentsInChildren<DynamicObject>(includeInactive: true))
			{
				itemComponents.UnionWith(item.GetComponentsInChildren<Renderer>(includeInactive: true));
				itemComponents.UnionWith(item.GetComponentsInChildren<Light>(includeInactive: true));
			}

			foreach (Renderer moduleRenderer in GeometryRoot.GetComponentsInChildren<Renderer>(includeInactive: true))
			{
				if (!moduleRenderer.forceRenderingOff && !itemComponents.Contains(moduleRenderer))
				{
					moduleRenderer.forceRenderingOff = true;
					_renderersHiddenByDistance.Add(moduleRenderer);
				}
			}

			foreach (Light moduleLight in GeometryRoot.GetComponentsInChildren<Light>(includeInactive: true))
			{
				if (moduleLight.enabled && !itemComponents.Contains(moduleLight))
				{
					moduleLight.enabled = false;
					_lightsHiddenByDistance.Add(moduleLight);
				}
			}
		}

		private void ShowGeometryHiddenByDistance()
		{
			foreach (Renderer moduleRenderer in _renderersHiddenByDistance)
			{
				if (moduleRenderer != null)
				{
					moduleRenderer.forceRenderingOff = false;
				}
			}

			foreach (Light moduleLight in _lightsHiddenByDistance)
			{
				if (moduleLight != null)
				{
					moduleLight.enabled = true;
				}
			}

			_renderersHiddenByDistance.Clear();
			_lightsHiddenByDistance.Clear();
			_isHiddenByDistance = false;
		}

		private static bool IsPlayerInRoomOpenToOutside()
		{
			SceneTriggerRoom currentRoom = MyPlayer.Instance.CurrentRoomTrigger;
			SceneTriggerRoom enteredRoom = MyPlayer.Instance.EnterVesselRoomTrigger;
			return (currentRoom != null && currentRoom.DisablePlayerInsideOccluder) ||
			       (enteredRoom != null && enteredRoom.DisablePlayerInsideOccluder);
		}

		public void ActivateSelfDestruct(float time)
		{
			if (time >= 0f)
			{
				SelfDestructSolarSystemTime = World.SolarSystem.CurrentTime + time;
				float? selfDestructTime = time;
				ChangeStats(null, null, null, null, null, null, null, null, null, null, null, null, null,
					selfDestructTime);
			}
		}

		public void CancelSelfDestruct()
		{
			SelfDestructSolarSystemTime = null;
			ChangeStats(null, null, null, null, null, null, null, null, null, null, null, null, null, -1f);
		}

		public override void DestroyGeometry()
		{
			base.DestroyGeometry();
		}

		public virtual void ToggleOptimization(bool optimizationEnabled)
		{
			OptimizationEnabled = optimizationEnabled;
			if (OptimizationColliders != null && OptimizationColliders.Count > 0)
			{
				foreach (Collider optimizationCollider in OptimizationColliders)
				{
					if (optimizationCollider != null)
					{
						optimizationCollider.enabled = !optimizationEnabled;
					}
				}
			}

			bool flag = true;
			if (DontOptimizeColliders != null && DontOptimizeColliders.Count > 0)
			{
				foreach (Collider dontOptimizeCollider in DontOptimizeColliders)
				{
					if (dontOptimizeCollider != null)
					{
						dontOptimizeCollider.enabled = flag;
					}
				}
			}

			DynamicObject[] componentsInChildren = TransferableObjectsRoot.GetComponentsInChildren<DynamicObject>();
			foreach (DynamicObject dynamicObject in componentsInChildren)
			{
				if (!dynamicObject.IsAttached)
				{
					dynamicObject.ToggleKinematic(optimizationEnabled);
				}
			}

			if (optimizationEnabled)
			{
				foreach (Corpse corpse in TransferableObjectsRoot.GetComponentsInChildren<Corpse>())
				{
					corpse.ToggleKinematic(value: true);
				}
			}
		}

		public string GetDescription()
		{
			SpaceObjectVessel mainVessel = MainVessel;
			int num = mainVessel.AllDockedVessels.Count;
			if (num == 0)
			{
				if (GameScenes.Ranges.IsShip(mainVessel.SceneId))
				{
					return Localization.Ship + " - " + mainVessel.SceneId.ToLocalizedString();
				}

				return Localization.Module + " - " + mainVessel.SceneId.ToLocalizedString();
			}

			if (IsStation)
			{
				if (num < 3)
				{
					return Localization.SmallStation;
				}

				if (num < 8)
				{
					return Localization.MediumStation;
				}

				return Localization.LargeStation;
			}

			if (num < 3)
			{
				return Localization.SmallOutpost;
			}

			if (num < 6)
			{
				return Localization.MediumOutpost;
			}

			return Localization.LargeOutpost;
		}


		public double GetCompoundMass()
		{
			return MainVessel.AllVessels.Sum((SpaceObjectVessel m) => m.Mass);
		}
	}
}
