using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RepairItemMessage : NetworkData
	{
		public long GUID;
	}
}
