using System;
using System.Collections.Generic;
using System.Linq;
using OpenHellion.Data;
using UnityEngine;
using ZeroGravity.Objects;

namespace ZeroGravity
{
	public class Inventory : ISlotContainer
	{
		private readonly Player _parentPlayer;

		private readonly Corpse _parentCorpse;

		private readonly MyPlayer _myPlayer;

		private readonly AnimatorHelper _animHelper;

		private readonly Transform _bodyHolder;

		private readonly Transform _basicBodyHolder;

		private readonly Action _refreshBody;

		private readonly InventorySlot _outfitSlot;

		private readonly InventorySlot _handsSlot;

		public SpaceObject Parent
		{
			get
			{
				if (_parentPlayer != null)
				{
					return _parentPlayer;
				}

				return _parentCorpse;
			}
		}

		public Outfit Outfit { get; private set; }

		public InventorySlot OutfitSlot => _outfitSlot;

		public InventorySlot HandsSlot => _handsSlot;

		public Item ItemInHands => _handsSlot.Item;

		public bool CanDrop => _animHelper.CanDrop;

		public Item AnimationItem { get; private set; }

		public InventorySlot AnimationItemStartSlot { get; private set; }

		public InventorySlot AnimationItemDestinationSlot { get; private set; }

		public bool AnimationItemDropQueued { get; private set; }

		public Item.ItemAnimationType AnimationItemAnimType { get; private set; }

		public Inventory(SpaceObject parent, AnimatorHelper aHelper, Transform bodyHolder, Transform basicBodyHolder, Action refreshBody)
		{
			_animHelper = aHelper;
			_parentPlayer = parent as Player;
			_parentCorpse = parent as Corpse;
			_myPlayer = parent as MyPlayer;
			_bodyHolder = bodyHolder;
			_basicBodyHolder = basicBodyHolder;
			_refreshBody = refreshBody;
			_handsSlot =
				InventorySlot.CreateHandsSlot(
					_animHelper.GetBone(AnimatorHelper.HumanBones.RightInteractBone).gameObject, this);
			_outfitSlot = InventorySlot.CreateOutfitSlot(Parent.gameObject, this);
		}

		public void SetAnimationItem(Item item, InventorySlot startSlot, InventorySlot destinationSlot, bool isDrop)
		{
			AnimationItem = item;
			AnimationItemStartSlot = startSlot;
			AnimationItemDestinationSlot = destinationSlot;
			AnimationItemDropQueued = isDrop;
		}

		public InventorySlot GetSlotByID(short id)
		{
			switch (id)
			{
				case -1:
					return _handsSlot;
				case -2:
					return _outfitSlot;
				default:
					if (Outfit != null)
					{
						return Outfit.GetSlotByID(id);
					}

					return null;
			}
		}

		public Dictionary<short, InventorySlot> GetAllSlots()
		{
			Dictionary<short, InventorySlot> dictionary = new Dictionary<short, InventorySlot>();
			dictionary.Add(-1, HandsSlot);
			dictionary.Add(-2, OutfitSlot);
			Dictionary<short, InventorySlot> dictionary2 = dictionary;
			if (Outfit != null)
			{
				return dictionary2.Union(Outfit.InventorySlots).ToDictionary(
					(KeyValuePair<short, InventorySlot> k) => k.Key, (KeyValuePair<short, InventorySlot> v) => v.Value);
			}

			return dictionary2;
		}

		public Dictionary<short, InventorySlot> GetSlotsByGroup(InventorySlot.Group group)
		{
			return (from m in GetAllSlots()
				where m.Value.SlotGroup == @group
				select m).ToDictionary((KeyValuePair<short, InventorySlot> k) => k.Key,
				(KeyValuePair<short, InventorySlot> v) => v.Value);
		}

