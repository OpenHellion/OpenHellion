using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ServerUpdateMessage : NetworkData
	{
		public bool CleanStart;
	}
}
