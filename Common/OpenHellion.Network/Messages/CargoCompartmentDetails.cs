using System.Collections.Generic;
using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class CargoCompartmentDetails
	{
		public short ID;

		public List<CargoResourceData> Resources;
	}
}
