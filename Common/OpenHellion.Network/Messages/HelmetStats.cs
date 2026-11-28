using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class HelmetStats : DynamicObjectStats
	{
		public bool? isLightActive;

		public bool? isVisorActive;
	}
}
