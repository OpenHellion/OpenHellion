// QuestCompletionTests.cs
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
using OpenHellion.Math;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;
using ZeroGravity.Spawn;

namespace HellionServer.Tests;

public class QuestCompletionTests
{
	private static readonly string DataDirectory = Path.Combine(AppContext.BaseDirectory, "Data");

	private static List<QuestData> LoadQuestsData()
	{
		return JsonSerialiser.Load<List<QuestData>>(Path.Combine(DataDirectory, "Quests.json"));
	}

	private static IEnumerable<uint> QuestIds()
	{
		return LoadQuestsData().Select(quest => quest.ID);
	}

	[TestCaseSource(nameof(QuestIds))]
	public async Task QuestCompletesOnceEveryActiveTriggerIsCompleted(uint questId)
	{
		List<QuestData> questsDataWithoutSpawning = LoadQuestsData();
		foreach (QuestTriggerData trigger in questsDataWithoutSpawning.SelectMany(quest => quest.QuestTriggers))
		{
			trigger.SpawnRuleName = null;
		}
		List<Quest> playerQuests = await Quest.CreateQuestsAsync(questsDataWithoutSpawning, new Player(1, Vector3D.Zero, QuaternionD.Identity));

		bool anyTriggerCompleted;
		do
		{
			anyTriggerCompleted = false;
			foreach (Quest quest in playerQuests)
			{
				foreach (QuestTrigger trigger in quest.QuestTriggers)
				{
					anyTriggerCompleted |= (await quest.CompleteTriggerAsync(trigger.ID, playerQuests)).Count > 0;
				}
			}
		}
		while (anyTriggerCompleted);

		Quest testedQuest = playerQuests.Single(quest => quest.ID == questId);
		Assert.Multiple(() =>
		{
			Assert.That(testedQuest.Status, Is.EqualTo(QuestStatus.Completed));
			Assert.That(testedQuest.QuestTriggers.Where(trigger => trigger.Status != QuestStatus.Completed).Select(trigger => trigger.ID), Is.Empty, "Triggers that never completed");
		});
	}

	[Test]
	public void QuestSpawnRulesExist()
	{
		IEnumerable<string> questSpawnRuleNames = JsonSerialiser.Load<List<SpawnSerialization.SpawnRuleData>>(Path.Combine(DataDirectory, "SpawnRules.json"))
			.Where(rule => rule.LocationType == nameof(SpawnRuleLocationType.Quest))
			.Select(rule => rule.RuleName);
		IEnumerable<string> spawnRuleNamesUsedByQuests = LoadQuestsData()
			.SelectMany(quest => quest.QuestTriggers)
			.Select(trigger => trigger.SpawnRuleName)
			.Where(spawnRuleName => !string.IsNullOrEmpty(spawnRuleName));

		Assert.That(spawnRuleNamesUsedByQuests, Is.SubsetOf(questSpawnRuleNames));
	}
}
