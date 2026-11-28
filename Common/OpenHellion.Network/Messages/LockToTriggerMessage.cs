using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class LockToTriggerMessage : NetworkData
	{
		public VesselObjectID TriggerID;
	}
}
