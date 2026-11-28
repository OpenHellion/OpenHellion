using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class DestroyObjectMessage : NetworkData
	{
		public SpaceObjectType ObjectType;

		public long ID;
	}
}
