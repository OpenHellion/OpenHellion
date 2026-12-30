// StartingSetupTests.cs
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


using OpenHellion.Data;
using OpenHellion.Data.Utility;
using OpenHellion.Network.Messages;
using ZeroGravity;
using ZeroGravity.Spawn;

namespace HellionServer.Tests;

public class StartingSetupTests
{
	private static readonly string DataDirectory = Path.Combine(AppContext.BaseDirectory, "Data");

	private static IEnumerable<SpawnSetupType> FreshStartSetups()
	{
		return Enum.GetValues<SpawnSetupType>().Where(setup => setup is not (SpawnSetupType.None or SpawnSetupType.Continue));
	}

	[TestCaseSource(nameof(FreshStartSetups))]
	public void FreshStartSetupHasASpawnableShip(SpawnSetupType setup)
	{
		SpawnSerialization.SpawnRuleData[] startingRules = JsonSerialiser.Load<List<SpawnSerialization.SpawnRuleData>>(Path.Combine(DataDirectory, "SpawnRules.json"))
			.Where(rule => rule.RuleName == setup.ToString() && rule.LocationType == nameof(SpawnRuleLocationType.StartingScene))
			.ToArray();
		Assert.That(startingRules, Has.Length.EqualTo(1), "Starting scene spawn rules");

		StationBlueprint[] blueprints = JsonSerialiser.Load<StationBlueprint[]>(Path.Combine(DataDirectory, "Stations", startingRules[0].StationBlueprint + ".json"));
		GameScenes.SceneId[] scenes = blueprints.SelectMany(blueprint => blueprint.Structures).Select(structure => structure.SceneID).ToArray();
		Assert.That(scenes, Has.None.EqualTo(GameScenes.SceneId.None), "Structure types without a scene");

		List<StructureSceneData> structures = JsonSerialiser.Load<List<StructureSceneData>>(Path.Combine(DataDirectory, "Structures.json"));
		Assert.That(structures.Where(structure => scenes.Contains((GameScenes.SceneId)structure.ItemID)).SelectMany(structure => structure.SpawnPoints ?? []), Is.Not.Empty, "Spawn points");
	}
}
