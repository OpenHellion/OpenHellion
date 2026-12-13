using System;
using System.Collections.Generic;
using System.Linq;
using OpenHellion.State;
using OpenHellion.Data;

namespace ZeroGravity.Objects;

public class Inventory
{
	public const short NoneSlotID = -1111;

	public const short HandsSlotID = -1;

	public const short OutfitSlotID = -2;

	private static readonly InventorySlotRule[] HandsAndOutfitSlots =
	[
		new InventorySlotRule(HandsSlotID, (byte)InventorySlotData.Type.Hands, null, mustBeEmptyToRemoveOutfit: true),
		new InventorySlotRule(OutfitSlotID, (byte)InventorySlotData.Type.Equip, null, mustBeEmptyToRemoveOutfit: false)
	];

	private Player parentPlayer;

	private Corpse parentCorpse;

	private static SolarSystemState State => Server.Instance.SolarSystem.State;

	public Outfit CurrentOutfit => ItemIn(Parent.Key, OutfitSlotID) as Outfit;

	public Item ItemInHands => ItemIn(Parent.Key, HandsSlotID);

	public SpaceObject Parent => (SpaceObject)parentPlayer ?? parentCorpse;

	public Inventory(Player pl)
	{
		parentPlayer = pl;
		parentCorpse = null;
		State.SetInventorySlots(pl.Key, HandsAndOutfitSlots);
	}

	public static Item ItemIn(long ownerKey, short slotId)
	{
		ItemId item = State.ItemInSlot(ownerKey, LocationKind.Inventory, slotId);
		return item.IsValid ? Server.Instance.GetItem(State.Guid(item)) : null;
	}

	public static bool CanStoreItem(InventorySlotRule slot, ItemType itemType)
	{
		return slot.SlotType == (byte)InventorySlotData.Type.Hands
			|| (slot.SlotId == OutfitSlotID && itemType is >= ItemType.AltairPressurisedSuit and <= (ItemType)399)
			|| (slot.AcceptedItemTypes != null && Array.IndexOf(slot.AcceptedItemTypes, (int)itemType) >= 0);
	}

	public T Equipped<T>() where T : Item
	{
		if (CurrentOutfit is not { } outfit)
		{
			return null;
		}
		return State.InventorySlots(outfit.GUID).Where(m => m.SlotType == (byte)InventorySlotData.Type.Equip).Select(m => ItemIn(outfit.GUID, m.SlotId)).OfType<T>().FirstOrDefault();
	}

	public void ChangeParent(Corpse corpse)
	{
		List<(Item Item, short Slot)> carried = [(ItemInHands, HandsSlotID), (ItemIn(Parent.Key, OutfitSlotID), OutfitSlotID)];
		parentPlayer = null;
		parentCorpse = corpse;
		State.SetInventorySlots(corpse.Key, HandsAndOutfitSlots);
		foreach ((Item item, short slot) in carried.Where(m => m.Item != null))
		{
			item.DynamicObj.MoveTo(new ItemLocation(LocationKind.Inventory, corpse.Key, slot));
		}
	}

	public Item GetHandsItemIfType<T>()
	{
		if (ItemInHands != null && typeof(T).IsAssignableFrom(ItemInHands.GetType()))
		{
			return ItemInHands;
		}
		return null;
	}

	private bool EquipOutfit(Outfit outfit)
	{
		if (CurrentOutfit != null || !outfit.DynamicObj.MoveTo(new ItemLocation(LocationKind.Inventory, Parent.Key, OutfitSlotID)))
		{
			return false;
		}
		if (parentPlayer != null)
		{
			outfit.ExternalTemperature = parentPlayer.AmbientTemperature.HasValue ? parentPlayer.AmbientTemperature.Value : parentPlayer.CoreTemperature;
			outfit.InternalTemperature = parentPlayer.CoreTemperature;
		}
		return true;
	}

	public bool AddItemToInventory(Item item, short slotID)
	{
		if (item is Outfit outfit && slotID == OutfitSlotID)
		{
			return EquipOutfit(outfit);
		}
		long ownerKey = slotID == HandsSlotID ? Parent.Key : CurrentOutfit?.GUID ?? 0;
		bool slotFound = State.TryGetInventorySlot(ownerKey, slotID, out InventorySlotRule newSlot);
		if (!slotFound || !CanStoreItem(newSlot, item.Type))
		{
			Debug.LogWarning("AddItemToInventory refused", item.GUID, item.Type, "requestedSlot", slotID,
				"slotFound", slotFound, "canStore", slotFound && CanStoreItem(newSlot, item.Type),
				"hasOutfit", CurrentOutfit != null,
				"outfitSlotIds", CurrentOutfit == null ? "none" : string.Join(",", State.InventorySlots(CurrentOutfit.GUID).Select(m => m.SlotId)));
			return false;
		}

		ItemLocation destination = new(LocationKind.Inventory, ownerKey, slotID);
		Item displaced = ItemIn(ownerKey, slotID);
		if (displaced == item)
		{
			return true;
		}
		if (displaced != null)
		{
			ItemLocation origin = State.Location(item.DynamicObj.Row);
			ItemLocation refuge = origin.Kind switch
			{
				LocationKind.ItemSlot when origin.ParentKey != displaced.GUID && item.DynamicObj.Parent is DynamicObject { Item.Slots: { } slots } && slots.TryGetValue(origin.SlotId, out ItemSlot containerSlot) && containerSlot.CanFitItem(displaced) => origin,
				LocationKind.Inventory when origin.SlotId != OutfitSlotID && State.TryGetInventorySlot(origin.ParentKey, origin.SlotId, out InventorySlotRule originSlot) && CanStoreItem(originSlot, displaced.Type) => origin,
				LocationKind.Inventory when CurrentOutfit is { } currentOutfit => State.InventorySlots(currentOutfit.GUID)
					.Where(m => ItemIn(currentOutfit.GUID, m.SlotId) == null && CanStoreItem(m, displaced.Type))
					.Select(m => new ItemLocation(LocationKind.Inventory, currentOutfit.GUID, m.SlotId))
					.FirstOrDefault(),
				_ => default
			};
			if (refuge.Kind == LocationKind.None)
			{
				return false;
			}
			item.DynamicObj.MoveTo(default);
			displaced.DynamicObj.MoveTo(refuge);
		}
		return item.DynamicObj.MoveTo(destination);
	}
}
