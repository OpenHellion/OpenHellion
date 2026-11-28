using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class DistressCallRequest : NetworkData
	{
		public long GUID;

		public bool IsDistressActive;
	}
}
