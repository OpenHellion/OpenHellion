using System.Collections.Generic;
using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class FabricatorAuxDetails : IAuxDetails
	{
		public float CurrentTimeLeft;

		public float TotalTimeLeft;

		public List<ItemCompoundType> ItemsInQueue;

		public List<CargoCompartmentDetails> CargoCompartments;
	}
}
