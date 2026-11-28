using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class BatteryStats : DynamicObjectStats
	{
		public float? CurrentPower;

		public float? MaxPower;
	}
}
