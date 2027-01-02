using System;
using System.Collections.Generic;
using OpenHellion;
using UnityEngine;
using UnityEngine.AddressableAssets;
using ZeroGravity.CharacterMovement;
using ZeroGravity.LevelDesign;
using OpenHellion.Math;
using OpenHellion.Network.Messages;
using OpenHellion.Simulation;

namespace ZeroGravity.Objects
{
	public class Corpse : SpaceObjectTransferable, IClientOwnable
	{
		private class CorpsePart
		{
			public Rigidbody RBody;

			public Transform Trans;
		}

		public Inventory Inventory;

		public long OwnerId { get; set; }

		public bool IsOwner => MyPlayer.Instance != null && OwnerId == MyPlayer.Instance.Guid;

		[SerializeField] private RagdollHelper ragdollComponent;

		[SerializeField] private AnimatorHelper animHelper;

		[SerializeField] private SkinnedMeshRenderer headSkin;

		[SerializeField] private Transform outfitTransform;

		[SerializeField] private Transform basicOutfitHolder;

		[SerializeField] private Transform centerOfMass;

		private byte hipsKey = byte.MaxValue;

		private Dictionary<byte, CorpsePart> corpseParts = new Dictionary<byte, CorpsePart>();

		private float _velocityCheckTimer;

		private float _movementReceivedTime = -1f;

		private Vector3 _movementTargetPosition;

		private Quaternion _movementTargetRotation;

		private GameObject hairObject;

		public override SpaceObjectType Type => SpaceObjectType.Corpse;

		public Rigidbody RigidBody => corpseParts[hipsKey].RBody;

		public bool IsKinematic => RigidBody.isKinematic;

		public override SpaceObject Parent
		{
			get => base.Parent;
			set
			{
				base.Parent = value;
				SetParentTransferableObjectsRoot();
			}
		}

		public static Corpse Create(World world, long guid, Vector3 position, Quaternion rotation, long parentGUID, Gender gender,
			DynamicObjectDetails[] dynamicObjects)
		{
			if (world.SpaceObjectExist(guid))
			{
				return null;
			}

			if (!world.TryGetSpaceObject(parentGUID, out SpaceObject spaceObject))
			{
				Debug.LogErrorFormat("Cannot spawn corpse (guid: {0}) because there is no corpse parent (guid: {1}).", guid, parentGUID);
				return null;
			}

			string prefabName = gender == Gender.Male ? "CharacterCorpse" : "CharacterCorpseFemale";
			GameObject corpseGameObject = Addressables.InstantiateAsync(prefabName, new Vector3(20000f, 20000f, 20000f), Quaternion.identity).WaitForCompletion();
			corpseGameObject.SetActive(value: false);
			Corpse corpse = corpseGameObject.GetComponent<Corpse>();
			corpse.World = world;
			corpse.Guid = guid;
			corpse.animHelper.CreateRig();
			corpse.InitializeInventory();
			corpse.ReconnectAllBones();
			if (gender == Gender.Female)
			{
				corpse.hairObject = Addressables.InstantiateAsync("FemaleHair1").WaitForCompletion();
				corpse.hairObject.transform.parent = corpse.animHelper.GetBone(AnimatorHelper.HumanBones.Head);
				corpse.hairObject.transform.localPosition = Vector3.zero;
				corpse.hairObject.transform.localScale = Vector3.one;
			}

			corpse.gameObject.name = "Corpse_" + corpse.Guid;
			corpse.Parent = spaceObject;
			corpse.transform.SetLocalPositionAndRotation(position, rotation);
			corpse.SetKinematic(toggle: false);
			corpseGameObject.SetActive(value: true);
			corpse.ragdollComponent.ToggleRagdoll(enabled: true, corpse);
			corpse.ToggleKinematic(value: true);

			// Register before spawning the loot.
			world.AddSpaceObject(corpse);
			corpse.SpawnInventory(dynamicObjects);

			if (corpse.Inventory.ItemInHands != null)
			{
				Vector3 value = corpse.transform.parent.InverseTransformPoint(corpse.transform.position);
				world.SolarSystem.SendMoveCommand(corpse.Inventory.ItemInHands.DynamicObj, MyPlayer.Instance.Parent, null, value,
					Quaternion.identity, Vector3.zero, Vector3.zero, MyPlayer.Instance.rigidBody.linearVelocity);
			}

			return corpse;
		}

		private void SpawnInventory(DynamicObjectDetails[] dynamicObjects)
		{
			foreach (DynamicObjectDetails details in dynamicObjects ?? Array.Empty<DynamicObjectDetails>())
			{
				DynamicObject.CreateDynamicObject(World, details);
			}
		}

		private void Awake()
		{
			InitializeInventory();
		}

		public void InitializeInventory()
		{
			if (Inventory == null)
			{
				Inventory = new Inventory(this, animHelper, outfitTransform, basicOutfitHolder, RefreshOutfitData);
			}
		}

