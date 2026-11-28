using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class TextChatMessage : NetworkData
	{
		public long GUID;

		public bool Local;

		public string Name;

		public string MessageText;

		public SystemMessagesTypes? MessageType;

		public string[] MessageParam;
	}
}
