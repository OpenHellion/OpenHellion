using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class CargoBayDetails
	{
		public int InSceneID;

		public List<CargoCompartmentDetails> CargoCompartments;
	}
}
