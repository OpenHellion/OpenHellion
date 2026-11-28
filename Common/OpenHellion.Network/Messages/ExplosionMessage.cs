using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ExplosionMessage : NetworkData
	{
		public long ItemGUID;

		public long[] AffectedGUIDs;

		public VesselObjectID[] RepairPointIDs;
	}
}
