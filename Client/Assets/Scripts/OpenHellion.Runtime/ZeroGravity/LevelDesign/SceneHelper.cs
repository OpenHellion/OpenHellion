using System.Collections.Generic;
using System.Linq;
using OpenHellion;
using UnityEngine;
using OpenHellion.Data;
using ZeroGravity.Effects;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;
using ZeroGravity.ShipComponents;

namespace ZeroGravity.LevelDesign
{
	public static class SceneHelper
	{
		public static void FillSubSystems(SpaceObjectVessel vessel, GameObject sceneRoot,
			Dictionary<int, SubSystem> subSystems, List<SubSystemDetails> subSystemsDetails)
		{
			foreach (SubSystem subSystem in sceneRoot.GetComponentsInChildren<SubSystem>())
			{
				subSystems[subSystem.InSceneID] = subSystem;
				subSystem.SetParentVessel(vessel);
				SubSystemDetails details = subSystemsDetails?.Find(m => m.InSceneID == subSystem.InSceneID);
				if (details != null)
				{
					subSystem.SetDetails(details, instant: true);
				}
			}
		}

		public static void FillGenerators(SpaceObjectVessel vessel, GameObject sceneRoot,
			Dictionary<int, Generator> generators, List<GeneratorDetails> generatorsDetails)
		{
			foreach (Generator generator in sceneRoot.GetComponentsInChildren<Generator>())
			{
				generators[generator.InSceneID] = generator;
				generator.SetParentVessel(vessel);
				GeneratorDetails details = generatorsDetails?.Find(m => m.InSceneID == generator.InSceneID);
				if (details != null)
				{
					generator.SetDetails(details);
				}
			}
		}

		public static void FillRoomTriggers(SpaceObjectVessel vessel, GameObject sceneRoot,
			Dictionary<int, SceneTriggerRoom> roomTriggers, List<RoomDetails> roomTriggersDetails)
		{
			foreach (SceneTriggerRoom roomTrigger in sceneRoot.GetComponentsInChildren<SceneTriggerRoom>())
			{
				roomTriggers[roomTrigger.InSceneID] = roomTrigger;
				roomTrigger.ParentVessel = vessel;
				RoomDetails details = roomTriggersDetails?.Find(m => m.InSceneID == roomTrigger.InSceneID);
				if (details != null)
				{
					roomTrigger.UseGravity = details.UseGravity;
					roomTrigger.AirPressure = details.AirPressure;
					roomTrigger.AirQuality = details.AirQuality;
				}
			}
		}

		public static void FillNameTags(Ship ship, GameObject sceneRoot, Dictionary<int, SceneNameTag> nameTags)
		{
			foreach (SceneNameTag nameTag in sceneRoot.GetComponentsInChildren<SceneNameTag>(includeInactive: true))
			{
				if (!nameTag.Local)
				{
					nameTags[nameTag.InSceneID] = nameTag;
					nameTag.ParentVessel = ship;
				}
			}
		}

		public static void FillRepairPoints(Ship ship, GameObject sceneRoot,
			Dictionary<int, VesselRepairPoint> repairPoints, List<VesselRepairPointDetails> repairPointsDetails)
		{
			foreach (VesselRepairPoint repairPoint in sceneRoot.GetComponentsInChildren<VesselRepairPoint>(includeInactive: true))
			{
				repairPoints[repairPoint.InSceneID] = repairPoint;
				repairPoint.ParentVessel = ship;
				VesselRepairPointDetails details = repairPointsDetails?.Find(m => m.InSceneID == repairPoint.InSceneID);
				if (details != null)
				{
					repairPoint.MaxHealth = details.MaxHealth;
					repairPoint.Health = details.Health;
					repairPoint.SecondaryDamageActive = details.SecondaryDamageActive;
				}
			}
		}

		public static void FillMiningPoints(Asteroid asteroid, GameObject sceneRoot,
			Dictionary<int, AsteroidMiningPoint> miningPoints, AsteroidMiningPointDetails[] miningPointsDetails)
		{
			foreach (AsteroidMiningPoint miningPoint in sceneRoot.GetComponentsInChildren<AsteroidMiningPoint>(includeInactive: true))
			{
				miningPoints[miningPoint.InSceneID] = miningPoint;
				miningPoint.ParentVessel = asteroid;
				AsteroidMiningPointDetails details = miningPointsDetails?.FirstOrDefault(m => m.InSceneID == miningPoint.InSceneID);
				if (details != null)
				{
					miningPoint.SetDetails(details);
				}
			}
		}

