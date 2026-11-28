using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RCSAuxDetails : IAuxDetails
	{
		public float MaxOperationRate;
	}
}
