using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class TurretShootingMessage : NetworkData
	{
		public ShotData ShotData;
	}
}
