using System;
using UnityEngine;
using OpenHellion.Data;
using ZeroGravity.Objects;

[Serializable]
public class PreviewCharacterSlots
{
	public InventorySlot.Group SlotGroup;

	public ItemType ItemType;

	public Transform Point;

	public GameObject AttachedObject;
}
