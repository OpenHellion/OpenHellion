using System.Threading.Tasks;
using OpenHellion.Data;

namespace ZeroGravity.Objects;

public class GenericItem : Item
{
	public GenericItemSubType SubType;

	public override async Task SetData(DynamicObjectAuxData data)
	{
		await base.SetData(data);
		GenericItemData i = data as GenericItemData;
		SubType = i.SubType;
	}

	public override PersistenceObjectData GetPersistenceData()
	{
		PersistenceObjectDataGenericItem data = new PersistenceObjectDataGenericItem();
		FillPersistenceData(data);
		data.GenericData = new GenericItemData();
		FillBaseAuxData(data.GenericData);
		data.GenericData.SubType = SubType;
		return data;
	}

	public override async Task LoadPersistenceData(PersistenceObjectData persistenceData)
	{
		await base.LoadPersistenceData(persistenceData);
		if (persistenceData is not PersistenceObjectDataGenericItem data)
		{
			Debug.LogWarning("PersistenceObjectDataGenericItem data is null", GUID);
		}
		else
		{
			await SetData(data.GenericData);
		}
	}
}
