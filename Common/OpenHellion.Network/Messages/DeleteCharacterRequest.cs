using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class DeleteCharacterRequest : NetworkData
	{
		public string PlayerId;
	}
}
