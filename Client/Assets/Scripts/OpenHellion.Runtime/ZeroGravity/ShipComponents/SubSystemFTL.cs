using System.Collections.Generic;
using UnityEngine;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.ShipComponents
{
	public class SubSystemFTL : SubSystem, IPowerConsumer
	{
		[SerializeField] private ResourceRequirement[] _ResourceRequirements = new ResourceRequirement[1]
		{
			new ResourceRequirement
			{
				ResourceType = DistributionSystemType.Power
			}
		};

		public WarpData[] WarpsData;

		public List<SoundEffect> WarpSounds;

		public int MaxWarp;

		public float TowingCapacity;

		public override SubSystemType Type
		{
			get { return SubSystemType.FTL; }
		}

		public override ResourceRequirement[] ResourceRequirements
		{
			get { return _ResourceRequirements; }
		}

		public Dictionary<int, float?> WarpCellsFuel { get; private set; }

		public override void SetAuxDetails(IAuxDetails auxDetails)
		{
			base.SetAuxDetails(auxDetails);
			FTLAuxDetails fTLAuxDetails = auxDetails as FTLAuxDetails;
			WarpCellsFuel = fTLAuxDetails.WarpCellsFuel;
			MaxWarp = fTLAuxDetails.MaxWarp;
			TowingCapacity = fTLAuxDetails.TowingCapacity;
		}
	}
}
