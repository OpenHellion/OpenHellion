using System;
using UnityEngine;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;
using ZeroGravity.ShipComponents;
using OpenHellion.Data;

namespace ZeroGravity.LevelDesign
{
	public abstract class SceneTriggerPanels : BaseSceneTrigger, IVesselSystemAccessory
	{
		[SerializeField] private VesselSystem _baseVesselSystem;

		public override bool ExclusivePlayerLocking => false;

		public VesselSystem BaseVesselSystem
		{
			get => _baseVesselSystem;
			set => _baseVesselSystem = value;
		}

		protected override void Start()
		{
			base.Start();
			if (_baseVesselSystem == null)
			{
				_baseVesselSystem = (GetComponentInParent<GeometryRoot>().MainObject as SpaceObjectVessel).VesselBaseSystem;
			}

			_baseVesselSystem.Accessories.Add(this);
			BaseVesselSystemUpdated();
		}

		public void BaseVesselSystemUpdated()
		{
			try
			{
				if (BaseVesselSystem.Status != SystemStatus.Online)
				{
				}
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
		}
	}
}
