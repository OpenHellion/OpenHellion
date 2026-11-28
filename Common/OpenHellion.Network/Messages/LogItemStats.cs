using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class LogItemStats : DynamicObjectStats
	{
		public int? LogID;
	}
}
