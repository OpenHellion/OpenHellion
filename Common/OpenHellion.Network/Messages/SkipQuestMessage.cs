using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class SkipQuestMessage : NetworkData
	{
		public uint QuestID;
	}
}
