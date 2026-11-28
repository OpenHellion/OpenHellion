using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class MagazineStats : DynamicObjectStats
	{
		public int? BulletCount;

		public long? BulletsFrom;

		public long? BulletsTo;
	}
}
