using UnityEngine;
using ZeroGravity.LevelDesign;

namespace ZeroGravity.Objects
{
	public class MeleeWeapon : Item
	{
		public float RateOfFire;

		private AnimatorHelper animHelper;

		private float lastAttackTime;

		private new void Awake()
		{
			base.Awake();
			animHelper = MyPlayer.Instance.animHelper;
		}

		public override bool PrimaryFunction()
		{
			Attack();
			return true;
		}

		private void Attack()
		{
			if (!(Time.time - lastAttackTime < RateOfFire))
			{
				lastAttackTime = Time.time;
				animHelper.SetParameterTrigger(AnimatorHelper.Triggers.Melee);
			}
		}

		public void MakeBulletHole(RaycastHit info, BulletsGoThrough.HitEffectType decalType)
		{
		}
	}
}
