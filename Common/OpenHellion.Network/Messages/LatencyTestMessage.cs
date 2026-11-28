using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class LatencyTestMessage : NetworkData
	{
		public new MessageStatus Status = MessageStatus.Heartbeat;
	}
}
