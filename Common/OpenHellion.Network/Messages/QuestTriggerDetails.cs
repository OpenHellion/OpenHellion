using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class QuestTriggerDetails
	{
		public uint ID;

		public QuestStatus Status;

		public long StationMainVesselGUID;
	}
}
