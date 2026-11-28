using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RepairVesselMessage : NetworkData
	{
		public VesselObjectID ID;
	}
}
