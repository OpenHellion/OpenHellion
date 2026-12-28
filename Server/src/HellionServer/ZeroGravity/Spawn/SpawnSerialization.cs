using System;
using System.Collections.Generic;
using System.IO;
using OpenHellion.Data.Utility;
using OpenHellion.Data;
using OpenHellion.Math;
using ZeroGravity.Objects;

namespace ZeroGravity.Spawn;

public static class SpawnSerialization
{
	public enum AttachPointPriority
	{
		Default,
		Simple,
		Active,
		MachineryPartSlot,
		Scrap,
		Item,
		TransportBox
	}

	public class LootItemSerData
	{
		public class CargoResourceData
		{
			public List<string> Resources;

			public SpawnRange<float> Quantity;
		}

		public string ItemType;

		public string GenericItemSubType;

		public string MachineryPartType;

		public SpawnRange<float>? Health;

		public float? Armor;

		public SpawnRange<float>? Power;

		public SpawnRange<int>? Count;

		public bool? IsActive;

		public List<CargoResourceData> Cargo;

		public string AttachPointPriority;
	}

	public class LootTierData
	{
		public string TierName;

		public List<LootItemSerData> Items;
	}

	public class LootCategoryData
	{
		public string CategoryName;

		public List<LootTierData> Tiers;
	}

	public class SpawnRuleOrbitData
	{
		public string CelestialBody;

		public SpawnRange<double> PeriapsisDistance_Km;

		public SpawnRange<double> ApoapsisDistance_Km;

		public SpawnRange<float> Inclination_Deg;

		public SpawnRange<float> ArgumentOfPeriapsis_Deg;

		public SpawnRange<float> LongitudeOfAscendingNode_Deg;

		public SpawnRange<float> TrueAnomaly_Deg;

		public bool UseCurrentSolarSystemTime;
	}

	public class SpawnRuleSceneData
	{
		public string Scene;

		public SpawnRange<int> SceneCount;

		public SpawnRange<float> Health;
	}

	public class SpawnRuleLootData
	{
		public string CategoryName;

		public string Tier;

		public SpawnRange<int> LootCount;
	}

	public class SpawnRuleData
	{
		public string RuleName;

		public string StationName;

		public string StationBlueprint;

		public SpawnRuleOrbitData Orbit;

		public string LocationType;

		public string LocationTag;

		public double RespawnTimer_Minutes;

		public bool ForceRespawn;

		public double CheckPlayers_Km;

		public float? AsteroidResourcesMultiplier;

		public SpawnRange<float>[] AngularVelocity;

		public SpawnRange<int> NumberOfClusters;

		public List<SpawnRuleSceneData> LocationScenes;

		public List<SpawnRuleLootData> Loot;

		public bool DoNotRemoveVesselsFromSpawnSystem;

		public bool IsVisibleOnRadar;
	}

	private static string GetDirectory()
	{
		if (Server.ConfigDir.IsNullOrEmpty() || !Directory.Exists(Server.ConfigDir + "Data"))
		{
			return AppContext.BaseDirectory;
		}
		return Server.ConfigDir;
	}

	public static Dictionary<string, Dictionary<LootTier, List<LootItemData>>> LoadLootData()
	{
		string dir = GetDirectory();
		List<LootCategoryData> data = JsonSerialiser.Load<List<LootCategoryData>>(dir + "Data/LootCategories.json");
		if (data is { Count: > 0 })
		{
			Dictionary<string, Dictionary<LootTier, List<LootItemData>>> categories = new Dictionary<string, Dictionary<LootTier, List<LootItemData>>>();
			foreach (LootCategoryData ser_cat in data)
			{
				if (ser_cat.CategoryName.IsNullOrEmpty())
				{
					Debug.LogError("SPAWN MANAGER - Loot category cannot be empty");
					continue;
				}
				if (categories.ContainsKey(ser_cat.CategoryName))
				{
					Debug.LogError($"SPAWN MANAGER - Loot category \"{ser_cat.CategoryName}\" already exists");
					continue;
				}
				Dictionary<LootTier, List<LootItemData>> dict = new Dictionary<LootTier, List<LootItemData>>();
				LootTier tmpLootTier = LootTier.T1;
				foreach (LootTierData ser_tier in ser_cat.Tiers)
				{
					if (ser_tier.TierName.IsNullOrEmpty() || !Enum.TryParse<LootTier>(ser_tier.TierName, out tmpLootTier))
					{
						Debug.LogError($"SPAWN MANAGER - Loot category \"{ser_cat.CategoryName}\" tier \"{ser_tier.TierName}\" is not valid");
						continue;
					}
					if (dict.ContainsKey(tmpLootTier))
					{
						Debug.LogError($"SPAWN MANAGER - Loot category \"{ser_cat.CategoryName}\" tier \"{ser_tier.TierName}\" already exists");
						continue;
					}
					List<LootItemData> lootItems = new List<LootItemData>();
					foreach (LootItemSerData aux_data in ser_tier.Items)
					{
						LootItemData lootIData = CreateLootItemFromSerializationData(ser_cat.CategoryName, tmpLootTier, aux_data);
						if (lootIData != null)
						{
							lootItems.Add(lootIData);
						}
					}
					dict.Add(tmpLootTier, lootItems);
				}
				categories.Add(ser_cat.CategoryName, dict);
			}
			return categories;
		}
		return null;
	}

