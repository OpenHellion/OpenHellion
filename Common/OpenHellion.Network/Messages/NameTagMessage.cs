using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class NameTagMessage : NetworkData
	{
		public VesselObjectID ID;

		public string NameTagText;
	}
}
