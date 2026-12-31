using UnityEngine;
using OpenHellion.Data;

namespace ZeroGravity.ShipComponents
{
	public class GeneratorAir : Generator, IPowerConsumer, ILifeProvider
	{
		[SerializeField] private ResourceRequirement[] _ResourceRequirements = new ResourceRequirement[3]
		{
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Power
			},
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Oxygen
			},
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Nitrogen
			}
		};

		public override GeneratorType Type
		{
			get { return GeneratorType.Air; }
		}

		public override ResourceRequirement[] ResourceRequirements
		{
			get { return _ResourceRequirements; }
		}
	}
}
