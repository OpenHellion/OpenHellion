using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PairedDoorsDetails
	{
		public VesselObjectID DoorID;

		public VesselObjectID PairedDoorID;
	}
}
