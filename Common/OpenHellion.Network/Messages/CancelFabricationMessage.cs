using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class CancelFabricationMessage : NetworkData
	{
		public VesselObjectID ID;

		public bool CurrentItemOnly;
	}
}
