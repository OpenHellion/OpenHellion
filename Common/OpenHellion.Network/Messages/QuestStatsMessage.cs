using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class QuestStatsMessage : NetworkData
	{
		public QuestDetails QuestDetails;
	}
}
