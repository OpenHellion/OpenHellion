using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using ZeroGravity.LevelDesign;
using ZeroGravity.Objects;
using ZeroGravity.UI;
using OpenHellion.Data;

namespace ZeroGravity
{
	public class InventoryUI : MonoBehaviour
	{
		public GameObject NoSuit;

		[Title("Slots")] public Transform GroupsHolder;

		public InventoryGroupUI GroupPrefab;

		public InventorySlotUI SlotPrefab;

		public ItemSlotUI ItemSlotPrefab;

		public AttachPointSlotUI AttachPointPrefab;

		[Title("PlayerInfo")] public Text PlayerName;

		public Text ArmorValue;

		public Image HeartBeat;

		public Animator Hb;

		[Title("CharacterSlots")] public Transform HandSlot;

		public Transform PrimarySlot;

		public Transform SecondarySlot;

		public Transform SuitSlot;

		public Transform HelmetSlot;

		public Transform JetpackSlot;

		[NonSerialized] public Item SelectedItem;

		[Title("SelectedItem")]
		public GameObject SelectedItemHolder;

		public TooltipInventory SelectedItemData;

		public GameObject RemoveOutfitButton;

		public GameObject DropButton;

		public GameObject ContainerSlotsButton;

		public Transform ItemSlotsHolder;

		[Title("Tooltip")] public AbstractSlotUI HoveredSlot;

		public TooltipInventory ToolTip;

		public bool CanShowTooltip;

		[Title("Dragging")] public bool IsDragging;

		public Item DraggingItem;

		public GameObject DraggingObject;

		[Title("Other")] public GameObject OtherHolder;

		public Transform OtherGroupsHolder;

		public object LootingTarget;

		private readonly HashSet<BaseSceneAttachPoint> _apLootingList = new HashSet<BaseSceneAttachPoint>();

		private const float LootRadius = 1.65f;

		[Title("ItemSlots")] public bool ShowItemSlots;

		private InventoryGroupUI _proximityGroup;

		private InventoryGroupUI _itemSlotGroup;

		public Inventory Inventory => MyPlayer.Instance.Inventory;

		private void Awake()
		{
			PlayerName.text = MyPlayer.Instance.PlayerName;
		}

		private void OnEnable()
		{
			InventoryCharacterPreview.Instance.Camera.gameObject.SetActive(true);
			InventoryCharacterPreview.Instance.ResetPosition();
		}

		private void OnDisable()
		{
			if (InventoryCharacterPreview.Instance != null)
			{
				InventoryCharacterPreview.Instance.Camera.gameObject.SetActive(false);
			}
		}

		private void Update()
		{
			if (HoveredSlot == null && ToolTip.gameObject.activeInHierarchy)
			{
				HideTooltip();
			}

			OtherHolder.SetActive(OtherHolder.GetComponentInChildren<AbstractSlotUI>(includeInactive: true) != null);

			if (_proximityGroup != null)
			{
				ProximityLootRefresh();
			}
		}