		public void ReconnectAllBones()
		{
			corpseParts.Clear();
			corpseParts = new Dictionary<byte, CorpsePart>();
			foreach (KeyValuePair<AnimatorHelper.HumanBones, Transform> bone in animHelper.GetBones())
			{
				RagdollCollider component = bone.Value.GetComponent<RagdollCollider>();
				Rigidbody rigidbody = null;
				if (component != null)
				{
					if (hipsKey == byte.MaxValue && bone.Key == AnimatorHelper.HumanBones.Hips)
					{
						hipsKey = (byte)bone.Key;
					}

					component.enabled = true;
					component.CorpseObject = this;
					rigidbody = bone.Value.GetComponent<Rigidbody>();
					if (rigidbody == null)
					{
						Debug.LogError("Missing rigidbody on ragdoll colliders" + component.name + Guid);
						return;
					}

					rigidbody.useGravity = false;
					rigidbody.isKinematic = true;
					Collider component2 = bone.Value.gameObject.GetComponent<Collider>();
					component2.isTrigger = false;
				}

				corpseParts.Add((byte)bone.Key, new CorpsePart
				{
					RBody = rigidbody,
					Trans = bone.Value.transform
				});
			}

			DynamicObject[] componentsInChildren = GetComponentsInChildren<DynamicObject>(includeInactive: true);
			foreach (DynamicObject dynamicObject in componentsInChildren)
			{
				dynamicObject.ToggleKinematic(value: true);
				dynamicObject.ToggleEnabled(isEnabled: true, toggleColliders: true);
			}

			SetKinematic(toggle: true);
		}

		private void SetKinematic(bool toggle)
		{
			foreach (KeyValuePair<byte, CorpsePart> corpsePart in corpseParts)
			{
				if (corpsePart.Value.RBody != null)
				{
					corpsePart.Value.RBody.isKinematic = toggle;
				}
			}
		}

		private void RefreshHeadBones()
		{
			Transform[] array = new Transform[headSkin.bones.Length];
			Transform bone = animHelper.GetBone(AnimatorHelper.HumanBones.Spine2);
			for (int i = 0; i < headSkin.bones.Length; i++)
			{
				array[i] = bone.FindChildByName(headSkin.bones[i].name);
			}

			headSkin.bones = array;
		}

		private void RefreshOutfitData()
		{
			Dictionary<AnimatorHelper.HumanBones, Transform> previousBones = new Dictionary<AnimatorHelper.HumanBones, Transform>(animHelper.GetBones());
			ragdollComponent.ToggleRagdoll(enabled: false, this);
			foreach (Transform previousBone in previousBones.Values)
			{
				if (previousBone.TryGetComponent(out RagdollCollider previousCollider))
				{
					previousCollider.CorpseObject = null;
				}
			}

			animHelper.CreateRig();
			ragdollComponent.RefreshRagdollVariables();
			ReconnectAllBones();
			centerOfMass.transform.parent = animHelper.GetBone(AnimatorHelper.HumanBones.Spine2);
			centerOfMass.localScale = Vector3.one;
			centerOfMass.transform.localPosition = new Vector3(-0.133f, 0.014f, 0.001f);
			centerOfMass.transform.localRotation = Quaternion.Euler(97.33099f, -90f, 0.2839966f);
			RefreshHeadBones();
			if (hairObject != null)
			{
				hairObject.transform.SetParent(animHelper.GetBone(AnimatorHelper.HumanBones.Head), worldPositionStays: false);
			}

			foreach (KeyValuePair<AnimatorHelper.HumanBones, Transform> previousBone in previousBones)
			{
				animHelper.GetBone(previousBone.Key).localRotation = previousBone.Value.localRotation;
			}

			animHelper.GetBone(AnimatorHelper.HumanBones.Hips).localPosition = previousBones[AnimatorHelper.HumanBones.Hips].localPosition;
			ragdollComponent.ToggleRagdoll(enabled: true, this);
			ToggleKinematic(!IsOwner);
		}

		public void AddForce(Vector3 force, ForceMode forceMode)
		{
			if (corpseParts.ContainsKey(hipsKey) && corpseParts[hipsKey].RBody != null)
			{
				AddForce(corpseParts[hipsKey].RBody, force, forceMode);
			}
		}

		public void AddTorque(Vector3 torque, ForceMode forceMode)
		{
			if (corpseParts.ContainsKey(hipsKey) && corpseParts[hipsKey].RBody != null)
			{
				AddTorque(corpseParts[hipsKey].RBody, torque, forceMode);
			}
		}

		public void AddForce(Rigidbody rbody, Vector3 force, ForceMode forceMode)
		{
			if (!IsOwner)
			{
				return;
			}

			rbody.isKinematic = false;
			rbody.AddForce(force, forceMode);
		}

