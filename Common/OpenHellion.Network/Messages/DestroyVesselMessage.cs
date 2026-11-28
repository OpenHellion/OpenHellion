using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class DestroyVesselMessage : NetworkData
	{
		public long GUID;
	}
}
