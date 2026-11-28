using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RagdollItemData
	{
		public float[] Position;

		public float[] LocalRotation;
	}
}