		public void Toggle(bool val)
		{
			gameObject.SetActive(val);
			if (!val)
			{
				return;
			}

			transform.DestroyAll<InventorySlotUI>();
			transform.DestroyAll<InventoryGroupUI>();
			NoSuit.SetActive(Inventory.OutfitSlot.Item == null);
			DeselectItem();
			HideTooltip();
			UpdateArmorAndHealth();

			foreach (IGrouping<InventorySlot.Group, InventorySlot> slotsInGroup in Inventory.GetAllSlots().Values
				         .GroupBy(slot => slot.SlotGroup))
			{
				Transform slotHolder = slotsInGroup.Key switch
				{
					InventorySlot.Group.Outfit => SuitSlot,
					InventorySlot.Group.Hands => HandSlot,
					InventorySlot.Group.Helmet => HelmetSlot,
					InventorySlot.Group.Jetpack => JetpackSlot,
					InventorySlot.Group.Primary => PrimarySlot,
					InventorySlot.Group.Secondary => SecondarySlot,
					_ => CreateGroup(slotsInGroup.Key.ToLocalizedString().ToUpper(), GroupsHolder).SlotHolder
				};
				foreach (InventorySlot slot in slotsInGroup)
				{
					CreateInventorySlot(slot, slotHolder);
				}
			}

			if (LootingTarget != null && !ReferenceEquals(LootingTarget, Inventory.Outfit))
			{
				Transform lootHolder = CreateOtherGroup(Localization.Loot.ToUpper()).SlotHolder;
				if (LootingTarget is ISlotContainer slotContainer)
				{
					foreach (InventorySlot slot in slotContainer.GetAllSlots().Values.Where(slot => slot.Item != null))
					{
						CreateInventorySlot(slot, lootHolder, lootSlot: true);
					}
				}
				else if (LootingTarget is Item lootedItem)
				{
					foreach (ItemSlot slot in lootedItem.Slots.Values)
					{
						CreateItemSlot(slot, lootHolder);
					}
				}
			}

			CheckProximityAttachPoints();
		}

		private InventoryGroupUI CreateGroup(string groupName, Transform holder)
		{
			InventoryGroupUI inventoryGroupUI = Instantiate(GroupPrefab, holder);
			inventoryGroupUI.transform.Reset();
			inventoryGroupUI.Name.text = groupName;
			inventoryGroupUI.Inventory = this;
			return inventoryGroupUI;
		}

		private InventoryGroupUI CreateOtherGroup(string groupName)
		{
			InventoryGroupUI inventoryGroupUI = CreateGroup(groupName, OtherGroupsHolder);
			inventoryGroupUI.transform.SetAsFirstSibling();
			inventoryGroupUI.LootAllButton.SetActive(value: true);
			return inventoryGroupUI;
		}

		public void SelectItem(Item itm)
		{
			UpdateSelectedItemInfo(itm);
			SelectedItemData.ShowRecycleResources(itm);
			RefreshSlots();
		}

		public void UpdateSelectedItemInfo(Item itm)
		{
			SelectedItem = itm;
			SelectedItemData.CurrentItem = itm;
			SelectedItemData.FillData(itm);
			SelectedItemHolder.Activate(value: true);
			RemoveOutfitButton.SetActive(SelectedItem == SuitSlot.GetComponentInChildren<InventorySlotUI>().Item);
			RemoveOutfitButton.GetComponent<Button>().interactable = itm is Outfit && (itm as Outfit).CanRemoveOutfit();
			DropButton.SetActive(SelectedItem != SuitSlot.GetComponentInChildren<InventorySlotUI>().Item);
			ContainerSlotsButton.SetActive(SelectedItem.IsSlotContainer);
			ItemSlotsHolder.DestroyAll<AbstractSlotUI>();
			if (itm.IsSlotContainer || itm.Slots.Count <= 0)
			{
				return;
			}

			foreach (ItemSlot value in itm.Slots.Values)
			{
				CreateItemSlot(value, ItemSlotsHolder);
			}
		}

		public void DeselectItem()
		{
			SelectedItem = null;
			ShowItemSlots = false;
			CheckItemSlots();
			SelectedItemHolder.SetActive(value: false);
			DraggingItem = null;
			DraggingObject.SetActive(value: false);
			IsDragging = false;
			RefreshSlots();
		}

		public void GetTooltip()
		{
			if (!IsDragging && CanShowTooltip && !(HoveredSlot == null) && !(HoveredSlot.Item == null))
			{
				ToolTip.gameObject.SetActive(value: false);
				ToolTip.SetTooltip(HoveredSlot.Item);
				Vector3 hoveredSlotScreenPosition = HoveredSlot.GetComponent<RectTransform>().position;
				float tooltipPivotX = hoveredSlotScreenPosition.x > Screen.width / 2f ? 1 : 0;
				float tooltipPivotY = hoveredSlotScreenPosition.y > Screen.height / 2f ? 1 : 0;
				ToolTip.GetComponent<RectTransform>().pivot = new Vector2(tooltipPivotX, tooltipPivotY);
				ToolTip.GetComponent<RectTransform>().position = hoveredSlotScreenPosition;
				ToolTip.gameObject.SetActive(value: true);
			}
		}

