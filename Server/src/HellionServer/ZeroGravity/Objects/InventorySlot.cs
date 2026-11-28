using System.Collections.Generic;
using OpenHellion.State;
using OpenHellion.Data;

namespace ZeroGravity.Objects;

public class InventorySlot
{
	public const short NoneSlotID = -1111;

	public const short HandsSlotID = -1;

	public const short StartSlotID = 1;

	public const short OutfitSlotID = -2;

	public Inventory Inventory { get; private set; }

	public Outfit Outfit { get; private set; }

	public InventorySlotData.Type SlotType { get; private set; }

	public short SlotID { get; private set; }

	public List<ItemType> ItemTypes { get; private set; }

	public bool MustBeEmptyToRemoveOutfit { get; private set; }

	public Item Item => GetParent() is { } owner && Server.Instance.SolarSystem.State.ItemInSlot(owner.Key, LocationKind.Inventory, SlotID) is { IsValid: true } item
		? Server.Instance.GetItem(Server.Instance.SolarSystem.State.Guid(item))
		: null;

	public InventorySlot(InventorySlotData.Type slotType, short slotID, List<ItemType> itemTypes, bool mustBeEmptyToRemoveOutfit, Outfit outfit, Inventory inventory)
	{
		SlotType = slotType;
		SlotID = slotID;
		MustBeEmptyToRemoveOutfit = mustBeEmptyToRemoveOutfit;
		if (itemTypes != null)
		{
			ItemTypes = new List<ItemType>(itemTypes);
		}
		Outfit = outfit;
		Inventory = inventory;
	}

	public bool CanStoreItem(Item item)
	{
		return CanStoreItem(item.Type);
	}

	public bool CanStoreItem(ItemType itemType)
	{
		return SlotType == InventorySlotData.Type.Hands || (this == Inventory?.OutfitSlot && itemType is >= ItemType.AltairPressurisedSuit and <= (ItemType)399) || (ItemTypes?.Contains(itemType) ?? false);
	}

	public SpaceObject GetParent()
	{
		if (Inventory != null)
		{
			return Inventory.Parent;
		}
		if (Outfit != null)
		{
			return Outfit.DynamicObj;
		}
		Debug.LogError("Slot has no parent", SlotID, SlotType);
		return null;
	}

}
