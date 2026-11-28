using System.Collections.Generic;

namespace OpenHellion.Data
{
	public class SubSystemRefineryAuxData : SystemAuxData
	{
		public float Capacity;

		public float ProcessingTime;

		public List<RefinedResourcesData> Resources;

		public List<CargoCompartmentData> CargoCompartments;

		public override SystemAuxDataType AuxDataType
		{
			get { return SystemAuxDataType.Refinery; }
		}
	}
}
