using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class WeaponStats : DynamicObjectStats
	{
		public int? CurrentMod;

		public bool? IsOn;
	}
}
