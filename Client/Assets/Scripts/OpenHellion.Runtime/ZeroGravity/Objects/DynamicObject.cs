using OpenHellion.Network.Messages;
using OpenHellion.Utility;
using System;
using System.Collections.Generic;
using OpenHellion;
using OpenHellion.Math;
using OpenHellion.Net;
using OpenHellion.Simulation;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering.Universal;
using ZeroGravity.CharacterMovement;
using OpenHellion.Data;
using ZeroGravity.LevelDesign;

namespace ZeroGravity.Objects
{
	[RequireComponent(typeof(Rigidbody))]
	[RequireComponent(typeof(TransitionTriggerHelper))]
	public class DynamicObject : SpaceObjectTransferable, IClientOwnable
	{
		[NonSerialized] public Rigidbody RigidBody;

		private GameObject _collisionDetector;

		public long OwnerId { get; set; }

		public bool IsOwner => MyPlayer.Instance != null && OwnerId == MyPlayer.Instance.Guid;

		private float _velocityCheckTimer;

		private float _movementReceivedTime = -1f;

		private Vector3 _movementTargetPosition;

		private Quaternion _movementTargetRotation;

		[HideInInspector] public Item Item;

		private readonly List<Collider> _collidersWithTriggerChanged = new List<Collider>();

		private Canvas[] _canvases;

		private DecalProjector[] _decals;

		public override SpaceObjectType Type => SpaceObjectType.DynamicObject;

		public float Diameter { get; private set; }

		public float Mass => RigidBody.mass;

		public override Vector3 Velocity
		{
			get => RigidBody.linearVelocity;
		}

		public Vector3 AngularVelocity
		{
			get => RigidBody.angularVelocity;
			set
			{
				if (IsOwner)
				{
					RigidBody.angularVelocity = value;
				}
			}
		}

		public bool IsKinematic => RigidBody.isKinematic;

		public bool IsAttached =>
			Item != null && (Item.InvSlot != null || Item.AttachPoint != null || Parent is DynamicObject);

		public override SpaceObject Parent
		{
			get => base.Parent;
			set
			{
				base.Parent = value;
				if (GetParent<MyPlayer>() != null)
				{
					OwnerId = MyPlayer.Instance.Guid;
				}
			}
		}

		private void Awake()
		{
			if (TransitionTrigger == null)
			{
				TransitionTrigger = GetComponent<TransitionTriggerHelper>();
			}

			if (TransitionTrigger == null)
			{
				Debug.LogError("Transition trigger not set for dynamic object" + name + gameObject.scene);
			}

			gameObject.SetLayerRecursively(LayerMask.NameToLayer("DynamicObject"), "FirstPerson", "Triggers");
			RigidBody = GetComponent<Rigidbody>();
			RigidBody.useGravity = false;
			RigidBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			Item = GetComponent<Item>();
			_canvases = GetComponentsInChildren<Canvas>(includeInactive: true);
			_decals = GetComponentsInChildren<DecalProjector>(includeInactive: true);
		}

		private void Start()
		{
			if (_canvases.Length > 0 || _decals.Length > 0)
			{
				this.InvokeRepeating(ProximityCanvasCheck, 1f, MathHelper.RandomRange(1f, 1.5f));
			}
		}

		private void ProximityCanvasCheck()
		{
			foreach (Canvas canvas in _canvases)
			{
				canvas.enabled = (MyPlayer.Instance.transform.position - canvas.transform.position).magnitude < MyPlayer.Instance.HideCanvasDistance;
			}

			foreach (DecalProjector decal in _decals)
			{
				decal.enabled = (MyPlayer.Instance.transform.position - decal.transform.position).magnitude < MyPlayer.Instance.HideCanvasDistance;
			}
		}

		private void Update()
		{
			if (!IsKinematic)
			{
				// We are simulating locally (a freshly dropped/thrown/bumped item).
				if (AngularVelocity.IsEpsilonEqual(Vector3.zero, 0.5f) && Velocity.IsEpsilonEqual(Vector3.zero, 0.1f))
				{
					_velocityCheckTimer += Time.deltaTime;
					if (_velocityCheckTimer > 1f)
					{
						ToggleKinematic(value: true);
					}
				}
				else
				{
					_velocityCheckTimer = 0f;
				}
			}
			else if (!IsOwner && !IsAttached && _movementReceivedTime > 0f)
			{
				float num = Time.realtimeSinceStartup - _movementReceivedTime;
				if (num < 1f)
				{
					transform.SetLocalPositionAndRotation(
						Vector3.Lerp(transform.localPosition, _movementTargetPosition, Mathf.Pow(num, 0.5f)),
						Quaternion.Slerp(transform.localRotation, _movementTargetRotation, Mathf.Pow(num, 0.5f)));
				}
			}
		}

