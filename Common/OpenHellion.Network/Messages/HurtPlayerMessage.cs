using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class HurtPlayerMessage : NetworkData
	{
		public PlayerDamage Damage;

		public float Duration;
	}
}