		public void HideTooltip()
		{
			CanShowTooltip = false;
			HoveredSlot = null;
			ToolTip.gameObject.SetActive(value: false);
		}

		public void RemoveOutfit()
		{
			if (MyPlayer.Instance.Inventory.Outfit != null && MyPlayer.Instance.Inventory.Outfit.CanRemoveOutfit())
			{
				MyPlayer.Instance.Inventory.Outfit.RequestAttach(MyPlayer.Instance.Inventory.HandsSlot);
			}
		}

		public void DropItem()
		{
			SelectedItem.RequestDrop();
			DeselectItem();
		}

		public void RefreshSlots()
		{
			foreach (AbstractSlotUI slot in GetComponentsInChildren<AbstractSlotUI>(includeInactive: true))
			{
				slot.Selected.SetActive(SelectedItem != null && slot.Item == SelectedItem);
			}
		}

		private void CreateInventorySlot(InventorySlot slot, Transform holder, bool lootSlot = false)
		{
			GameObject gameObject = Instantiate(SlotPrefab.gameObject, holder);
			gameObject.transform.Reset();
			InventorySlotUI componentInChildren = gameObject.GetComponentInChildren<InventorySlotUI>();
			componentInChildren.Draggable = slot.SlotGroup != InventorySlot.Group.Outfit || !(slot.Parent is MyPlayer);
			componentInChildren.InventoryUI = this;
			componentInChildren.Slot = slot;
			componentInChildren.UpdateSlot();
			slot.UI = componentInChildren;
			slot.UI.IsLootSlot = lootSlot;
			if (Colors.ItemSlot.TryGetValue(slot.SlotGroup, out var value))
			{
				slot.UI.GetComponent<Image>().color = value;
			}
			else
			{
				slot.UI.GetComponent<Image>().color = Colors.Gray;
			}
		}

		private void CreateItemSlot(ItemSlot slot, Transform holder)
		{
			GameObject gameObject = Instantiate(ItemSlotPrefab.gameObject, holder);
			gameObject.transform.Reset();
			ItemSlotUI componentInChildren = gameObject.GetComponentInChildren<ItemSlotUI>();
			componentInChildren.InventoryUI = this;
			componentInChildren.Slot = slot;
			componentInChildren.UpdateSlot();
			slot.UI = componentInChildren;
			slot.UI.GetComponent<Image>().color = Colors.Gray;
		}

		private void CreateAPSlot(BaseSceneAttachPoint ap, Transform holder)
		{
			GameObject gameObject = Instantiate(AttachPointPrefab.gameObject, holder);
			gameObject.transform.Reset();
			AttachPointSlotUI componentInChildren = gameObject.GetComponentInChildren<AttachPointSlotUI>();
			componentInChildren.InventoryUI = this;
			componentInChildren.AttachPoint = ap;
			componentInChildren.UpdateSlot();
			ap.UI = componentInChildren;
			if (Colors.AttachPointSlotColor.TryGetValue(ap.GetType(), out var value))
			{
				ap.UI.GetComponent<Image>().color = value;
			}
			else
			{
				ap.UI.GetComponent<Image>().color = Colors.Gray;
			}
		}

		public void CheckItemSlots()
		{
			if (_itemSlotGroup != null)
			{
				Destroy(_itemSlotGroup.gameObject);
			}

			if (SelectedItem == null || !ShowItemSlots)
			{
				return;
			}

			_itemSlotGroup = CreateOtherGroup(SelectedItem.Name);
			foreach (ItemSlot slot in SelectedItem.Slots.Values)
			{
				CreateItemSlot(slot, _itemSlotGroup.SlotHolder);
			}
		}