		private void FixedUpdate()
		{
			if (IsDestroying || Guid == 0 || IsAttached)
			{
				return;
			}

			if (IsOwner && SendMovementTime + SendMovementInterval <= Time.fixedTime)
			{
				SendMovement(RigidBody);
			}

			if (IsInsideSpaceObject && Gravity.IsNotEpsilonZero() && !IsKinematic)
			{
				RigidBody.linearVelocity += Gravity * Time.fixedDeltaTime;
			}
		}

		public void ProcessMovementMessage(long ownerId, long parentGuid, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angularVelocity)
		{
			bool wasOwner = IsOwner;
			bool isClaimPending = wasOwner && ownerId != OwnerId && Time.time - ClaimTime < ClaimTimeout;
			if (isClaimPending && (Parent is not Pivot || Parent.Guid == parentGuid))
			{
				return;
			}

			OwnerId = ownerId;
			if (IsAttached || (IsOwner && wasOwner))
			{
				return;
			}

			ToggleKinematic(value: true);
			if (Parent == null || Parent.Guid != parentGuid)
			{
				ArtificialBody reportedParent = GetOrCreateReportedParent(parentGuid, SpaceObjectType.DynamicObjectPivot);
				if (Item == null || reportedParent == null)
				{
					return;
				}

				Item.AttachToObject(reportedParent, sendAttachMessage: false);
			}

			if (IsOwner)
			{
				Claim();
				if (!IsKinematic)
				{
					RigidBody.linearVelocity = transform.parent.TransformDirection(velocity);
					RigidBody.angularVelocity = transform.parent.TransformDirection(angularVelocity);
				}

				return;
			}

			_movementReceivedTime = Time.realtimeSinceStartup;
			_movementTargetPosition = position;
			_movementTargetRotation = rotation;
		}

		public void Claim()
		{
			Claim(Vector3.zero);
		}

		public void Claim(Vector3 velocityChange)
		{
			if (IsDestroying || IsAttached || (OwnerId != 0 && !IsOwner) || Parent is SpaceObjectVessel { OptimizationEnabled: true })
			{
				return;
			}

			bool wasOwner = IsOwner;
			OwnerId = MyPlayer.Instance.Guid;
			ToggleKinematic(value: false);
			RigidBody.linearVelocity += velocityChange;
			if (!wasOwner)
			{
				ClaimTime = Time.time;
				SendMovement(RigidBody);
			}
		}

		private bool AreAttachDataSame(DynamicObjectAttachData data)
		{
			return Parent.Type == data.ParentType && Parent.Guid == data.ParentGUID && IsAttached == data.IsAttached;
		}

