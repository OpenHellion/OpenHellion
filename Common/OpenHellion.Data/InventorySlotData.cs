using System.Collections.Generic;

namespace OpenHellion.Data
{
	public class InventorySlotData
	{
		public enum Type
		{
			Hands = 0,
			General = 1,
			Equip = 2
		}

		public short SlotID;

		public Type SlotType;

		public List<ItemType> ItemTypes;

		public bool MustBeEmptyToRemoveOutfit;
	}
}
