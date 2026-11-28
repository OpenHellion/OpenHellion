using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class SpawnObjectsWithChanceDetails
	{
		public int InSceneID;

		public float Chance;
	}
}
