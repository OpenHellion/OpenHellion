using OpenHellion.State;

namespace OpenHellion.Data
{
	public class ScrapAttachPointData : BaseAttachPointData
	{
		public override AttachPointType AttachPointType
		{
			get { return AttachPointType.Scrap; }
		}
	}
}
