using UnityEngine;
using UnityEngine.EventSystems;
using ZeroGravity.LevelDesign;
using ZeroGravity.Objects;

namespace ZeroGravity.UI
{
	public class InventorySlotUI : AbstractSlotUI
	{
		public InventorySlot Slot;

		public override bool IsDisabled
		{
			get
			{
				if (InventoryUI.DraggingItem == null || InventoryUI.DraggingItem.Slot == Slot)
				{
					return false;
				}

				if (IsLootSlot || (InventoryUI.DraggingItem != null &&
				                   InventoryUI.DraggingItem.Slot is BaseSceneAttachPoint && Slot.Item != null))
				{
					return true;
				}

				return !Slot.CanFitItem(InventoryUI.DraggingItem) ||
				       (Slot.Item != null && InventoryUI.DraggingItem.Slot.Parent is Corpse);
			}
		}

		public override Item Item
		{
			get
			{
				if (Slot != null)
				{
					return Slot.Item;
				}

				return null;
			}
		}

		public override void UpdateSlot()
		{
			if (Item == null && IsLootSlot)
			{
				Destroy(gameObject);
			}
			else
			{
				Icon.sprite = Slot.GetIcon();
			}

			if (Item != null && InventoryUI.SelectedItem == Item)
			{
				InventoryUI.UpdateSelectedItemInfo(Item);
			}

			UpdateHealth();
			RefreshQuantity();
			CheckItemSlots();
			if (Slot == InventoryUI.Inventory.HandsSlot)
			{
				InventoryCharacterPreview.Instance.RefreshPreviewCharacter(InventoryUI.Inventory);
			}
		}

		public override void OnDrop(PointerEventData eventData)
		{
			if (!IsDisabled)
			{
				if (InventoryUI.DraggingItem != null)
				{
					InventoryUI.DraggingItem.RequestAttach(Slot);
				}

				if (Item == InventoryUI.SelectedItem)
				{
					InventoryUI.DeselectItem();
				}

				InventoryUI.RefreshSlots();
			}
		}
	}
}
