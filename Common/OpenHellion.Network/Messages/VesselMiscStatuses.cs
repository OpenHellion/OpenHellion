using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselMiscStatuses
	{
		public int InSceneID;

		public CourseItemData CourseInProgress;

		public bool IsMatchedToTarget;
	}
}
