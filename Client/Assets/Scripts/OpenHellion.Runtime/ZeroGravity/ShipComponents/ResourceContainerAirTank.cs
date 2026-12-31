using OpenHellion.Network.Messages;

namespace ZeroGravity.ShipComponents
{
	public class ResourceContainerAirTank : ResourceContainer
	{
		public float AirQuality = 1f;

		public override void SetAuxDetails(IAuxDetails auxDetails)
		{
			AirQuality = (auxDetails as AirTankAuxDetails).AirQuality;
		}
	}
}
