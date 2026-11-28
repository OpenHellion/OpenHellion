using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ServerShutDownMessage : NetworkData
	{
		public bool Restrat;

		public bool CleanRestart;
	}
}
