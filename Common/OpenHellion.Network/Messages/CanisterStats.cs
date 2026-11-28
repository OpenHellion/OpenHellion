using System.Collections.Generic;
using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class CanisterStats : DynamicObjectStats
	{
		public List<CargoResourceData> Resources;

		public bool? UseCanister;

		public float? Capacity;
	}
}
