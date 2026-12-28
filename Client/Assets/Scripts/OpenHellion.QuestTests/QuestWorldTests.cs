// QuestWorldTests.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OpenHellion.Data;
using OpenHellion.Data.Utility;
using UnityEditor;
using UnityEngine;
using ZeroGravity.LevelDesign;
using ZeroGravity.ShipComponents;

namespace OpenHellion.Tests
{
	[TestFixture]
	public class QuestWorldTests
	{
		private static readonly string ServerDataDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Server/src/HellionServer/Data"));

		private static readonly uint[] QuestsMissingFromTheWorld = { 13, 14, 15, 16, 17, 19, 20, 21 };

		private QuestCollectionObject _questCollection;

		private Dictionary<string, GameObject> _vesselPrefabsBySceneName;

		private List<(string SceneName, string Tag, string StationName, CelestialBodyGUID CelestialBody)> _spawnedVessels;

		private static List<QuestData> LoadQuestsData()
		{
			return JsonSerialiser.Load<List<QuestData>>(Path.Combine(ServerDataDirectory, "Quests.json"));
		}

		private static IEnumerable<uint> QuestIds()
		{
			return LoadQuestsData().Select(quest => quest.ID);
		}

		[OneTimeSetUp]
		public void LoadWorld()
		{
			_questCollection = AssetDatabase.FindAssets("t:QuestCollectionObject")
				.Select(guid => AssetDatabase.LoadAssetAtPath<QuestCollectionObject>(AssetDatabase.GUIDToAssetPath(guid)))
				.Single();
			_vesselPrefabsBySceneName = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/ZeroGravity/ArtificialBodies" })
				.Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
				.ToDictionary(prefab => prefab.name);
			_spawnedVessels = new List<(string, string, string, CelestialBodyGUID)>();

			Dictionary<string, string> sceneNamesByShortName = Enum.GetValues(typeof(GameScenes.SceneId)).Cast<GameScenes.SceneId>()
				.Where(sceneId => GameScenes.GetShortVesselClassName(sceneId) != string.Empty)
				.ToDictionary(GameScenes.GetShortVesselClassName, sceneId => sceneId.ToString());

			foreach (JToken spawnRule in JArray.Parse(File.ReadAllText(Path.Combine(ServerDataDirectory, "SpawnRules.json"))))
			{
				CelestialBodyGUID celestialBody = (CelestialBodyGUID)Enum.Parse(typeof(CelestialBodyGUID), (string)spawnRule["Orbit"]["CelestialBody"]);
				string locationTag = (string)spawnRule["LocationTag"];
				if ((string)spawnRule["LocationType"] == "Random")
				{
					_spawnedVessels.AddRange(spawnRule["LocationScenes"].Select(scene => ((string)scene["Scene"], locationTag, string.Empty, celestialBody)));
					continue;
				}

				JArray stationBlueprints = JArray.Parse(File.ReadAllText(Path.Combine(ServerDataDirectory, "Stations", (string)spawnRule["StationBlueprint"] + ".json")));
				for (int blueprintIndex = 0; blueprintIndex < stationBlueprints.Count; blueprintIndex++)
				{
					string spawnRuleStationName = (string)spawnRule["StationName"];
					string stationName = blueprintIndex == 0 && !string.IsNullOrEmpty(spawnRuleStationName)
						? spawnRuleStationName
						: (string)stationBlueprints[blueprintIndex]["Name"];
					foreach (JToken structure in stationBlueprints[blueprintIndex]["Structures"])
					{
						string structureType = (string)structure["StructureType"];
						string structureTag = (string)structure["Tag"];
						_spawnedVessels.Add((
							sceneNamesByShortName.TryGetValue(structureType, out string sceneName) ? sceneName : structureType,
							locationTag != "" && structureTag != "" ? locationTag + ";" + structureTag : locationTag + structureTag,
							stationName,
							celestialBody));
					}
				}
			}

			_spawnedVessels.AddRange(_spawnedVessels
				.Where(vessel => _vesselPrefabsBySceneName.ContainsKey(vessel.SceneName))
				.SelectMany(vessel => _vesselPrefabsBySceneName[vessel.SceneName].GetComponentsInChildren<VesselRequestButton>(true)
					.Where(button => IsEnabledForVesselTag(button.transform, vessel.Tag))
					.Select(button => (button.RescueShipType.ToString(), SceneTagObject.TagsToString(button.RescueShipTags) + ";_RescueVessel", string.Empty, vessel.CelestialBody)))
				.Distinct()
				.ToList());
		}

