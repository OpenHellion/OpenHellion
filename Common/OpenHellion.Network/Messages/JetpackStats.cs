using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class JetpackStats : DynamicObjectStats
	{
		public CargoResourceData Propellant;

		public float? PropellantCapacity;

		public CargoResourceData Oxygen;

		public float? OxygenCapacity;
	}
}
