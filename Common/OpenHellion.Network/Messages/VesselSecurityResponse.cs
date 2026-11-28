using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselSecurityResponse : NetworkData
	{
		public long VesselGUID;

		public VesselSecurityData Data;
	}
}