		[OneTimeTearDown]
		public void UnloadWorld()
		{
			_questCollection = null;
			_vesselPrefabsBySceneName = null;
			EditorUtility.UnloadUnusedAssetsImmediate();
		}

		[TestCaseSource(nameof(QuestIds))]
		public void EveryTaskCanBeCompletedInTheWorld(uint questId)
		{
			List<QuestData> questsData = LoadQuestsData();
			QuestData quest = questsData.Single(data => data.ID == questId);
			List<string> problems = new List<string>();
			if (_questCollection.Quests.All(questObject => questObject.ID != questId))
			{
				problems.Add($"{_questCollection.name} has no quest {questId}");
			}

			foreach (QuestTriggerData trigger in quest.QuestTriggers)
			{
				QuestTaskObject task = _questCollection.Tasks.FirstOrDefault(taskObject => taskObject.QuestID == questId && taskObject.QuestTriggerID == trigger.ID);
				if (task == null)
				{
					problems.Add($"trigger {trigger.ID}: {_questCollection.name} has no task for it");
					continue;
				}

				string location = $"station '{trigger.Station}' tag '{trigger.Tag}' celestial body {trigger.Celestial} spawn rule '{trigger.SpawnRuleName}'";
				QuestTriggerData taskData = task.CreateQuestTriggerData();
				string taskLocation = $"station '{taskData.Station}' tag '{taskData.Tag}' celestial body {taskData.Celestial} spawn rule '{taskData.SpawnRuleName}'";
				if (location != taskLocation)
				{
					problems.Add($"trigger {trigger.ID}: Quests.json has {location}, but {task.name} has {taskLocation}");
				}

				bool isCompletedByAutoActivation = quest.AutoActivate && quest.DependencyQuests.Count > 0 && trigger.Type == QuestTriggerType.Activate;
				if (isCompletedByAutoActivation)
				{
					continue;
				}

				List<string> rejectedSceneTriggers = new List<string>();
				bool canBeCompleted = false;
				foreach ((string sceneName, GameObject prefab) in _vesselPrefabsBySceneName)
				{
					foreach (SceneQuestTrigger sceneTrigger in prefab.GetComponentsInChildren<SceneQuestTrigger>(true))
					{
						if (sceneTrigger.Task == null || !sceneTrigger.AdditionalTasksToComplete.Append(sceneTrigger.Task)
							    .Any(completedTask => completedTask.QuestID == questId && completedTask.QuestTriggerID == trigger.ID))
						{
							continue;
						}

						QuestTriggerData requiredLocation = questsData.Single(data => data.ID == sceneTrigger.Task.QuestID)
							.QuestTriggers.Single(data => data.ID == sceneTrigger.Task.QuestTriggerID);
						bool isInSpawnedVessel = _spawnedVessels.Any(vessel => vessel.SceneName == sceneName
							&& (string.IsNullOrEmpty(requiredLocation.Station) || vessel.StationName == requiredLocation.Station)
							&& (requiredLocation.Celestial == CelestialBodyGUID.None || vessel.CelestialBody == requiredLocation.Celestial)
							&& (string.IsNullOrEmpty(requiredLocation.Tag) || SceneHelper.CompareTags(vessel.Tag, requiredLocation.Tag))
							&& IsEnabledForVesselTag(sceneTrigger.transform, vessel.Tag));
						bool canFire = HasComponentFiringTriggerEvent(sceneTrigger);
						canBeCompleted |= isInSpawnedVessel && canFire;
						if (!isInSpawnedVessel)
						{
							rejectedSceneTriggers.Add($"{sceneName}/{sceneTrigger.name} never spawns at the required location");
						}

						if (!canFire)
						{
							rejectedSceneTriggers.Add($"{sceneName}/{sceneTrigger.name} has no component that fires {sceneTrigger.TriggerEvent}");
						}
					}
				}

				if (!canBeCompleted)
				{
					problems.Add($"trigger {trigger.ID} ({task.name}, {location}) can't be completed: "
						+ (rejectedSceneTriggers.Count > 0 ? string.Join(", ", rejectedSceneTriggers) : "no vessel prefab has a SceneQuestTrigger for it"));
				}
			}

			if (QuestsMissingFromTheWorld.Contains(questId))
			{
				Assert.IsNotEmpty(problems, $"Quest {questId} can be completed now, remove it from {nameof(QuestsMissingFromTheWorld)}");
				Assert.Ignore($"Quest {questId} is known to be missing from the world:\n" + string.Join("\n", problems));
			}

			Assert.IsEmpty(problems, string.Join("\n", problems));
		}