		public static void FillResourceContainers(GameObject sceneRoot,
			Dictionary<int, ResourceContainer> resourceContainers, List<ResourceContainerDetails> resourceContainersDetails)
		{
			foreach (ResourceContainer resourceContainer in sceneRoot.GetComponentsInChildren<ResourceContainer>())
			{
				resourceContainers[resourceContainer.InSceneID] = resourceContainer;
				ResourceContainerDetails details = resourceContainersDetails?.Find(m => m.InSceneID == resourceContainer.InSceneID);
				if (details != null)
				{
					resourceContainer.SetDetails(details);
				}
			}
		}

		public static void FillDoors(SpaceObjectVessel vessel, GameObject sceneRoot,
			Dictionary<int, SceneDoor> doors, List<DoorDetails> doorsDetails)
		{
			foreach (SceneDoor door in sceneRoot.GetComponentsInChildren<SceneDoor>())
			{
				doors[door.InSceneID] = door;
				door.ParentVessel = vessel;
				DoorDetails details = doorsDetails?.Find(m => m.InSceneID == door.InSceneID);
				if (details != null)
				{
					door.SetDoorDetails(details, isInstant: true);
				}
			}
		}

		public static void FillSceneTriggerExecutors(SpaceObjectVessel vessel, GameObject sceneRoot,
			Dictionary<int, SceneTriggerExecutor> sceneTriggerExecutors)
		{
			foreach (SceneTriggerExecutor executor in sceneRoot.GetComponentsInChildren<SceneTriggerExecutor>(includeInactive: true))
			{
				sceneTriggerExecutors[executor.InSceneID] = executor;
				executor.ParentVessel = vessel;
			}
		}

		public static void FillAttachPoints(SpaceObjectVessel vessel, GameObject sceneRoot,
			Dictionary<int, BaseSceneAttachPoint> attachPoints, List<AttachPointDetails> attachPointsDetails)
		{
			foreach (BaseSceneAttachPoint attachPoint in sceneRoot.GetComponentsInChildren<BaseSceneAttachPoint>())
			{
				attachPoints[attachPoint.InSceneID] = attachPoint;
				attachPoint.ParentVessel = vessel;
				if (attachPoint is SceneMachineryPartSlot machineryPartSlot)
				{
					AttachPointDetails details = attachPointsDetails?.Find(m => m.InSceneID == attachPoint.InSceneID);
					if (details?.AuxDetails != null)
					{
						machineryPartSlot.SetActive(((MachineryPartSlotAuxDetails)details.AuxDetails).IsActive, changeStats: false);
					}
				}
			}
		}

		public static void FillSceneDockingPorts(Ship ship, GameObject sceneRoot,
			Dictionary<int, SceneDockingPort> sceneDockingPorts)
		{
			foreach (SceneDockingPort dockingPort in sceneRoot.GetComponentsInChildren<SceneDockingPort>(includeInactive: true))
			{
				sceneDockingPorts[dockingPort.InSceneID] = dockingPort;
				dockingPort.ParentShip = ship;
			}
		}

		public static void FillSpawnWithChanceData(GameObject sceneRoot, List<SpawnObjectsWithChanceDetails> spawnChanceDetails)
		{
			foreach (SpawnObjectsWithChanceScene spawnWithChance in sceneRoot.GetComponentsInChildren<SpawnObjectsWithChanceScene>())
			{
				SpawnObjectsWithChanceDetails details = spawnChanceDetails.Find(m => m.InSceneID == spawnWithChance.InSceneID);
				if (details != null)
				{
					spawnWithChance.SetDetails(details);
				}
			}
		}

		public static void FillSpawnPoints(Ship ship, GameObject sceneRoot, Dictionary<int, SceneSpawnPoint> sceneSpawnPoints)
		{
			foreach (SceneSpawnPoint spawnPoint in sceneRoot.GetComponentsInChildren<SceneSpawnPoint>(includeInactive: true))
			{
				sceneSpawnPoints[spawnPoint.InSceneID] = spawnPoint;
				spawnPoint.ParentVessel = ship;
			}
		}

