using OpenHellion.State;

namespace OpenHellion.Data
{
	public class ActiveAttachPointData : BaseAttachPointData
	{
		public override AttachPointType AttachPointType
		{
			get { return AttachPointType.Active; }
		}
	}
}
