using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PlayerDrillingMessage : NetworkData
	{
		public bool IsDrilling;

		public long DrillersGUID;

		public bool DontPlayEffect;

		public VesselObjectID MiningPointID;

		public float MiningTime;
	}
}
