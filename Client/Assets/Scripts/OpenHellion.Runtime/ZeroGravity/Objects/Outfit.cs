using System;
using System.Collections.Generic;
using System.Linq;
using OpenHellion.IO;
using OpenHellion.Objects;
using UnityEngine;
using OpenHellion.Data;

namespace ZeroGravity.Objects
{
	public class Outfit : Item, ISlotContainer
	{
		[Serializable]
		public class SlotGroup
		{
			[HideInInspector] public InventorySlot.Size Size = InventorySlot.Size.One;

			public InventorySlot.Group Group;

			public List<SlotInfo> Slots;
		}

		[Serializable]
		public class SlotInfo
		{
			public InventorySlotData.Type Type = InventorySlotData.Type.General;

			public bool MustBeEmptyToRemoveOutfit;

			public ControlsSubsystem.ConfigAction ShortcutKey;

			public int CycleIndex = -1;

			public List<InventorySlot.AttachData> ItemsToAttach = new List<InventorySlot.AttachData>();

			public List<ItemType> GetAttachableItemTypes()
			{
				List<ItemType> list = new List<ItemType>();
				if (ItemsToAttach != null && ItemsToAttach.Count > 0)
				{
					foreach (InventorySlot.AttachData item in ItemsToAttach)
					{
						list.Add(item.ItemType);
					}

					return list;
				}

				return list;
			}
		}

		[Serializable]
		public class Stats
		{
			public float DmgReductionTorso;

			public float DmgReductionAbdomen;

			public float DmgReductionArms;

			public float DmgReductionLegs;

			public float DmgResistanceTorso = 1f;

			public float DmgResistanceAbdomen = 1f;

			public float DmgResistanceArms = 1f;

			public float DmgResistanceLegs = 1f;

			public float CollisionResistance = 1f;

			public float MaxAngularVelocity = 20f;
		}

		public Transform OutfitTrans;

		public Transform FoldedOutfitTrans;

		public List<SkinnedMeshRenderer> ArmSkins;

		public Stats OutfitStats;

		[SerializeField] public List<SlotGroup> slotGroups;

		public Dictionary<short, InventorySlot> InventorySlots = new Dictionary<short, InventorySlot>();

		public int MaximumCycleIndex;

		public override bool IsInvetoryEquipable => true;

		public override EquipType EquipTo => EquipType.None;

		private new void Awake()
		{
			base.Awake();
			if (OutfitTrans == null)
			{
				OutfitTrans = transform.Find("Outfit");
			}

			if (FoldedOutfitTrans == null)
			{
				FoldedOutfitTrans = transform.Find("Folded");
			}

			short num = 1;
			foreach (SlotGroup slotGroup in slotGroups)
			{
				if (slotGroup.Size == 0)
				{
					slotGroup.Size = InventorySlot.Size.One;
				}

				InventorySlot.Group group = slotGroup.Group;
				foreach (SlotInfo slot in slotGroup.Slots)
				{
					if (MaximumCycleIndex < slot.CycleIndex)
					{
						MaximumCycleIndex = slot.CycleIndex;
					}

					if (slot.Type == InventorySlotData.Type.Hands)
					{
						slot.Type = InventorySlotData.Type.General;
					}

					foreach (InventorySlot.AttachData item in slot.ItemsToAttach)
					{
						if (item.Point == null)
						{
							item.Point = OutfitTrans.gameObject;
							item.HideAttachedObject = true;
						}
					}

					ControlsSubsystem.ConfigAction? shortKey = null;
					if (slot.ShortcutKey != 0)
					{
						shortKey = slot.ShortcutKey;
					}

					int cycleIndex = slot.CycleIndex;
					InventorySlots.Add(num,
						new InventorySlot(this, num, slot.Type, slotGroup.Size, group, shortKey, cycleIndex,
							slot.MustBeEmptyToRemoveOutfit, null, slot.ItemsToAttach, null));
					num = (short)(num + 1);
				}
			}

			MaximumCycleIndex++;
		}

		public InventorySlot GetSlotByID(short slotID)
		{
			if (InventorySlots.ContainsKey(slotID))
			{
				return InventorySlots[slotID];
			}

			return null;
		}

		public Dictionary<short, InventorySlot> GetAllSlots()
		{
			return InventorySlots;
		}

		public Dictionary<short, InventorySlot> GetSlotsByGroup(InventorySlot.Group group)
		{
			return (from m in GetAllSlots()
				where m.Value.SlotGroup == @group
				select m).ToDictionary((KeyValuePair<short, InventorySlot> k) => k.Key,
				(KeyValuePair<short, InventorySlot> v) => v.Value);
		}

		public bool CanRemoveOutfit()
		{
			return InvSlot == null || InvSlot.Inventory.HandsSlot.Item == null;
		}

		public override void Special()
		{
			RequestAttach(MyPlayer.Instance.Inventory.OutfitSlot);
		}

		public override DynamicObjectAuxData GetAuxData()
		{
			List<InventorySlotData> list = new List<InventorySlotData>();
			short num = 1;
			foreach (SlotGroup slotGroup in slotGroups)
			{
				foreach (SlotInfo slot in slotGroup.Slots)
				{
					list.Add(new InventorySlotData
					{
						SlotID = num++,
						SlotType = slot.Type,
						MustBeEmptyToRemoveOutfit = slot.MustBeEmptyToRemoveOutfit,
						ItemTypes = slot.GetAttachableItemTypes()
					});
				}
			}

			OutfitData baseAuxData = GetBaseAuxData<OutfitData>();
			baseAuxData.InventorySlots = list;
			baseAuxData.DamageReductionTorso = OutfitStats.DmgReductionTorso;
			baseAuxData.DamageReductionAbdomen = OutfitStats.DmgReductionAbdomen;
			baseAuxData.DamageReductionArms = OutfitStats.DmgReductionArms;
			baseAuxData.DamageReductionLegs = OutfitStats.DmgReductionLegs;
			baseAuxData.DamageResistanceTorso = OutfitStats.DmgResistanceTorso;
			baseAuxData.DamageResistanceAbdomen = OutfitStats.DmgResistanceAbdomen;
			baseAuxData.DamageResistanceArms = OutfitStats.DmgResistanceArms;
			baseAuxData.DamageResistanceLegs = OutfitStats.DmgResistanceLegs;
			baseAuxData.CollisionResistance = OutfitStats.CollisionResistance;
			return baseAuxData;
		}

		public List<Item> AllItems()
		{
			List<Item> list = new List<Item>();
			foreach (KeyValuePair<short, InventorySlot> inventorySlot in InventorySlots)
			{
				if (inventorySlot.Value.Item != null)
				{
					list.Add(inventorySlot.Value.Item);
				}
			}

			if (list.Count == 0)
			{
				return null;
			}

			return list;
		}
	}
}
