using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class MiningPointStatsMessage : NetworkData
	{
		public VesselObjectID ID;

		public float? Quantity;

		public bool? GasBurst;
	}
}
