using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class GeneratorCapacitorAuxDetails : IAuxDetails
	{
		public float MaxCapacity;

		public float Capacity;

		public float CapacityChangeRate;
	}
}
