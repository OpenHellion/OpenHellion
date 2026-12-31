using UnityEngine;
using OpenHellion.Data;

namespace ZeroGravity.ShipComponents
{
	public class GeneratorScrubbedAir : Generator, IPowerConsumer, ILifeProvider
	{
		[SerializeField] private ResourceRequirement[] _ResourceRequirements = new ResourceRequirement[1]
		{
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Power
			}
		};

		public override GeneratorType Type
		{
			get { return GeneratorType.AirScrubber; }
		}

		public override ResourceRequirement[] ResourceRequirements
		{
			get { return _ResourceRequirements; }
		}
	}
}
