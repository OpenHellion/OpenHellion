using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PlayerDamage
	{
		public HurtType HurtType;

		public float Amount;
	}
}
