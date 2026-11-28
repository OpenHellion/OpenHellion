using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class AttachPointDetails
	{
		public int InSceneID;

		public IAuxDetails AuxDetails;
	}
}
