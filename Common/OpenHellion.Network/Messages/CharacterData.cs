using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class CharacterData
	{
		public string Name;

		public Gender Gender;

		public byte HeadType;

		public byte HairType;
	}
}
