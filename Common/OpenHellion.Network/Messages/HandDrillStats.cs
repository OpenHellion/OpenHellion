using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class HandDrillStats : DynamicObjectStats
	{
		public long? InAsteroidGUID;
	}
}