		public void ApplyState(DynamicObjectStats stats, DynamicObjectAttachData attachData)
		{
			if (stats != null && Item != null)
			{
				Item.ProcesStatsData(stats);
			}

			if (attachData == null)
			{
				return;
			}

			// We simulate this object, so it has already been where the server now says it is.
			if (IsOwner && !IsAttached && !attachData.IsAttached)
			{
				return;
			}

			if ((Item != null && Item.AreAttachDataSame(attachData)) ||
			    (Item == null && AreAttachDataSame(attachData)))
			{
				return;
			}

			SpaceObject prevParent = Parent;
			if (attachData.ParentType == SpaceObjectType.DynamicObjectPivot)
			{
				ArtificialBody parent = GetParent<ArtificialBody>();
				if (parent is SpaceObjectVessel parentVessel)
				{
					parent = parentVessel.MainVessel;
				}

				if (parent == null)
				{
					Debug.LogError("Dynamic object exited vessel but we don't know from where. " + Guid + Parent +
						attachData.ParentType + attachData.ParentGUID);
					return;
				}

				if (!World.TryGetSpaceObject(PivotGuid.FromChildGuid(Guid), out Pivot pivot))
				{
					pivot = Pivot.Create(SpaceObjectType.DynamicObjectPivot, Guid, parent, isMainObject: false);
				}

				bool myPlayerIsParent = Parent is MyPlayer;
				if (Item != null)
				{
					Item.AttachToObject(pivot, sendAttachMessage: false);
				}
				else
				{
					Parent = pivot;
					SetParentTransferableObjectsRoot();
					ResetRoomTriggers();
					ToggleActive(isActive: true);
					ToggleEnabled(isEnabled: true, toggleColliders: true);
				}

				Action task = new Action(delegate
				{
					if (!myPlayerIsParent || !IsOwner)
					{
						if (attachData.LocalPosition != null)
						{
							transform.localPosition = attachData.LocalPosition.ToVector3();
						}

						if (attachData.LocalRotation != null)
						{
							transform.localRotation = attachData.LocalRotation.ToQuaternion();
						}
					}

					if (IsOwner)
					{
						if (attachData.Velocity != null)
						{
							RigidBody.linearVelocity = attachData.Velocity.ToVector3();
						}

						if (attachData.Torque != null)
						{
							AddTorque(attachData.Torque.ToVector3(), ForceMode.Impulse);
						}

						if (attachData.ThrowForce != null)
						{
							Vector3 vector = attachData.ThrowForce.ToVector3();
							if ((MyPlayer.Instance.CurrentRoomTrigger == null ||
							     !MyPlayer.Instance.CurrentRoomTrigger.UseGravity ||
							     MyPlayer.Instance.CurrentRoomTrigger.GravityForce == Vector3.zero) &&
							    prevParent == MyPlayer.Instance)
							{
								float num = MyPlayer.Instance.rigidBody.mass + Mass;
								AddForce(vector * (MyPlayer.Instance.rigidBody.mass / num), ForceMode.VelocityChange);
								MyPlayer.Instance.rigidBody.AddForce(-vector * (Mass / num), ForceMode.VelocityChange);
							}
							else
							{
								AddForce(vector, ForceMode.Impulse);
							}
						}
					}
				});
				if (Parent is MyPlayer && MyPlayer.Instance.AnimHelper.DropTask != null)
				{
					MyPlayer.Instance.AnimHelper.AfterDropTask = task;
				}
				else
				{
					task();
				}
			}
			else if (Parent is Pivot && (attachData.ParentType == SpaceObjectType.Ship ||
			                             attachData.ParentType == SpaceObjectType.Station ||
			                             attachData.ParentType == SpaceObjectType.Asteroid))
			{
				if (!(Parent is Pivot))
				{
					Debug.LogError("Entered vessel but we don't know from where." + Guid + Parent +
						attachData.ParentType + attachData.ParentGUID);
					return;
				}

				Pivot pivotWeAreLeaving = (Pivot)Parent;
				Parent = World.GetSpaceObject<SpaceObjectVessel>(attachData.ParentGUID);
				SetParentTransferableObjectsRoot();
				World.RemoveSpaceObject(pivotWeAreLeaving);
				Destroy(pivotWeAreLeaving.gameObject);
				if (Item != null)
				{
					Item.AttachToObject(Parent, sendAttachMessage: false);
					return;
				}

				ResetRoomTriggers();
				ToggleActive(isActive: true);
				ToggleEnabled(isEnabled: true, toggleColliders: true);
			}
			else if (Item != null)
			{
				Item.ProcessAttachData(attachData, prevParent);
			}
			else
			{
				Debug.LogWarning($"Attach data for '{Guid}' matched no branch, nothing was applied.");
			}
		}

		public void ResetRoomTriggers()
		{
			TransitionTrigger.ResetTriggers();
		}

		public void ToggleKinematic(bool value)
		{
			if (!IsOwner && !value)
			{
				value = true;
			}

			if (!value)
			{
				_velocityCheckTimer = 0f;
			}

			RigidBody.isKinematic = value;
		}

