using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PortableTurretShootingMessage : NetworkData
	{
		public long TurretGUID;

		public bool IsShooting;
	}
}
