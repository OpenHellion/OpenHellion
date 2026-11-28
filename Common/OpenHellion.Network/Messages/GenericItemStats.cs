using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class GenericItemStats : DynamicObjectStats
	{
		public string Look;
	}
}
