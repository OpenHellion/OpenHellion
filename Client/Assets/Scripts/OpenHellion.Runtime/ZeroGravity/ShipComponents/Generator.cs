using System;
using System.Linq;
using UnityEngine;
using OpenHellion.Data;
using ZeroGravity.LevelDesign;
using OpenHellion.Network.Messages;

namespace ZeroGravity.ShipComponents
{
	public abstract class Generator : VesselSystem
	{
		[Space(5f)] public float OutputRate = 1f;

		[NonSerialized] public float MaxOutput;

		[SerializeField] protected SceneTriggerAnimation triggerAnimtion;

		[Space(5f)] [Multiline] public string DebugInfo;

		public abstract GeneratorType Type { get; }

		public abstract ResourceRequirement[] ResourceRequirements { get; }

		public override VesselComponentType ComponentType => VesselComponentType.Generator;

		public float GetPowerConsumption(bool? working = null)
		{
			return GetResourceRequirement(DistributionSystemType.Power, working);
		}

		public float GetResourceConsumption(DistributionSystemType type, bool? working = null)
		{
			return GetResourceRequirement(type, working);
		}

		public float GetResourceRequirement(DistributionSystemType resourceType, bool? working = null)
		{
			if (!working.HasValue && Status != SystemStatus.Online)
			{
				return 0f;
			}

			bool isWorking = working ?? (SecondaryStatus != SystemSecondaryStatus.Idle);
			float requirement = ResourceRequirements
				.Where(resourceRequirement => resourceRequirement.ResourceType == resourceType)
				.Sum(resourceRequirement => isWorking ? resourceRequirement.Nominal : resourceRequirement.Standby);
			return requirement * (resourceType == DistributionSystemType.Power ? PowerInputFactor : InputFactor);
		}

		private void Awake()
		{
			if (triggerAnimtion == null)
			{
				triggerAnimtion = GetComponent<SceneTriggerAnimation>();
			}
		}

		public virtual void SetDetails(GeneratorDetails details, bool instant = false)
		{
			Status = details.Status;
			SecondaryStatus = details.SecondaryStatus;
			MaxOutput = details.MaxOutput;
			OutputRate = details.OutputRate;
			InputFactor = details.InputFactor;
			PowerInputFactor = details.PowerInputFactor;
			AutoRestart = details.AutoRestart;
			if (details.AuxDetails != null)
			{
				SetAuxDetails(details.AuxDetails);
			}

			DebugInfo = details.DebugInfo;
			if (triggerAnimtion != null)
			{
				triggerAnimtion.ChangeState(Status == SystemStatus.Online, instant);
			}
		}

		public virtual void SetAuxDetails(IAuxDetails auxDetails)
		{
		}

		public override void SwitchOn()
		{
			RequestSwitchedState(true);
		}

		public override void SwitchOff()
		{
			RequestSwitchedState(false);
		}

		public override void Toggle()
		{
			RequestSwitchedState(!IsSwitchedOn());
		}

		private void RequestSwitchedState(bool isSwitchedOn)
		{
			_ParentVessel.ChangeStats(generator: new GeneratorDetails
			{
				InSceneID = InSceneID,
				Status = isSwitchedOn ? SystemStatus.Online : SystemStatus.Offline,
				OutputRate = OutputRate
			});
		}
	}
}