	private static LootItemData CreateLootItemFromSerializationData(string categoryName, LootTier tier, LootItemSerData data)
	{
		ItemType tmpItemType = ItemType.None;
		GenericItemSubType tmpGenericSubType = GenericItemSubType.None;
		MachineryPartType tmpMachPartType = MachineryPartType.None;
		AttachPointPriority attachPointPriority = AttachPointPriority.Default;
		if (!data.AttachPointPriority.IsNullOrEmpty() && !Enum.TryParse<AttachPointPriority>(data.AttachPointPriority, out attachPointPriority))
		{
			Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier.ToString()}\" has unknown AttachPointPriority \"{data.ItemType}\"");
			return null;
		}
		if (!Enum.TryParse<ItemType>(data.ItemType, out tmpItemType))
		{
			Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier.ToString()}\" has unknown item type \"{data.ItemType}\"");
			return null;
		}
		if (data.Health.HasValue && (data.Health.Value.Min < 0f || data.Health.Value.Max <= 0f || data.Health.Value.Min > data.Health.Value.Max))
		{
			Debug.LogError($"SPAWN MANAGER - Loot category \"{categoryName}\" tier \"{tier.ToString()}\" health is not valid (min: {data.Health.Value.Min}, max: {data.Health.Value.Max})");
			return null;
		}
		if (tmpItemType == ItemType.GenericItem && (data.GenericItemSubType.IsNullOrEmpty() || !Enum.TryParse<GenericItemSubType>(data.GenericItemSubType, out tmpGenericSubType)))
		{
			Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier.ToString()}\" item \"{data.ItemType}\" has unknown sub type \"{data.GenericItemSubType}\"");
			return null;
		}
		if (tmpItemType == ItemType.MachineryPart && (data.MachineryPartType.IsNullOrEmpty() || !Enum.TryParse<MachineryPartType>(data.MachineryPartType, out tmpMachPartType)))
		{
			Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier.ToString()}\" item \"{data.ItemType}\" has unknown sub type \"{data.MachineryPartType}\"");
			return null;
		}
		return new LootItemData
		{
			Type = tmpItemType,
			GenericSubType = tmpGenericSubType,
			PartType = tmpMachPartType,
			Health = data.Health,
			Armor = data.Armor,
			Power = data.Power,
			Count = data.Count,
			IsActive = data.IsActive,
			Cargo = GenerateCargoData(categoryName, tier, data),
			Tier = (int)tier,
			AttachPointPriority = attachPointPriority
		};
	}

	private static List<LootItemData.CargoResourceData> GenerateCargoData(string categoryName, LootTier tier, LootItemSerData data)
	{
		if (data.Cargo == null)
		{
			return null;
		}
		ResourceType tmpResType = ResourceType.None;
		List<LootItemData.CargoResourceData> retVal = new List<LootItemData.CargoResourceData>();
		foreach (LootItemSerData.CargoResourceData item in data.Cargo)
		{
			if (item.Resources == null || item.Resources.Count == 0)
			{
				Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier}\", cargo has no resource set");
				continue;
			}
			if (item.Quantity.Max < 0f || item.Quantity.Min > item.Quantity.Max)
			{
				Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier}\", cargo quantity is not valid (min: {item.Quantity.Min}, max: {item.Quantity.Max})");
				continue;
			}
			LootItemData.CargoResourceData tmpData = new LootItemData.CargoResourceData
			{
				Quantity = item.Quantity,
				Resources = new List<ResourceType>()
			};
			foreach (string res in item.Resources)
			{
				if (!Enum.TryParse<ResourceType>(res, out tmpResType))
				{
					Debug.LogError($"SPAWN MANAGER - Loot cateory \"{categoryName}\" tier \"{tier}\", cargo resource type \"{res}\" does not exit");
				}
				else
				{
					tmpData.Resources.Add(tmpResType);
				}
			}
			if (tmpData.Resources.Count > 0)
			{
				retVal.Add(tmpData);
			}
		}
		if (retVal.Count > 0)
		{
			return retVal;
		}
		return null;
	}

	public static List<SpawnRule> LoadSpawnRuleData()
	{
		string dir = GetDirectory();
		List<SpawnRuleData> data = new List<SpawnRuleData>();
		try
		{
			data = JsonSerialiser.Load<List<SpawnRuleData>>(dir + "Data/SpawnRules.json");
		}
		catch (Exception)
		{
			return new List<SpawnRule>();
		}
		if (data is { Count: > 0 })
		{
			List<SpawnRule> spawnRules = new List<SpawnRule>();
			CelestialBodyGUID tmpCelBody = CelestialBodyGUID.Bethyr;
			SpawnRuleLocationType tmpLocType = SpawnRuleLocationType.Random;
			List<SpawnRuleScene> tmpScenePool = null;
			List<SpawnRuleLoot> tmpLootPool = null;
			foreach (SpawnRuleData srd in data)
			{
				if (srd.RuleName.IsNullOrEmpty())
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule name is not set");
					continue;
				}
				foreach (SpawnRule ex2 in spawnRules)
				{
					if (ex2.Name == srd.RuleName)
					{
						Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" already exists");
					}
				}
				if (srd.Orbit == null)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit is not set");
					continue;
				}
				if (srd.Orbit.CelestialBody.IsNullOrEmpty() || !Enum.TryParse<CelestialBodyGUID>(srd.Orbit.CelestialBody, out tmpCelBody))
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit celestial body \"{srd.Orbit.CelestialBody}\" does not exist");
					continue;
				}
				if (srd.Orbit.PeriapsisDistance_Km.Min < 0.0 || srd.Orbit.PeriapsisDistance_Km.Max <= 0.0 || srd.Orbit.PeriapsisDistance_Km.Min > srd.Orbit.PeriapsisDistance_Km.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit periapsis distance is not valid (min: {srd.Orbit.PeriapsisDistance_Km.Min}, max: {srd.Orbit.PeriapsisDistance_Km.Max})");
					continue;
				}
				if (srd.Orbit.ApoapsisDistance_Km.Min < 0.0 || srd.Orbit.ApoapsisDistance_Km.Max <= 0.0 || srd.Orbit.ApoapsisDistance_Km.Min > srd.Orbit.ApoapsisDistance_Km.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit apoapsis distance is not valid (min: {srd.Orbit.ApoapsisDistance_Km.Min}, max: {srd.Orbit.ApoapsisDistance_Km.Max})");
					continue;
				}
				if (srd.LocationType.IsNullOrEmpty() || !Enum.TryParse<SpawnRuleLocationType>(srd.LocationType, out tmpLocType))
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" location type \"{srd.LocationType}\" is not valid");
					continue;
				}
				if (srd.Orbit.Inclination_Deg.Min > srd.Orbit.Inclination_Deg.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit inclination is not valid (min: {srd.Orbit.Inclination_Deg.Min}, max: {srd.Orbit.Inclination_Deg.Max})");
					continue;
				}
				if (srd.Orbit.ArgumentOfPeriapsis_Deg.Min > srd.Orbit.ArgumentOfPeriapsis_Deg.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit argument of periapsis is not valid (min: {srd.Orbit.ArgumentOfPeriapsis_Deg.Min}, max: {srd.Orbit.ArgumentOfPeriapsis_Deg.Max})");
					continue;
				}
				if (srd.Orbit.LongitudeOfAscendingNode_Deg.Min > srd.Orbit.LongitudeOfAscendingNode_Deg.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit longitude of ascending node is not valid (min: {srd.Orbit.LongitudeOfAscendingNode_Deg.Min}, max: {srd.Orbit.LongitudeOfAscendingNode_Deg.Max})");
					continue;
				}
				if (srd.Orbit.TrueAnomaly_Deg.Min < 0f || srd.Orbit.TrueAnomaly_Deg.Max < 0f || srd.Orbit.TrueAnomaly_Deg.Min > srd.Orbit.TrueAnomaly_Deg.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" orbit true anomaly is not valid (min: {srd.Orbit.TrueAnomaly_Deg.Min}, max: {srd.Orbit.TrueAnomaly_Deg.Max})");
					continue;
				}
				if (tmpLocType == SpawnRuleLocationType.Random && (srd.NumberOfClusters.Min < 0 || srd.NumberOfClusters.Max <= 0 || srd.NumberOfClusters.Min > srd.NumberOfClusters.Max))
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" number of clusters are not valid (min: {srd.NumberOfClusters.Min}, max: {srd.NumberOfClusters.Max})");
					continue;
				}
				tmpScenePool = null;
				if (tmpLocType == SpawnRuleLocationType.Random && !GenerateScenePoolData(srd, out tmpScenePool))
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" scenes are not valid");
					continue;
				}
				tmpLootPool = null;
				if (!GenerateLootPoolData(srd, tmpLocType, out tmpLootPool))
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{srd.RuleName}\" loot is not valid");
					continue;
				}
				CelestialBody cb = Server.Instance.SolarSystem.GetCelestialBody((long)tmpCelBody);
				if (srd.Orbit.PeriapsisDistance_Km.Min > cb.Orbit.GravityInfluenceRadius / 1000.0 || srd.Orbit.PeriapsisDistance_Km.Max > cb.Orbit.GravityInfluenceRadius / 1000.0)
				{
					Debug.LogError(string.Format("SPAWN MANAGER - Spawn rule \"{0}\" orbit periapsis distance is larger than gravity influence radius \"{3}\" (min: {1}, max: {2})", srd.RuleName, srd.Orbit.PeriapsisDistance_Km.Min, srd.Orbit.PeriapsisDistance_Km.Max, cb.Orbit.GravityInfluenceRadius / 1000.0));
					continue;
				}
				if (srd.Orbit.ApoapsisDistance_Km.Min > cb.Orbit.GravityInfluenceRadius / 1000.0 || srd.Orbit.ApoapsisDistance_Km.Max > cb.Orbit.GravityInfluenceRadius / 1000.0)
				{
					Debug.LogError(string.Format("SPAWN MANAGER - Spawn rule \"{0}\" orbit periapsis distance is larger than gravity influence radius \"{3}\" (min: {1}, max: {2})", srd.RuleName, srd.Orbit.ApoapsisDistance_Km.Min, srd.Orbit.ApoapsisDistance_Km.Max, cb.Orbit.GravityInfluenceRadius / 1000.0));
					continue;
				}
				SpawnRule rule = new SpawnRule
				{
					Name = srd.RuleName,
					StationName = srd.StationName,
					StationBlueprint = srd.StationBlueprint,
					Orbit = new SpawnRuleOrbit
					{
						CelestialBody = tmpCelBody,
						PeriapsisDistance = new SpawnRange<double>(srd.Orbit.PeriapsisDistance_Km.Min * 1000.0, srd.Orbit.PeriapsisDistance_Km.Max * 1000.0),
						ApoapsisDistance = new SpawnRange<double>(srd.Orbit.ApoapsisDistance_Km.Min * 1000.0, srd.Orbit.ApoapsisDistance_Km.Max * 1000.0),
						Inclination = new SpawnRange<double>(srd.Orbit.Inclination_Deg.Min % 360.0, srd.Orbit.Inclination_Deg.Max % 360.0),
						ArgumentOfPeriapsis = new SpawnRange<double>(srd.Orbit.ArgumentOfPeriapsis_Deg.Min % 360.0, srd.Orbit.ArgumentOfPeriapsis_Deg.Max % 360.0),
						LongitudeOfAscendingNode = new SpawnRange<double>(srd.Orbit.LongitudeOfAscendingNode_Deg.Min % 360.0, srd.Orbit.LongitudeOfAscendingNode_Deg.Max % 360.0),
						TrueAnomaly = new SpawnRange<double>(srd.Orbit.TrueAnomaly_Deg.Min % 360.0, srd.Orbit.TrueAnomaly_Deg.Max % 360.0),
						UseCurrentSolarSystemTime = srd.Orbit.UseCurrentSolarSystemTime
					},
					LocationType = tmpLocType,
					LocationTag = srd.LocationTag,
					RespawnTimerSec = System.Math.Max(-1.0, srd.RespawnTimer_Minutes * 60.0),
					ForceRespawn = srd.ForceRespawn,
					CheckPlayersDistance = srd.CheckPlayers_Km * 1000.0,
					AsteroidResourcesMultiplier = srd.AsteroidResourcesMultiplier,
					AngularVelocity = srd.AngularVelocity,
					DoNotRemoveVesselsFromSpawnSystem = srd.DoNotRemoveVesselsFromSpawnSystem,
					NumberOfClusters = tmpLocType != SpawnRuleLocationType.Random ? new SpawnRange<int>(1, 1) : srd.NumberOfClusters,
					ScenePool = tmpScenePool,
					LootPool = tmpLootPool,
					IsVisibleOnRadar = srd.IsVisibleOnRadar
				};
				if (rule.RespawnTimerSec > 0.0)
				{
					rule.RespawnTimerSec += MathHelper.RandomRange((0.0 - rule.RespawnTimerSec) / 10.0, rule.RespawnTimerSec / 10.0);
				}
				spawnRules.Add(rule);
			}
			return spawnRules;
		}
		return null;
	}

	private static bool GenerateScenePoolData(SpawnRuleData data, out List<SpawnRuleScene> retVal)
	{
		retVal = new List<SpawnRuleScene>();
		GameScenes.SceneId tmpSceneID = GameScenes.SceneId.None;
		if (data.LocationScenes != null)
		{
			foreach (SpawnRuleSceneData sc in data.LocationScenes)
			{
				if (sc.Scene.IsNullOrEmpty() || !Enum.TryParse<GameScenes.SceneId>(sc.Scene, out tmpSceneID))
				{
					Debug.LogWarning($"SPAWN MANAGER - Spawn rule \"{data.RuleName}\" scene \"{sc.Scene}\" is not valid");
				}
				else if (sc.SceneCount.Min < 0 || sc.SceneCount.Max <= 0 || sc.SceneCount.Min > sc.SceneCount.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{data.RuleName}\" scene \"{sc.Scene}\" count is not valid (min: {sc.SceneCount.Min}, max: {sc.SceneCount.Max})");
				}
				else
				{
					int scenesInPool = MathHelper.RandomRange(sc.SceneCount.Min, sc.SceneCount.Max + 1);
					retVal.Add(new SpawnRuleScene
					{
						SceneID = tmpSceneID,
						Count = scenesInPool,
						CountMax = scenesInPool,
						HealthMin = sc.Health.Min,
						HealthMax = sc.Health.Max
					});
				}
			}
		}
		return retVal.Count > 0;
	}

	private static bool GenerateLootPoolData(SpawnRuleData data, SpawnRuleLocationType locType, out List<SpawnRuleLoot> retVal)
	{
		retVal = new List<SpawnRuleLoot>();
		if (data.Loot != null)
		{
			LootTier tmpTier = LootTier.T1;
			foreach (SpawnRuleLootData lc in data.Loot)
			{
				if (lc.Tier.IsNullOrEmpty() || !Enum.TryParse<LootTier>(lc.Tier, out tmpTier))
				{
					Debug.LogWarning($"SPAWN MANAGER - Spawn rule \"{data.RuleName}\" tier \"{lc.Tier}\" is not valid");
					continue;
				}
				if (lc.LootCount.Max <= 0 || lc.LootCount.Min > lc.LootCount.Max)
				{
					Debug.LogError($"SPAWN MANAGER - Spawn rule \"{data.RuleName}\" tier \"{lc.Tier}\" loot count is not valid (min: {lc.LootCount.Min}, max: {lc.LootCount.Max})");
					continue;
				}
				int poolSize = MathHelper.RandomRange(lc.LootCount.Min, lc.LootCount.Max + 1);
				if (poolSize <= 0)
				{
					continue;
				}
				List<LootItemData> lootItems = SpawnManager.GetLootItemDataFromCategory(data.RuleName, lc.CategoryName, tmpTier);
				if (lootItems.Count == 0)
				{
					continue;
				}
				if (lootItems.Count == 1)
				{
					retVal.Add(new SpawnRuleLoot
					{
						Count = poolSize,
						CountMax = poolSize,
						Data = lootItems[0]
					});
					continue;
				}
				int[] lootItemsCount = new int[lootItems.Count];
				for (int j = 0; j < poolSize; j++)
				{
					lootItemsCount[MathHelper.RandomRange(0, lootItemsCount.Length)]++;
				}
				for (int i = 0; i < lootItemsCount.Length; i++)
				{
					if (lootItemsCount[i] != 0)
					{
						retVal.Add(new SpawnRuleLoot
						{
							Count = lootItemsCount[i],
							CountMax = lootItemsCount[i],
							Data = lootItems[i]
						});
					}
				}
			}
		}
		return true;
	}
}
