using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselDataUpdate
	{
		public long Guid;

		public string VesselRegistration;

		public string VesselName;

		public bool? IsDistressSignalActive;

		public bool? IsAlwaysVisible;
	}
}
