using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class AsteroidMiningPointDetails
	{
		public int InSceneID;

		public ResourceType ResourceType;

		public float Quantity;

		public float MaxQuantity;
	}
}
