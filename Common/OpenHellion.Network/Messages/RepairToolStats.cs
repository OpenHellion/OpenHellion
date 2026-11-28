using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RepairToolStats : DynamicObjectStats
	{
		public CargoResourceData FuelResource;

		public bool? Active;
	}
}
