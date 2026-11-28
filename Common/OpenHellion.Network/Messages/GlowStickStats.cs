using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class GlowStickStats : DynamicObjectStats
	{
		public bool? IsOn;
	}
}