		private static bool IsEnabledForVesselTag(Transform transform, string vesselTag)
		{
			return transform.GetComponentsInParent<SceneObjectTag>(true).All(objectTag => objectTag.TagAction == TagAction.None
				|| SceneHelper.CompareTags(vesselTag, SceneTagObject.TagsToString(objectTag.Tags)) == (objectTag.TagAction == TagAction.EnableIfTagIs));
		}

		private static bool HasComponentFiringTriggerEvent(SceneQuestTrigger sceneTrigger)
		{
			switch (sceneTrigger.TriggerEvent)
			{
				case SceneQuestTriggerEvent.EnterTrigger:
				case SceneQuestTriggerEvent.ExitTrigger:
				case SceneQuestTriggerEvent.Interact:
					return sceneTrigger.TryGetComponent(out BaseSceneTrigger _);
				case SceneQuestTriggerEvent.EnterVessel:
				case SceneQuestTriggerEvent.ExitVessel:
				case SceneQuestTriggerEvent.EnterStation:
				case SceneQuestTriggerEvent.ExitStation:
					return true;
				case SceneQuestTriggerEvent.SystemSwitchOn:
				case SceneQuestTriggerEvent.SystemSwitchOff:
					return sceneTrigger.TryGetComponent(out VesselSystem _);
				case SceneQuestTriggerEvent.Claim:
				case SceneQuestTriggerEvent.Resign:
					return sceneTrigger.TryGetComponent(out SecuritySystem _);
				case SceneQuestTriggerEvent.AttachItem:
				case SceneQuestTriggerEvent.DetachItem:
					return sceneTrigger.TryGetComponent(out BaseSceneAttachPoint _);
				case SceneQuestTriggerEvent.IncreaseQuantity:
				case SceneQuestTriggerEvent.DecreaseQuantity:
					return sceneTrigger.TryGetComponent(out BaseSceneAttachPoint _) || sceneTrigger.TryGetComponent(out ResourceContainer _);
				case SceneQuestTriggerEvent.AssignOnCryoPod:
					return sceneTrigger.TryGetComponent(out SceneSpawnPoint _);
				case SceneQuestTriggerEvent.Pressurize:
				case SceneQuestTriggerEvent.Depressurize:
					return sceneTrigger.TryGetComponent(out SceneTriggerRoom _);
				case SceneQuestTriggerEvent.Dock:
				case SceneQuestTriggerEvent.Undock:
					return sceneTrigger.TryGetComponent(out SceneDockingPort _);
				default:
					throw new ArgumentOutOfRangeException(nameof(sceneTrigger), sceneTrigger.TriggerEvent, "Unknown quest trigger event");
			}
		}
	}
}
