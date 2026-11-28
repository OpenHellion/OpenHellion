using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class AirTankAuxDetails : IAuxDetails
	{
		public float AirQuality;
	}
}
