using UnityEngine;
using ZeroGravity.Objects;

namespace OpenHellion.Objects
{
	public class ImpactDetector : MonoBehaviour
	{
		public SoundEffect ImpactSound;

		public float VelocityThrashold = 0.4f;

		public float CooldownTime = 0.3f;

		private float lastImpactTime;

		private SpaceObjectTransferable refObject;

		private void Awake()
		{
			refObject = GetComponentInParent<SpaceObjectTransferable>();
		}

		private void OnCollisionEnter(Collision collision)
		{
			float magnitude = collision.relativeVelocity.magnitude;
			if (ImpactSound != null && magnitude > VelocityThrashold && Time.time - lastImpactTime > CooldownTime &&
			    (!(refObject is MyPlayer) || !(refObject as MyPlayer).FpsController.IsGrounded))
			{
				lastImpactTime = Time.time;
				PlayImpactSound(magnitude);
				if (refObject is MyPlayer myPlayer)
				{
					myPlayer.ImpactVelocity = Mathf.Max(myPlayer.ImpactVelocity, magnitude);
				}
			}
		}

		public void PlayImpactSound(float velocity)
		{
			ImpactSound.SetRTPCValue(SoundManager.ImpactVelocity, velocity);
			ImpactSound.Play();
		}
	}
}
