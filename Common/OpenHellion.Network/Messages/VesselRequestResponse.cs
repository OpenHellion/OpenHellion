using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselRequestResponse : NetworkData
	{
		public long GUID;

		public bool Active;

		public RescueShipMessages Message;

		public float Time;
	}
}
