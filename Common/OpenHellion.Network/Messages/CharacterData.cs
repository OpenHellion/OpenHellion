using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class CharacterData
	{
		public string DisplayName;

		public Gender Gender;

		public byte HeadType;

		public byte HairType;
	}
}
