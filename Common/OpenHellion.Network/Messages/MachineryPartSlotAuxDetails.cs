using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class MachineryPartSlotAuxDetails : IAuxDetails
	{
		public bool IsActive;
	}
}
