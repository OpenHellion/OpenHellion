using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects;

public class Quest
{
	public uint ID;

	public List<QuestTrigger> QuestTriggers = [];

	public QuestTriggerDependencyTpe ActivationDependencyTpe;

	public QuestTriggerDependencyTpe CompletionDependencyTpe;

	public QuestStatus Status;

	public List<uint> DependencyQuests;

	public bool AutoActivate;

	public Player Player;

	public bool IsFineshed => Status is QuestStatus.Completed or QuestStatus.Failed;

	private Quest()
	{
	}

	public static async Task<Quest> CreateQuestAsync(QuestData data, Player player)
	{
		var quest = new Quest
		{
			ID = data.ID,
			ActivationDependencyTpe = data.ActivationDependencyTpe,
			CompletionDependencyTpe = data.CompletionDependencyTpe,
			DependencyQuests = data.DependencyQuests,
			AutoActivate = data.AutoActivate,
			Player = player
		};
		foreach (var trigger in data.QuestTriggers)
		{
			quest.QuestTriggers.Add(await QuestTrigger.CreateQuestTriggerAsync(quest, trigger));
		}
		return quest;
	}

	public static async Task<List<Quest>> CreateQuestsAsync(List<QuestData> data, Player player)
	{
		List<Quest> quests = [];
		foreach (QuestData element in data)
		{
			Quest quest = new()
			{
				ID = element.ID,
				ActivationDependencyTpe = element.ActivationDependencyTpe,
				CompletionDependencyTpe = element.CompletionDependencyTpe,
				DependencyQuests = element.DependencyQuests,
				AutoActivate = element.AutoActivate,
				Player = player
			};

			if (element.QuestTriggers?.Count > 0)
			{
				quest.QuestTriggers = await QuestTrigger.CreateQuestTriggersAsync(quest, element.QuestTriggers);
			}

			quests.Add(quest);
		}

		return quests;
	}

	public QuestDetails GetDetails()
	{
		return new QuestDetails
		{
			ID = ID,
			QuestTriggers = QuestTriggers != null ? QuestTriggers.Select((QuestTrigger m) => m.GetDetails()).ToList() : null,
			Status = Status
		};
	}

	public async Task<List<Quest>> CompleteTriggerAsync(uint triggerId, List<Quest> playerQuests)
	{
		if (DependencyQuests != null && playerQuests.Any((Quest m) => DependencyQuests.Contains(m.ID) && m.Status != QuestStatus.Completed))
		{
			Debug.State($"player {Player.Guid} quest {ID} trigger {triggerId} rejected: dependency quests unfinished");
			return [];
		}
		QuestTrigger trigger = QuestTriggers.FirstOrDefault((QuestTrigger m) => m.ID == triggerId);
		if (trigger is not { Status: QuestStatus.Active })
		{
			Debug.State($"player {Player.Guid} quest {ID} trigger {triggerId} rejected: trigger status {trigger?.Status.ToString() ?? "missing"}");
			return [];
		}
		await trigger.SetQuestStatusAsync(QuestStatus.Completed);
		await trigger.UpdateDependentTriggers(this);
		if (trigger.Type == QuestTriggerType.Activate && Status == QuestStatus.Inactive)
		{
			UpdateActivation();
			if (ActivationDependencyTpe == QuestTriggerDependencyTpe.Any)
			{
				foreach (QuestTrigger activationTrigger in QuestTriggers.Where((QuestTrigger m) => m.Type == QuestTriggerType.Activate))
				{
					await activationTrigger.SetQuestStatusAsync(QuestStatus.Completed);
				}
			}
		}
		else if (trigger.Type == QuestTriggerType.Complete && !IsFineshed)
		{
			UpdateCompletion();
			if (Status == QuestStatus.Completed)
			{
				return [.. await AutoActivateDependentQuestsAsync(playerQuests), this];
			}
		}
		return [this];
	}

	public async Task<List<Quest>> SkipAsync(List<Quest> playerQuests)
	{
		Status = QuestStatus.Completed;
		foreach (QuestTrigger trigger in QuestTriggers)
		{
			await trigger.SetQuestStatusAsync(QuestStatus.Completed);
		}
		return [.. await AutoActivateDependentQuestsAsync(playerQuests), this];
	}

	private async Task<List<Quest>> AutoActivateDependentQuestsAsync(List<Quest> playerQuests)
	{
		List<Quest> dependentQuests = playerQuests.Where((Quest m) => m.AutoActivate && m.DependencyQuests.Contains(ID) && m.Status == QuestStatus.Inactive).ToList();
		foreach (Quest dependentQuest in dependentQuests)
		{
			if (dependentQuest.DependencyQuests.All((uint dependencyId) => playerQuests.First((Quest m) => m.ID == dependencyId).Status == QuestStatus.Completed))
			{
				dependentQuest.Status = QuestStatus.Active;
				foreach (QuestTrigger activationTrigger in dependentQuest.QuestTriggers.Where((QuestTrigger m) => m.Type == QuestTriggerType.Activate && m.Status != QuestStatus.Completed))
				{
					await activationTrigger.SetQuestStatusAsync(QuestStatus.Completed);
					await activationTrigger.UpdateDependentTriggers(dependentQuest);
				}
			}
		}
		return dependentQuests;
	}

	public void UpdateActivation()
	{
		if (Status == QuestStatus.Inactive)
		{
			List<QuestTrigger> batch = QuestTriggers.Where((QuestTrigger m) => m.Type == QuestTriggerType.Activate).ToList();
			int completedCount = batch.Count((QuestTrigger m) => m.Status == QuestStatus.Completed);
			if ((ActivationDependencyTpe == QuestTriggerDependencyTpe.Any && completedCount > 0) || (ActivationDependencyTpe == QuestTriggerDependencyTpe.All && completedCount == batch.Count))
			{
				Status = QuestStatus.Active;
			}
		}
	}

	public void UpdateCompletion()
	{
		if (!IsFineshed)
		{
			List<QuestTrigger> batch = QuestTriggers.Where((QuestTrigger m) => m.Type == QuestTriggerType.Complete).ToList();
			int completedCount = batch.Count((QuestTrigger m) => m.Status == QuestStatus.Completed);
			if ((CompletionDependencyTpe == QuestTriggerDependencyTpe.Any && completedCount > 0) || (CompletionDependencyTpe == QuestTriggerDependencyTpe.All && completedCount == batch.Count))
			{
				Status = QuestStatus.Completed;
			}
		}
	}
}
