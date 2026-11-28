using OpenHellion.State;

namespace OpenHellion.Data
{
	public class BatteryRechargePointData : BaseAttachPointData
	{
		public override AttachPointType AttachPointType
		{
			get { return AttachPointType.BatteryRechargePoint; }
		}
	}
}
