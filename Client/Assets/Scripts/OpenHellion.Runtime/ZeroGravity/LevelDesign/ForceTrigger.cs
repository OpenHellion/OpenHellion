using System.Collections.Generic;
using UnityEngine;
using OpenHellion.Data;
using ZeroGravity.Objects;

namespace ZeroGravity.LevelDesign
{
	public class ForceTrigger : BaseSceneTrigger
	{
		public float ForceIntensity = 1f;

		public bool Continuous;

		public override bool ExclusivePlayerLocking => false;

		public override bool CameraMovementAllowed => false;

		public override bool IsInteractable => false;

		public override bool IsNearTrigger => true;

		public override PlayerHandsCheckType PlayerHandsCheck => PlayerHandsCheckType.DontCheck;

		public override List<ItemType> PlayerHandsItemType => null;

		public override SceneTriggerType TriggerType => SceneTriggerType.HurtTrigger;

		private new void OnTriggerEnter(Collider coli)
		{
			if (Continuous)
			{
				return;
			}

			if (coli.gameObject == MyPlayer.Instance.gameObject)
			{
				MyPlayer.Instance.rigidBody.AddForce(transform.forward * ForceIntensity, ForceMode.VelocityChange);
				return;
			}

			DynamicObject componentInParent = coli.GetComponentInParent<DynamicObject>();
			if (componentInParent != null && componentInParent.IsOwner && !componentInParent.IsAttached)
			{
				if (componentInParent.IsKinematic)
				{
					componentInParent.ToggleKinematic(false);
				}

				componentInParent.RigidBody.linearVelocity =
					Vector3.ProjectOnPlane(componentInParent.RigidBody.linearVelocity, transform.forward) +
					transform.forward * ForceIntensity;
			}
		}

		private void OnTriggerStay(Collider coli)
		{
			if (!Continuous)
			{
				return;
			}

			if (coli.gameObject == MyPlayer.Instance.gameObject)
			{
				MyPlayer.Instance.rigidBody.AddForce(transform.forward * ForceIntensity, ForceMode.VelocityChange);
				return;
			}

			DynamicObject componentInParent = coli.GetComponentInParent<DynamicObject>();
			if (componentInParent != null && componentInParent.IsOwner && !componentInParent.IsAttached)
			{
				if (componentInParent.IsKinematic)
				{
					componentInParent.ToggleKinematic(false);
				}

				componentInParent.RigidBody.linearVelocity =
					Vector3.ProjectOnPlane(componentInParent.RigidBody.linearVelocity, transform.forward) +
					transform.forward * ForceIntensity;
			}
		}
	}
}
