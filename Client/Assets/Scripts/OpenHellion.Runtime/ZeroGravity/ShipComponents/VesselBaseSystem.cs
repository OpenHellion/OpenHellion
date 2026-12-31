using UnityEngine;
using OpenHellion.Data;

namespace ZeroGravity.ShipComponents
{
	public class VesselBaseSystem : SubSystem, IPowerConsumer
	{
		[SerializeField] private ResourceRequirement[] _ResourceRequirements = new ResourceRequirement[1]
		{
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Power,
				Nominal = 100f,
				Standby = 100f
			}
		};

		public override ResourceRequirement[] ResourceRequirements => _ResourceRequirements;

		public override SubSystemType Type => SubSystemType.VesselBasePowerConsumer;
	}
}
