using System.Collections.Generic;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity;

public class PersistenceObjectAuxDataFabricator : PersistenceData
{
	public double TimeLeft;

	public List<ItemCompoundType> ItemsInQueue;

	public List<CargoCompartmentDetails> CargoCompartments;
}
