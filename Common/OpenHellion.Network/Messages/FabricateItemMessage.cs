using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class FabricateItemMessage : NetworkData
	{
		public VesselObjectID ID;

		public ItemCompoundType ItemType;
	}
}