		public void SetOutfit(Outfit newOutfit)
		{
			if (newOutfit == Outfit)
			{
				return;
			}

			if (_myPlayer != null)
			{
				_myPlayer.ToggleMeshRendereres(enableMesh: true);
			}

			if (Outfit != null)
			{
				ToggleHelmetAndJetpack(isWorn: false);
				foreach (InventorySlot slot in Outfit.InventorySlots.Values)
				{
					slot.SetInventory(null);
				}

				MoveBody(_bodyHolder, Outfit.OutfitTrans, isVisible: true);
				Outfit.FoldedOutfitTrans.gameObject.SetActive(value: true);
			}
			else
			{
				MoveBody(_bodyHolder, _basicBodyHolder, isVisible: false);
			}

			Outfit = newOutfit;
			if (Outfit != null)
			{
				foreach (InventorySlot slot in Outfit.InventorySlots.Values)
				{
					slot.SetInventory(this);
				}

				Outfit.transform.parent = Parent.transform;
				Outfit.FoldedOutfitTrans.gameObject.SetActive(value: false);
				MoveBody(Outfit.OutfitTrans, _bodyHolder, isVisible: true);
			}
			else
			{
				MoveBody(_basicBodyHolder, _bodyHolder, isVisible: true);
			}

			_refreshBody();
			_outfitSlot.SetItem(Outfit, sendMessage: false);
			_handsSlot.SetAttachPoint(ItemType.None,
				_animHelper.GetBone(AnimatorHelper.HumanBones.RightInteractBone).gameObject,
				hideAttachedObject: false);
			if (_parentPlayer != null)
			{
				_parentPlayer.RefreshTargetingPoints();
			}

			if (_myPlayer != null && _myPlayer.World.SimulationGUI.PlayerOverview.Inventory.gameObject.activeInHierarchy)
			{
				_myPlayer.World.SimulationGUI.PlayerOverview.Inventory.Toggle(true);
			}

			if (Outfit != null)
			{
				foreach (InventorySlot slot in Outfit.InventorySlots.Values)
				{
					if (slot.Item != null)
					{
						slot.Item.AttachToObject(slot, sendAttachMessage: false);
					}
				}

				ToggleHelmetAndJetpack(isWorn: true);
			}
		}

		private static void MoveBody(Transform from, Transform to, bool isVisible)
		{
			foreach (Transform bodyPart in from.GetChildren())
			{
				bodyPart.parent = to;
				bodyPart.localScale = Vector3.one;
				bodyPart.SetLocalPositionAndRotation(Vector3.zero, bodyPart.name == "Root" ? Quaternion.Euler(-0.0281f, 90f, -90f) : Quaternion.identity);
				bodyPart.gameObject.SetActive(isVisible);
			}
		}

		private void ToggleHelmetAndJetpack(bool isWorn)
		{
			if (_parentPlayer == null)
			{
				return;
			}

			foreach (InventorySlot slot in Outfit.InventorySlots.Values)
			{
				if (slot.Item == null || slot.SlotGroup is not (InventorySlot.Group.Helmet or InventorySlot.Group.Jetpack))
				{
					continue;
				}

				slot.Item.ChangeEquip(isWorn ? Item.EquipType.EquipInventory : Item.EquipType.Inventory, _parentPlayer);
				slot.Item.gameObject.SetActive(isWorn);
				if (!isWorn)
				{
					slot.Item.transform.parent = Outfit.transform;
				}
			}
		}

		public InventorySlot FindEmptyOutfitSlot(Item item, bool museBeEquip = false)
		{
			if (Outfit == null)
			{
				return null;
			}

			foreach (InventorySlot value in Outfit.InventorySlots.Values)
			{
				if (value.Item == null && (!museBeEquip || value.SlotType == InventorySlotData.Type.Equip) &&
				    value.CanFitItem(item))
				{
					return value;
				}
			}

			return null;
		}

		public bool DropItem(Item item, InventorySlot oldSlot)
		{
			if (_myPlayer == null)
			{
				return false;
			}

			item.RequestDrop();
			if (oldSlot != null)
			{
				if (oldSlot.SlotType == InventorySlotData.Type.Hands && oldSlot.Item == item)
				{
					RemoveItemFromHands(resetStance: true);
				}
				else
				{
					oldSlot.SetItem(null);
				}
			}

			return true;
		}

