using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ExecutorMergeDetails
	{
		public VesselObjectID ParentTriggerID;

		public VesselObjectID ChildTriggerID;
	}
}
