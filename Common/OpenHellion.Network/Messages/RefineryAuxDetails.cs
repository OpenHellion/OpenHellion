using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class RefineryAuxDetails : IAuxDetails
	{
		public List<CargoCompartmentDetails> CargoCompartments;
	}
}