		public void AnimationItem_EventStart()
		{
			if (AnimationItem != null && _parentPlayer != null)
			{
				AnimationItem.AttachToBone(_parentPlayer, AnimatorHelper.HumanBones.RightInteractBone);
			}
		}

		public bool ItemPlacedOnSlot(Item item, InventorySlot newSlot, InventorySlot oldSlot)
		{
			if (!newSlot.CanFitItem(item) || (newSlot.Item != null && !oldSlot.CanFitItem(newSlot.Item)))
			{
				oldSlot.SetItem(item);
				return true;
			}

			return AddToInventory(item, newSlot, oldSlot);
		}

		public bool AddToInventoryOrDrop(Item item, InventorySlot oldSlot)
		{
			if (item == null)
			{
				return true;
			}

			if (!AddToInventory(item, null, oldSlot))
			{
				return false;
			}

			return true;
		}

		public bool AddToInventory(Item item, InventorySlot newSlot, InventorySlot oldSlot)
		{
			if (item == null)
			{
				return true;
			}

			item.DynamicObj.CheckNearbyObjects();
			if (newSlot == null)
			{
				newSlot = FindEmptyOutfitSlot(item);
			}

			if (newSlot == null || !newSlot.CanFitItem(item))
			{
				return false;
			}

			if (newSlot.SlotType == InventorySlotData.Type.Hands)
			{
				if (newSlot.Item != null)
				{
					if (_handsSlot.Item.CanGoDirectlyToInventory)
					{
						if (oldSlot != null && oldSlot.CanFitItem(newSlot.Item))
						{
							oldSlot.SetItem(newSlot.Item);
						}
						else
						{
							AddToInventoryOrDrop(newSlot.Item, newSlot);
						}
					}
					else
					{
						DropItem(newSlot.Item, newSlot);
					}
				}

				newSlot.SetItem(item);
			}
			else
			{
				if (newSlot.Item != null)
				{
					if (oldSlot != null && oldSlot.CanFitItem(newSlot.Item))
					{
						oldSlot.SetItem(newSlot.Item);
					}
					else
					{
						AddToInventoryOrDrop(newSlot.Item, newSlot);
					}
				}

				newSlot.SetItem(item);
			}

			return true;
		}

		public bool CanAddToInventory(Item item)
		{
			return FindEmptyOutfitSlot(item) != null;
		}

		public void ReleasePrimaryForItemInHands()
		{
			if (_handsSlot.Item != null)
			{
				_handsSlot.Item.PrimaryReleased();
			}
		}

		public void ItemAddedToHands(Item item)
		{
			if (_myPlayer != null)
			{
				_myPlayer.animHelper.OverrideItemAnimations(item.fpsAnimations, item.Type, item.NeedsFullAnimOverride,
					item);
				_myPlayer.ItemAddedToHands(item);
			}
			else if (Parent is OtherPlayer)
			{
				(Parent as OtherPlayer).tpsController.animHelper.OverrideItemAnimations(item.tpsAnimations, item.Type,
					item.NeedsFullAnimOverride, item);
			}
		}

		public void RemoveItemFromHands(bool resetStance)
		{
			_handsSlot.SetItem(null);
			if (_myPlayer != null && resetStance)
			{
				ExitCombatStance();
				_myPlayer.ResetLookingAtItem();
			}
		}

		public bool StoreItemInHands()
		{
			return _handsSlot.Item == null || AddToInventory(_handsSlot.Item, null, _handsSlot);
		}

		public void ExitCombatStance()
		{
			if (_myPlayer != null)
			{
				_myPlayer.ChangeStance(MyPlayer.PlayerStance.Passive, 1f);
				_animHelper.SetParameter(null, null, null, null, null, null, null, null, false);
			}
		}

		public bool CheckIfItemInHandsIsType<T>()
		{
			return _handsSlot.Item != null && typeof(T).IsAssignableFrom(_handsSlot.Item.GetType());
		}
	}
}