		public void ToggleEnabled(bool isEnabled, bool toggleColliders)
		{
			enabled = isEnabled;
			TransitionTrigger.enabled = isEnabled;
			if (toggleColliders || isEnabled)
			{
				if (Item != null && Item.CustomCollidereToggle(isEnabled))
				{
					return;
				}

				Collider[] componentsInChildren = GetComponentsInChildren<Collider>();
				foreach (Collider collider in componentsInChildren)
				{
					collider.enabled = isEnabled;
				}
			}

			if (_collisionDetector != null)
			{
				_collisionDetector.SetActive(isEnabled && !IsAttached);
			}
		}

		public void ToggleTriggerColliders(bool areCollidersTrigger)
		{
			if (areCollidersTrigger)
			{
				Collider[] componentsInChildren = Item.GetComponentsInChildren<Collider>();
				foreach (Collider collider in componentsInChildren)
				{
					if (!collider.isTrigger)
					{
						if (!_collidersWithTriggerChanged.Contains(collider))
						{
							_collidersWithTriggerChanged.Add(collider);
						}

						collider.isTrigger = true;
					}
				}
			}
			else
			{
				if (_collidersWithTriggerChanged.Count <= 0)
				{
					return;
				}

				foreach (Collider item in _collidersWithTriggerChanged)
				{
					item.isTrigger = false;
				}

				_collidersWithTriggerChanged.Clear();
			}
		}

		public void ToggleActive(bool isActive)
		{
			gameObject.SetActive(isActive);
			TransitionTrigger.enabled = isActive;
			if (_collisionDetector != null)
			{
				_collisionDetector.SetActive(isActive && !IsAttached);
			}
		}

		public void AddForce(Vector3 force, ForceMode forceMode)
		{
			if (IsOwner && !IsAttached)
			{
				if (IsKinematic)
				{
					ToggleKinematic(value: false);
				}

				RigidBody.AddForce(force, forceMode);
			}
		}

		public void AddTorque(Vector3 torque)
		{
			if (IsOwner && !IsAttached)
			{
				if (IsKinematic)
				{
					ToggleKinematic(value: false);
				}

				RigidBody.AddTorque(torque);
			}
		}

		public void AddTorque(Vector3 torque, ForceMode forceMode)
		{
			if (IsOwner && !IsAttached && !IsKinematic)
			{
				RigidBody.AddTorque(torque, forceMode);
			}
		}

		public static DynamicObject CreateDynamicObject(World world, DynamicObjectDetails details)
		{
			if (!StaticData.DynamicObjectsDataList.TryGetValue(details.ItemID, out DynamicObjectData data))
			{
				return null;
			}

			SpaceObject parent = world.GetSpaceObject<SpaceObject>(details.AttachData.ParentGUID);
			DynamicObject dynamicObject = world.GetSpaceObject<DynamicObject>(details.GUID);
			bool reused = dynamicObject != null;
			try
			{
				if (dynamicObject == null)
				{
					GameObject gameObject = Addressables.InstantiateAsync(data.PrefabName, new Vector3(20000f, 20000f, 20000f), Quaternion.identity).WaitForCompletion();
					if (gameObject == null)
					{
						Debug.LogErrorFormat("Could not load item prefab {0}", data.PrefabName);
						return null;
					}
					gameObject.SetActive(value: false);
					dynamicObject = gameObject.GetComponent<DynamicObject>();
					dynamicObject.World = world;
					dynamicObject.tag = "Untagged";
					dynamicObject.Guid = details.GUID;
					dynamicObject.name = "DynamicObject_" + details.GUID;
					gameObject.SetActive(value: true);
				}

				if (dynamicObject.Item != null)
				{
					if (details.AttachData != null)
					{
						dynamicObject.Item.ProcessAttachData(details.AttachData);
					}

					if (details.StatsData != null)
					{
						dynamicObject.Item.ProcesStatsData(details.StatsData);
					}
				}

				dynamicObject.Parent = parent;
				if (!dynamicObject.IsAttached && parent is ArtificialBody)
				{
					dynamicObject.SetParentTransferableObjectsRoot();
					dynamicObject.transform.SetLocalPositionAndRotation(details.LocalPosition.ToVector3(), details.LocalRotation.ToQuaternion());
				}

				world.AddSpaceObject(dynamicObject);

				return dynamicObject;
			}
			catch (Exception ex)
			{
				Debug.LogErrorFormat("Failed to create dynamic object {0}, prefab {1}: {2}", details.GUID,
					data.PrefabName, ex);
				if (reused)
				{
					return dynamicObject;
				}

				if (dynamicObject != null)
				{
					Destroy(dynamicObject.gameObject);
				}

				return null;
			}
		}

