using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RecycleItemMessage : NetworkData
	{
		public VesselObjectID ID;

		public long? GUID;

		public RecycleMode RecycleMode;
	}
}