		public static void FillCubemapProbes(GameObject sceneRoot, World world)
		{
			foreach (CubemapProbe cubemapProbe in sceneRoot.GetComponentsInChildren<CubemapProbe>())
			{
				world.CubemapRenderer.AddReflectionProbe(cubemapProbe.GetComponent<ReflectionProbe>());
			}
		}

		public static void RemoveCubemapProbes(GameObject sceneRoot, World world)
		{
			foreach (CubemapProbe cubemapProbe in sceneRoot.GetComponentsInChildren<CubemapProbe>())
			{
				world.CubemapRenderer.RemoveReflectionProbe(cubemapProbe.GetComponent<ReflectionProbe>());
			}
		}

		public static bool CompareTags(string sceneTags, string objectTags)
		{
			return (sceneTags ?? string.Empty).Split(';').Intersect((objectTags ?? string.Empty).Split(';')).Any();
		}

		public static void FillEmblems(GameObject sceneRoot, SpaceObjectVessel vessel)
		{
			vessel.Emblems.AddRange(sceneRoot.GetComponentsInChildren<SceneVesselEmblem>(includeInactive: true));
		}

		public static void FillDamagePoints(GameObject sceneRoot, SpaceObjectVessel vessel)
		{
			vessel.DamagePoints = new List<DamagePointData>();
			foreach (SceneDamagePoint sceneDamagePoint in sceneRoot.GetComponentsInChildren<SceneDamagePoint>(includeInactive: true))
			{
				sceneDamagePoint.Effects = sceneDamagePoint.Effects.Where(effect => effect != null).ToList();
				if (sceneDamagePoint.Effects.Count > 0)
				{
					sceneDamagePoint.transform.parent.gameObject.Activate(value: true);
					vessel.DamagePoints.Add(new DamagePointData
					{
						VisibilityThreshold = sceneDamagePoint.VisibilityThreshold,
						UseOcclusion = sceneDamagePoint.UseOcclusion,
						ParentTransform = sceneDamagePoint.transform.parent,
						Position = sceneDamagePoint.transform.localPosition,
						Rotation = sceneDamagePoint.transform.localRotation,
						Scale = sceneDamagePoint.transform.localScale,
						Effects = sceneDamagePoint.Effects
					});
				}

				Object.Destroy(sceneDamagePoint.gameObject);
			}
		}

		public static void CheckTags(GameObject sceneRoot, string sceneTags)
		{
			foreach (SceneObjectTag sceneObjectTag in sceneRoot.GetComponentsInChildren<SceneObjectTag>(includeInactive: true))
			{
				if (sceneObjectTag.TagAction != TagAction.None)
				{
					sceneObjectTag.gameObject.SetActive(CompareTags(sceneTags, SceneTagObject.TagsToString(sceneObjectTag.Tags)) ==
					                                    (sceneObjectTag.TagAction == TagAction.EnableIfTagIs));
				}
			}

			SceneTrigger[] sceneTriggers = sceneRoot.GetComponentsInChildren<SceneTrigger>(includeInactive: true);
			foreach (SceneTriggerExecutor executor in sceneRoot.GetComponentsInChildren<SceneTriggerExecutor>(includeInactive: true))
			{
				if (executor.TagAction == TagAction.None)
				{
					continue;
				}

				executor.enabled = CompareTags(sceneTags, executor.Tags) == (executor.TagAction == TagAction.EnableIfTagIs);
				foreach (SceneTrigger sceneTrigger in sceneTriggers)
				{
					if (sceneTrigger.Executor == executor)
					{
						foreach (Collider collider in sceneTrigger.GetComponents<Collider>())
						{
							collider.enabled = executor.enabled;
						}

						sceneTrigger.enabled = executor.enabled;
					}
				}
			}

			foreach (SceneSpawnPoint sceneSpawnPoint in sceneRoot.GetComponentsInChildren<SceneSpawnPoint>(includeInactive: true))
			{
				if (sceneSpawnPoint.TagAction != TagAction.None)
				{
					sceneSpawnPoint.enabled = CompareTags(sceneTags, sceneSpawnPoint.Tags) ==
					                          (sceneSpawnPoint.TagAction == TagAction.EnableIfTagIs);
				}
			}
		}
	}
}
