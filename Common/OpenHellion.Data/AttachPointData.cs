using OpenHellion.State;

namespace OpenHellion.Data
{
	public class AttachPointData : BaseAttachPointData
	{
		public override AttachPointType AttachPointType
		{
			get { return AttachPointType.Simple; }
		}
	}
}
