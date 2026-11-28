using System.Collections.Generic;
using OpenHellion.Data;

namespace ZeroGravity;

public class PersistenceObjectDataCargo : PersistenceObjectData
{
	public int InSceneID;

	public List<CargoCompartmentData> CargoCompartments;

	public PersistenceData AuxData;
}
