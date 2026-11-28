using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class QuestTriggerMessage : NetworkData
	{
		public uint QuestID;

		public uint TriggerID;
	}
}
