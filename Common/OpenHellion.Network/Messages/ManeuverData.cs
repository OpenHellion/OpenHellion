using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ManeuverData
	{
		public long GUID;

		public ManeuverType Type;

		public long ParentGUID;

		public double[] RelPosition;

		public double[] RelVelocity;
	}
}
