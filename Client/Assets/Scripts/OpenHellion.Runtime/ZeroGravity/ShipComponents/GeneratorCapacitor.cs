using UnityEngine;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.ShipComponents
{
	public class GeneratorCapacitor : Generator, IPowerConsumer, IPowerProvider
	{
		[SerializeField] private ResourceRequirement[] _ResourceRequirements = new ResourceRequirement[1]
		{
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Power
			}
		};

		public float MaxCapacity;

		public float Capacity;

		public override GeneratorType Type
		{
			get { return GeneratorType.Capacitor; }
		}

		public override ResourceRequirement[] ResourceRequirements
		{
			get { return _ResourceRequirements; }
		}

		public override void SetAuxDetails(IAuxDetails auxDetails)
		{
			base.SetAuxDetails(auxDetails);
			GeneratorCapacitorAuxDetails generatorCapacitorAuxDetails = auxDetails as GeneratorCapacitorAuxDetails;
			Capacity = generatorCapacitorAuxDetails.Capacity;
			MaxCapacity = generatorCapacitorAuxDetails.MaxCapacity;
		}
	}
}
