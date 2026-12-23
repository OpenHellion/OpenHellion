using System;
using UnityEngine;
using UnityEngine.Playables;
using OpenHellion.Data;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;
using OpenHellion;
using OpenHellion.Net;

namespace ZeroGravity.LevelDesign
{
	public class AsteroidMiningPoint : MonoBehaviour, ISceneObject
	{
		[SerializeField] private int _InSceneID;

		[SerializeField] private float size = 1f;

		[NonSerialized] public SpaceObjectVessel ParentVessel;

		private World _world;

		public ResourceType ResourceType;

		public float MaxQuantity;

		public float Quantity;

		public GameObject GasBurst;

		public PlayableDirector PlayableDirector;

		public MiningPointVisual MiningPointVisual;

		public int InSceneID
		{
			get => _InSceneID;
			set => _InSceneID = value;
		}

		public void SetDetails(AsteroidMiningPointDetails ampd)
		{
			if (ampd.MaxQuantity <= float.Epsilon)
			{
				Destroy(gameObject);
				return;
			}

			if (ResourceType != ampd.ResourceType)
			{
				ResourceType = ampd.ResourceType;
				MiningPointVisual.SetMaterials(ResourceType);
			}

			MaxQuantity = ampd.MaxQuantity;
			HurtTrigger[] componentsInChildren = GetComponentsInChildren<HurtTrigger>(true);
			CelestialBody parentCelestialBody = _world.SolarSystem.GetParentCelestialBody(
				_world.SolarSystemPosition(ParentVessel.transform.position));
			if (parentCelestialBody != null)
			{
				foreach (HurtTrigger hurtTrigger in componentsInChildren)
				{
					hurtTrigger.Damage *= parentCelestialBody.AsteroidGasBurstDmgMultiplier;
				}
			}

			SetValues(ampd.Quantity, null);
		}

		public AsteroidMiningPointData GetData()
		{
			AsteroidMiningPointData asteroidMiningPointData = new AsteroidMiningPointData();
			asteroidMiningPointData.InSceneID = InSceneID;
			asteroidMiningPointData.Size = size;
			asteroidMiningPointData.Position = transform.localPosition.ToArray();
			return asteroidMiningPointData;
		}

		private void Awake()
		{
			_world ??= GameObject.Find("/World").GetComponent<World>();
			EventSystem.AddListener(typeof(MiningPointStatsMessage), MiningPointStatsMessageListener);
		}

		private void MiningPointStatsMessageListener(NetworkData data)
		{
			MiningPointStatsMessage miningPointStatsMessage = data as MiningPointStatsMessage;
			if (miningPointStatsMessage.ID.VesselGUID == ParentVessel.Guid &&
			    miningPointStatsMessage.ID.InSceneID == InSceneID)
			{
				SetValues(miningPointStatsMessage.Quantity, miningPointStatsMessage.GasBurst);
			}
		}

		private void SetValues(float? quantity, bool? gasBurst)
		{
			try
			{
				if (quantity.HasValue)
				{
					Quantity = quantity.Value;
					if (PlayableDirector != null)
					{
						PlayableDirector.time = (1f - Quantity / MaxQuantity) * 1.6666f;
						PlayableDirector.Evaluate();
					}

					MiningPointVisual.MiningPointLight.intensity =
						Mathf.GammaToLinearSpace(Quantity / MaxQuantity * 0.5f);
				}

				if (gasBurst.HasValue && gasBurst.Value && GasBurst != null)
				{
					GasBurst.gameObject.SetActive(true);
				}
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
		}

		private void OnDestroy()
		{
			EventSystem.RemoveListener(typeof(MiningPointStatsMessage), MiningPointStatsMessageListener);
		}
	}
}
