using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class QuestDetails
	{
		public uint ID;

		public List<QuestTriggerDetails> QuestTriggers;

		public QuestStatus Status;
	}
}
