using System.Threading.Tasks;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects;

internal class GlowStick : Item
{
	public bool isOn;

	public override PersistenceObjectData GetPersistenceData()
	{
		PersistenceObjectDataGlowStick data = new PersistenceObjectDataGlowStick();
		FillPersistenceData(data);
		data.GlowStickData = new GlowStickData();
		FillBaseAuxData(data.GlowStickData);
		data.GlowStickData.IsOn = isOn;
		return data;
	}

	public override async Task LoadPersistenceData(PersistenceObjectData persistenceData)
	{
		await base.LoadPersistenceData(persistenceData);
		if (persistenceData is not PersistenceObjectDataGlowStick data)
		{
			Debug.LogWarning("PersistenceObjectDataGlowStick data is null", GUID);
		}
		else
		{
			await SetData(data.GlowStickData);
		}
	}
}
