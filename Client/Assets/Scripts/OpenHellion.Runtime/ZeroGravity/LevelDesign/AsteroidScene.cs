using UnityEngine;

namespace ZeroGravity.LevelDesign
{
	public class AsteroidScene : MonoBehaviour
	{
		[Tooltip("Unique ID for asteroid. ID will be populated automatially on save")]
		public long GUID;

		[Tooltip("Scene name used in game")] public string GameName;

		[Tooltip("Scene mass in tons")] public float Mass;

		private float _radius;

		public GameObject ExteriorObject;

		public float RelativeDensity = 2.5f;
	}
}
