using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class LogOutResponse : NetworkData
	{
		public LogOutResponse()
		{
			Status = MessageStatus.Success;
		}
	}
}