		public void AddTorque(Rigidbody rbody, Vector3 torque, ForceMode forceMode)
		{
			if (!IsOwner)
			{
				return;
			}

			rbody.isKinematic = false;
			rbody.AddTorque(torque, forceMode);
		}

		protected override void OnDestroy()
		{
			base.OnDestroy();
			World.RemoveSpaceObject(this);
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
			if (IsOwner && wasOwner)
			{
				return;
			}

			ToggleKinematic(value: true);
			if (Parent.Guid != parentGuid)
			{
				ArtificialBody reportedParent = GetOrCreateReportedParent(parentGuid, SpaceObjectType.CorpsePivot);
				if (reportedParent == null)
				{
					return;
				}

				ChangeParent(reportedParent);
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

			_movementReceivedTime = Time.time;
			_movementTargetPosition = position;
			_movementTargetRotation = rotation;
		}

		public void Claim()
		{
			Claim(Vector3.zero);
		}

		public void Claim(Vector3 velocityChange)
		{
			if (IsDestroying || (OwnerId != 0 && !IsOwner) || Parent is SpaceObjectVessel { OptimizationEnabled: true })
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

		private void ChangeParent(ArtificialBody newParent)
		{
			Pivot pivotWeAreLeaving = Parent as Pivot;
			Parent = newParent;
			if (pivotWeAreLeaving != null)
			{
				World.RemoveSpaceObject(pivotWeAreLeaving);
				Destroy(pivotWeAreLeaving.gameObject);
			}
		}

		public override void DockedVesselParentChanged(SpaceObjectVessel vessel)
		{
			if (IsOwner)
			{
				ChangeParent(vessel);
				SendMovement(RigidBody);
			}
		}

		public override void OnGravityChanged(Vector3 oldGravity)
		{
		}

		public override void RoomChanged(SceneTriggerRoom prevRoomTrigger)
		{
			base.RoomChanged(prevRoomTrigger);
		}

		public override void EnterVessel(SpaceObjectVessel vessel)
		{
			if (IsOwner && vessel != null && Parent != vessel)
			{
				if (Parent is Pivot pivotWeAreLeaving)
				{
					RigidBody.linearVelocity += pivotWeAreLeaving.Velocity - vessel.Velocity;
				}

				ChangeParent(vessel);
				SendMovement(RigidBody);
			}
		}

		/// <inheritdoc/>
		public override void ExitVessel(bool forceExit)
		{
			if (IsOwner && Parent is SpaceObjectVessel vessel)
			{
				SendLeftVessel(vessel.MainVessel, RigidBody);
			}
		}

		public List<Item> AllItems()
		{
			List<Item> list = new List<Item>();
			if (Inventory != null)
			{
				if (Inventory.Outfit != null)
				{
					foreach (KeyValuePair<short, InventorySlot> inventorySlot in Inventory.Outfit.InventorySlots)
					{
						if (inventorySlot.Value.Item != null)
						{
							list.Add(inventorySlot.Value.Item);
						}
					}
				}

				if (Inventory.HandsSlot != null && Inventory.HandsSlot.Item != null)
				{
					list.Add(Inventory.HandsSlot.Item);
				}
			}

			if (list.Count == 0)
			{
				return null;
			}

			return list;
		}

		private void Update()
		{
			Transform parent = corpseParts[hipsKey].Trans.parent;
			corpseParts[hipsKey].Trans.parent = null;
			transform.position = corpseParts[hipsKey].Trans.position;
			transform.rotation = corpseParts[hipsKey].Trans.rotation;
			corpseParts[hipsKey].Trans.parent = parent;

			float num = Time.time - _movementReceivedTime;
			if (!IsKinematic)
			{
				if (RigidBody.linearVelocity.IsEpsilonEqual(Vector3.zero, 0.1f) && RigidBody.angularVelocity.IsEpsilonEqual(Vector3.zero, 0.5f))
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
			else if (!IsOwner && _movementReceivedTime > 0f && num < 1f)
			{
				transform.localPosition = Vector3.Lerp(transform.localPosition, _movementTargetPosition,
					Mathf.Pow(num, 0.5f));
				transform.localRotation = Quaternion.Slerp(transform.localRotation,
					_movementTargetRotation, Mathf.Pow(num, 0.5f));
			}
		}

		private void FixedUpdate()
		{
			if (IsOwner && !IsDestroying && SendMovementTime + SendMovementInterval <= Time.fixedTime)
			{
				SendMovement(RigidBody);
			}
		}

		public void ToggleKinematic(bool value)
		{
			if (!value)
			{
				_velocityCheckTimer = 0f;
			}

			RigidBody.isKinematic = value;
		}

		public void PushedByMyPlayer(Vector3 relativeVelocity)
		{
			if (IsKinematic)
			{
				Claim(relativeVelocity);
			}
		}
	}
}
