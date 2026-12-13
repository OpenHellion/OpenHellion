using System.Linq;
using System.Threading.Tasks;
using OpenHellion.State;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects;

public class Outfit : Item
{
	public float InternalTemperature;

	public float ExternalTemperature;

	public float DamageReductionTorso;

	public float DamageReductionAbdomen;

	public float DamageReductionArms;

	public float DamageReductionLegs;

	public float DamageResistanceTorso = 1f;

	public float DamageResistanceAbdomen = 1f;

	public float DamageResistanceArms = 1f;

	public float DamageResistanceLegs = 1f;

	public float CollisionResistance = 1f;

	public override async Task SetData(DynamicObjectAuxData data)
	{
		await base.SetData(data);
		Armor *= TierMultiplier;
		OutfitData od = data as OutfitData;
		State.SetInventorySlots(GUID, od.InventorySlots.Select(m => new InventorySlotRule(m.SlotID, (byte)m.SlotType, m.ItemTypes?.Select(itemType => (int)itemType).ToArray(), m.MustBeEmptyToRemoveOutfit)).ToArray());
		DamageReductionTorso = od.DamageReductionTorso;
		DamageReductionAbdomen = od.DamageReductionAbdomen;
		DamageReductionArms = od.DamageReductionArms;
		DamageReductionLegs = od.DamageReductionLegs;
		DamageResistanceTorso = od.DamageResistanceTorso;
		DamageResistanceAbdomen = od.DamageResistanceAbdomen;
		DamageResistanceArms = od.DamageResistanceArms;
		DamageResistanceLegs = od.DamageResistanceLegs;
		CollisionResistance = od.CollisionResistance;
	}

	public override PersistenceObjectData GetPersistenceData()
	{
		PersistenceObjectDataOutfit data = new PersistenceObjectDataOutfit();
		FillPersistenceData(data);
		data.OutfitData = new OutfitData();
		FillBaseAuxData(data.OutfitData);
		data.OutfitData.InventorySlots = ((OutfitData)StaticData.DynamicObjectsDataList[DynamicObj.ItemID].DefaultAuxData).InventorySlots;
		data.OutfitData.ItemType = Type;
		data.OutfitData.DamageReductionTorso = DamageReductionTorso;
		data.OutfitData.DamageReductionAbdomen = DamageReductionAbdomen;
		data.OutfitData.DamageReductionArms = DamageReductionArms;
		data.OutfitData.DamageReductionLegs = DamageReductionLegs;
		data.OutfitData.DamageResistanceTorso = DamageResistanceTorso;
		data.OutfitData.DamageResistanceAbdomen = DamageResistanceAbdomen;
		data.OutfitData.DamageResistanceArms = DamageResistanceArms;
		data.OutfitData.DamageResistanceLegs = DamageResistanceLegs;
		data.OutfitData.CollisionResistance = CollisionResistance;
		return data;
	}

	public override async Task LoadPersistenceData(PersistenceObjectData persistenceData)
	{
		if (persistenceData is not PersistenceObjectDataOutfit data)
		{
			Debug.LogWarning("PersistenceObjectDataOutfit data is null", GUID);
		}
		else
		{
			await SetData(data.OutfitData);
			await base.LoadPersistenceData(persistenceData);
		}
	}
}
