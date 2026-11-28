using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ShipStatsMessage : NetworkData
	{
		public long Guid;

		public VesselObjects VesselObjects;

		public float? Temperature;

		public float? Health;

		public float? Armor;

		public float? SelfDestructTime;

		public long? TargetStabilizationGuid;
	}
}
