using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PortableTurretStats : DynamicObjectStats
	{
		public bool? IsStunned;
	}
}
