using System.Collections.Generic;

namespace ZeroGravity.Objects
{
	public interface ICargo
	{
		List<ICargoCompartment> Compartments { get; }

		string Name { get; }

		SpaceObjectVessel ParentVessel { get; }

		ICargoCompartment GetCompartment(short? id);
	}
}
