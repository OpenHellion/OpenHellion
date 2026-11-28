using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PlayerRoomMessage : NetworkData
	{
		public VesselObjectID ID;

		public bool? IsOutsideRoom;
	}
}
