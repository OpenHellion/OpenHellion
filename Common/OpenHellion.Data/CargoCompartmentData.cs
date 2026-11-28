using System.Collections.Generic;

namespace OpenHellion.Data
{
	public class CargoCompartmentData : ISceneData
	{
		public short ID;

		public List<ResourceType> AllowedResources;

		public bool AllowOnlyOneType;

		public float Capacity;

		public CargoCompartmentType Type;

		public List<CargoResourceData> Resources;
	}
}
