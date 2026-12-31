using UnityEngine;
using OpenHellion.Data;
using ZeroGravity.Objects;

namespace ZeroGravity.LevelDesign
{
	public class StructureScene : MonoBehaviour
	{
		[Tooltip("Unique ID for structure. ID will be populated automatially on save")]
		public long GUID;

		[Tooltip("Scene name used in game")] public string GameName;

		[Tooltip("Scene mass in tons")] public float Mass;

		public float HeatCollectionFactor = 10000f;

		public float HeatDissipationFactor = 20f;

		[Space(10f)] [SerializeField] private float _MaxHealth = 10000f;

		[SerializeField] private float _Health = 10000f;

		public float BaseArmor;

		public bool InvulnerableWhenDocked;

		public AnimationCurve DamageEffectsFrequency =
			new AnimationCurve(new Keyframe(0f, 5f), new Keyframe(0.3f, 0f), new Keyframe(1f, 0f));

		[Space(10f)] public SceneSpawnSettings[] SpawnSettings;

		[Space(10f)] public GameObject HullExterior;

		public float RelativeDensity = 0.5f;

		[Space(10f)] public TagChance[] AdditionalTags;

		public float MaxHealth
		{
			get => _MaxHealth;
			set => _MaxHealth = Mathf.Clamp(value, 0f, float.MaxValue);
		}

		public float Health
		{
			get => _Health;
			set => _Health = Mathf.Clamp(value, 0f, MaxHealth);
		}
	}
}