		protected override void OnDestroy()
		{
			base.OnDestroy();
			if (World != null)
			{
				World.RemoveSpaceObject(this);

				// Only the object leaving the hands changes what the hands slot shows.
				if (MyPlayer.Instance != null && Item != null && Item.Slot == MyPlayer.Instance.Inventory.HandsSlot)
				{
					World.InGameGUI.HelmetHud.HandsSlotUpdate();
				}
			}

			CheckNearbyObjects();
			Addressables.ReleaseInstance(gameObject);
		}

		public override void EnterVessel(SpaceObjectVessel vessel)
		{
			if (IsOwner && !IsAttached && Parent != vessel)
			{
				Pivot pivotWeAreLeaving = Parent as Pivot;
				Parent = vessel;
				transform.parent = vessel.TransferableObjectsRoot.transform;
				if (pivotWeAreLeaving != null)
				{
					RigidBody.linearVelocity += pivotWeAreLeaving.Velocity - vessel.Velocity;
					World.RemoveSpaceObject(pivotWeAreLeaving);
					Destroy(pivotWeAreLeaving.gameObject);
				}

				SendMovement(RigidBody);
			}
		}

		/// <inheritdoc/>
		public override void ExitVessel(bool forceExit)
		{
			if (IsOwner && !IsAttached && Parent is SpaceObjectVessel vessel)
			{
				SendLeftVessel(vessel.MainVessel, RigidBody);
			}
		}

		public override void DockedVesselParentChanged(SpaceObjectVessel vessel)
		{
			if (!IsOwner)
			{
				return;
			}

			if (IsAttached)
			{
				Debug.LogErrorFormat("Attached object changed parent {0}, {1}, {2}, {3}", Parent.Guid, Parent.Type, vessel.Guid, vessel.Type);
			}

			Parent = vessel;
			transform.parent = vessel.TransferableObjectsRoot.transform;
			SendMovement(RigidBody);
		}

		public override void OnGravityChanged(Vector3 oldGravity)
		{
			if (oldGravity != Vector3.zero && Gravity.IsEpsilonEqual(Vector3.zero))
			{
				Claim();
				AddForce(
					new Vector3(UnityEngine.Random.Range(0.001f, 0.05f), UnityEngine.Random.Range(0.001f, 0.05f),
						UnityEngine.Random.Range(0.001f, 0.05f)), ForceMode.Impulse);
				AddTorque(new Vector3(UnityEngine.Random.Range(0.001f, 0.05f), UnityEngine.Random.Range(0.001f, 0.05f),
					UnityEngine.Random.Range(0.001f, 0.05f)));
			}
		}

		private void OnCollisionEnter(Collision coli)
		{
			if (!IsAttached && IsKinematic)
			{
				SpaceObjectTransferable hitBy = coli.gameObject.GetComponentInParent<SpaceObjectTransferable>();
				if (IsOwner || hitBy is MyPlayer || (hitBy is IClientOwnable ownable && ownable.OwnerId == MyPlayer.Instance.Guid))
				{
					Claim(coli.relativeVelocity);
				}
			}
		}

		public override void RoomChanged(SceneTriggerRoom prevRoomTrigger)
		{
			base.RoomChanged(prevRoomTrigger);
		}

		public void CheckNearbyObjects(HashSet<DynamicObject> alreadyTraversed = null)
		{
			if (alreadyTraversed == null)
			{
				alreadyTraversed = new HashSet<DynamicObject>();
			}

			if (!alreadyTraversed.Add(this))
			{
				return;
			}

			Renderer componentInChildren = GetComponentInChildren<Renderer>();
			if (componentInChildren == null)
			{
				return;
			}

			Collider[] array =
				Physics.OverlapSphere(transform.position, componentInChildren.bounds.size.magnitude);
			foreach (Collider collider in array)
			{
				DynamicObject componentInParent = collider.GetComponentInParent<DynamicObject>();
				if (componentInParent != null && !componentInParent.IsAttached && componentInParent.IsKinematic)
				{
					Claim();
					componentInParent.CheckNearbyObjects(alreadyTraversed);
				}
			}
		}
	}
}
