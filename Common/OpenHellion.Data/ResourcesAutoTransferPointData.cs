using OpenHellion.State;

namespace OpenHellion.Data
{
	public class ResourcesAutoTransferPointData : BaseAttachPointData
	{
		public override AttachPointType AttachPointType
		{
			get { return AttachPointType.ResourcesAutoTransferPoint; }
		}
	}
}