		public void CheckProximityAttachPoints()
		{
			if (_proximityGroup != null)
			{
				Destroy(_proximityGroup.gameObject);
			}

			_apLootingList.Clear();
			fillAPList(_apLootingList);
			if (_apLootingList.Count <= 0)
			{
				return;
			}

			_proximityGroup = CreateOtherGroup(Localization.ProximityLoot.ToUpper());
			foreach (BaseSceneAttachPoint item in _apLootingList.OrderBy((BaseSceneAttachPoint m) => m.StandardTip))
			{
				if (item.Item == null || item.Item.CanPlayerPickUp(MyPlayer.Instance))
				{
					CreateAPSlot(item, _proximityGroup.SlotHolder);
				}
			}
		}

		private void ProximityLootRefresh()
		{
			HashSet<BaseSceneAttachPoint> hashSet = new HashSet<BaseSceneAttachPoint>();
			fillAPList(hashSet);
			if (hashSet.Except(_apLootingList).Count() > 0 || _apLootingList.Except(hashSet).Count() > 0)
			{
				CheckProximityAttachPoints();
			}
		}

		private void fillAPList(HashSet<BaseSceneAttachPoint> list)
		{
			Collider[] array = Physics.OverlapSphere(MyPlayer.Instance.FpsController.MainCamera.transform.position,
				LootRadius * 1.5f);
			foreach (Collider collider in array)
			{
				BaseSceneAttachPoint componentInParent = collider.GetComponentInParent<BaseSceneAttachPoint>();
				if (!(componentInParent != null))
				{
					continue;
				}

				Transform[] componentsInChildren =
					componentInParent.GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform in componentsInChildren)
				{
					Vector3 rhs = transform.position - MyPlayer.Instance.FpsController.MainCamera.transform.position;
					if (rhs.magnitude <= LootRadius &&
					    Vector3.Dot(MyPlayer.Instance.FpsController.MainCamera.transform.forward, rhs) > 0f)
					{
						list.Add(componentInParent);
						break;
					}
				}
			}
		}

		public void LootAll(Transform holder)
		{
			List<InventorySlot> skipSlots = new List<InventorySlot>();
			foreach (AbstractSlotUI slot in from m in holder.GetComponentsInChildren<AbstractSlotUI>()
			         where m.Item != null
			         select m)
			{
				InventorySlot inventorySlot = Inventory.GetAllSlots().Values
					.OrderBy((InventorySlot m) => m.SlotType == InventorySlotData.Type.Hands).FirstOrDefault(
						(InventorySlot m) => m.CanFitItem(slot.Item) && m.Item == null && !skipSlots.Contains(m));
				if (inventorySlot != null)
				{
					slot.Item.RequestAttach(inventorySlot);
					skipSlots.Add(inventorySlot);
				}
			}
		}

		public void ToggleItemSlots()
		{
			ShowItemSlots = !ShowItemSlots;
			CheckItemSlots();
		}

		public void UpdateArmorAndHealth()
		{
			if (Inventory.OutfitSlot.Item == null)
			{
				ArmorValue.text = "0 HP/s";
			}
			else
			{
				ArmorValue.text = Inventory.OutfitSlot.Item.Armor.ToString("0.0") + " HP/s";
			}

			Hb.speed = 3f - MyPlayer.Instance.Health / 100f * 2f;
			if (MyPlayer.Instance.Health < 70 && MyPlayer.Instance.Health > 30)
			{
				HeartBeat.color = Colors.Yellow;
			}
			else if (MyPlayer.Instance.Health <= 30)
			{
				HeartBeat.color = Colors.Red;
			}
			else
			{
				HeartBeat.color = Colors.White;
			}
		}
	}
}
