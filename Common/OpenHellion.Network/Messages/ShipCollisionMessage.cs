using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ShipCollisionMessage : NetworkData
	{
		public float CollisionVelocity;

		public long ShipOne;

		public long ShipTwo;
	}
}
