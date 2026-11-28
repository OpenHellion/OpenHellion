using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ConsoleMessage : NetworkData
	{
		public string Text;
	}
}
