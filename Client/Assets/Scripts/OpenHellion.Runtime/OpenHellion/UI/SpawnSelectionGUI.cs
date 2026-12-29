// SpawnSelectionGUI.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// SPDX-License-Identifier: GPL-3.0-or-later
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
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenHellion.Network.Messages;
using OpenHellion.Social.RichPresence;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZeroGravity;
using ZeroGravity.UI;

namespace OpenHellion.UI
{
	/// <summary>
	/// 	The screen where the player chooses where to spawn, both when joining a server and after dying.
	/// </summary>
	public class SpawnSelectionGUI : MonoBehaviour
	{
		public enum StartingPointOption
		{
			NewGame = 2,
			FreshStart = 3,
			Continue = 4,
			Invite = 5,
			Eva = 7,
			StrandedMiner = 8,
			Soe = 9
		}

		public List<StartingPointOptionData> StartingPointData = new List<StartingPointOptionData>();

		public Transform SpawnOptions;

		public Transform FreshStartSpawnOptions;

		public StartingPointOptionUI StartingPointUI;

		public GameObject SpawnPointScreen;

		public Transform SpawnPointsHolder;

		public SpawnPointOptionUI SpawnPointOptionPrefab;

		private const int InvitePollIntervalMs = 5000;

		private Action<SpawnPointDetails> _onSpawnChosen;

		private Action _onExit;

		private void Awake()
		{
			StartingPointData = Resources.LoadAll<StartingPointOptionData>("StartingPoints").ToList();

			if (Localization.MainMenuLocalisation?.Count > 0)
			{
				foreach (Text text in GetComponentsInChildren<Text>(true))
				{
					if (Localization.MainMenuLocalisation.TryGetValue(text.name, out string value))
					{
						text.text = value;
					}
				}
			}
		}

		private void Update()
		{
			if (Keyboard.current.escapeKey.wasPressedThisFrame)
			{
				ExitStartingPointScreen();
			}
		}

		/// <param name="pollInvitesCallback">Polled while the screen is open.</param>
		/// <param name="onExit">Called when the player backs out without choosing.</param>
		public void Show(List<SpawnPointDetails> spawnPoints, bool canContinue,
			Func<UniTask<List<SpawnPointDetails>>> pollInvitesCallback, Action<SpawnPointDetails> onChosen, Action onExit)
		{
			_onSpawnChosen = onChosen;
			_onExit = onExit;
			gameObject.SetActive(true);
			Button inviteOptionButton = ShowStartingPoints(canContinue);
			ShowInvitedSpawnPoints(spawnPoints ?? new List<SpawnPointDetails>(), inviteOptionButton);
			PollInvitedSpawnPoints(pollInvitesCallback, onChosen, inviteOptionButton).Forget();
		}

		public void ShowFreshStartOptions()
		{
			SpawnOptions.gameObject.Activate(value: false);
			FreshStartSpawnOptions.gameObject.Activate(value: true);
		}

		/// <summary>
		/// 	Handle exiting the starting point screen, the menu where you select if you want to continue or start a new game, as well as what type of new game.
		/// </summary>
		public void ExitStartingPointScreen()
		{
			// Go back to general spawn options (new game, continue, invite).
			if (FreshStartSpawnOptions.gameObject.activeSelf)
			{
				SpawnOptions.gameObject.SetActive(true);
				FreshStartSpawnOptions.gameObject.SetActive(false);
			}
			else
			{
				// Backing out abandons the spawn, so drop the pending choice with it.
				_onSpawnChosen = null;
				gameObject.SetActive(false);
				_onExit();
			}
		}

		private void InstantiateFreshStartOptions()
		{
			FreshStartSpawnOptions.DestroyAll<StartingPointOptionUI>();
			StartingPointOptionUI freshStartUI = Instantiate(StartingPointUI, FreshStartSpawnOptions);
			freshStartUI.Type = StartingPointOption.FreshStart;
			freshStartUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.FreshStart);
			freshStartUI.GetComponent<Button>().onClick.AddListener(delegate
			{
				ChooseFreshStart(SpawnSetupType.Start1);
			});

			bool achieved = RichPresenceManager.GetAchievement(AchievementID.quest_sound_of_silence);
			StartingPointOptionUI strandedMinerUI = Instantiate(StartingPointUI, FreshStartSpawnOptions);
			strandedMinerUI.Type = StartingPointOption.StrandedMiner;
			strandedMinerUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.StrandedMiner);
			strandedMinerUI.GetComponent<Button>().interactable = achieved;
			strandedMinerUI.GetComponent<Button>().onClick.AddListener(delegate
			{
				ChooseFreshStart(SpawnSetupType.Start2);
			});

			achieved = RichPresenceManager.GetAchievement(AchievementID.quest_shattered_dreams);
			StartingPointOptionUI evaUI = Instantiate(StartingPointUI, FreshStartSpawnOptions);
			evaUI.Type = StartingPointOption.Eva;
			evaUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.Eva);
			evaUI.GetComponent<Button>().interactable = achieved;
			evaUI.GetComponent<Button>().onClick.AddListener(delegate
			{
				ChooseFreshStart(SpawnSetupType.Start3);
			});

			achieved = RichPresenceManager.GetAchievement(AchievementID.quest_heart_of_stone);
			StartingPointOptionUI soeUI = Instantiate(StartingPointUI, FreshStartSpawnOptions);
			soeUI.Type = StartingPointOption.Soe;
			soeUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.Soe);
			soeUI.GetComponent<Button>().interactable = achieved;
			soeUI.GetComponent<Button>().onClick.AddListener(delegate
			{
				ChooseFreshStart(SpawnSetupType.Start4);
			});

			if (Debug.isDebugBuild)
			{
				StartingPointOptionData testShipData = ScriptableObject.CreateInstance<StartingPointOptionData>();
				testShipData.Type = StartingPointOption.FreshStart;
				testShipData.Background = freshStartUI.Data.Background;
				testShipData.Title = "Test ship";
				testShipData.Description = "Development only. Crew quarters, command and life support modules, always spawned the same way.";
				StartingPointOptionUI testShipUI = Instantiate(StartingPointUI, FreshStartSpawnOptions);
				testShipUI.Type = StartingPointOption.FreshStart;
				testShipUI.Data = testShipData;
				testShipUI.GetComponent<Button>().onClick.AddListener(delegate
				{
					ChooseFreshStart(SpawnSetupType.TestShip);
				});
			}
		}

		private void ChooseFreshStart(SpawnSetupType setupType)
		{
			ChooseSpawn(new SpawnPointDetails
			{
				SpawnSetupType = setupType,
				IsPartOfCrew = false,
				PlayersOnShip = new List<string>()
			});
		}

		private async UniTaskVoid PollInvitedSpawnPoints(Func<UniTask<List<SpawnPointDetails>>> pollInvitesCallback,
			Action<SpawnPointDetails> spawnChoiceBeingPolled, Button inviteOptionButton)
		{
			CancellationToken destroyed = this.GetCancellationTokenOnDestroy();
			while (true)
			{
				bool wasDestroyed = await UniTask.Delay(InvitePollIntervalMs, cancellationToken: destroyed)
					.SuppressCancellationThrow();
				if (wasDestroyed || _onSpawnChosen != spawnChoiceBeingPolled)
				{
					return;
				}

				List<SpawnPointDetails> invitedSpawnPoints = await pollInvitesCallback();
				if (destroyed.IsCancellationRequested || _onSpawnChosen != spawnChoiceBeingPolled)
				{
					return;
				}

				if (invitedSpawnPoints is not null)
				{
					ShowInvitedSpawnPoints(invitedSpawnPoints, inviteOptionButton);
				}
			}
		}

		private void ChooseSpawn(SpawnPointDetails details)
		{
			// Every tile routes through here, so a second click cannot start a second spawn.
			if (_onSpawnChosen is null)
			{
				return;
			}

			Action<SpawnPointDetails> onChosen = _onSpawnChosen;
			_onSpawnChosen = null;
			gameObject.SetActive(false);
			onChosen(details);
		}

		private Button ShowStartingPoints(bool canContinue)
		{
			FreshStartSpawnOptions.gameObject.Activate(value: false);
			SpawnOptions.DestroyAll<StartingPointOptionUI>();
			SpawnOptions.gameObject.Activate(value: true);
			SpawnPointScreen.SetActive(value: false);

			// Show fresh start. canContinue determines if we're able to open the next menu with spawn points.
			StartingPointOptionUI freshStartOptionUI = Instantiate(StartingPointUI, SpawnOptions);
			freshStartOptionUI.Type = StartingPointOption.NewGame;
			freshStartOptionUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.NewGame);
			if (canContinue)
			{
				freshStartOptionUI.GetComponent<Button>().onClick.AddListener(
					() => GlobalGUI.ShowConfirmMessageBox(Localization.FreshStartConfrimTitle, Localization.FreshStartConfrimText,
				Localization.Yes, Localization.No, ShowFreshStartOptions));
			}
			else
			{
				freshStartOptionUI.GetComponent<Button>().onClick.AddListener(ShowFreshStartOptions);
			}

			StartingPointOptionUI continueOptionUI = Instantiate(StartingPointUI, SpawnOptions);
			continueOptionUI.Type = StartingPointOption.Continue;
			continueOptionUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.Continue);
			SpawnPointDetails continueSpawnPoint = new SpawnPointDetails
			{
				SpawnSetupType = SpawnSetupType.Continue,
				IsPartOfCrew = false,
				PlayersOnShip = new List<string>()
			};
			continueOptionUI.GetComponent<Button>().onClick
				.AddListener(delegate { ChooseSpawn(continueSpawnPoint); });
			continueOptionUI.GetComponent<Button>().interactable = canContinue;

			// In single player mode add a custom starting point option, while in multiplayer add an invite starting point option.
			StartingPointOptionUI inviteCustomOptionUI = Instantiate(StartingPointUI, SpawnOptions);
			inviteCustomOptionUI.Type = StartingPointOption.Invite;
			inviteCustomOptionUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.Invite);
			inviteCustomOptionUI.GetComponent<Button>().onClick.AddListener(delegate
			{
				SpawnPointScreen.SetActive(value: true);
			});
			InstantiateFreshStartOptions();
			return inviteCustomOptionUI.GetComponent<Button>();
		}

		private void ShowInvitedSpawnPoints(List<SpawnPointDetails> invitedSpawnPoints, Button inviteOptionButton)
		{
			SpawnPointsHolder.DestroyAll<SpawnPointOptionUI>();
			foreach (SpawnPointDetails spawnPoint in invitedSpawnPoints)
			{
				CreateInviteSpawnPoints(spawnPoint);
			}

			inviteOptionButton.interactable = invitedSpawnPoints.Count > 0;
			if (invitedSpawnPoints.Count == 0)
			{
				SpawnPointScreen.SetActive(value: false);
			}
		}

		private void CreateInviteSpawnPoints(SpawnPointDetails spawnPoint)
		{
			string name = !spawnPoint.Name.IsNullOrEmpty()
				? spawnPoint.Name
				: spawnPoint.SpawnSetupType.ToLocalizedString();
			string crew = spawnPoint.PlayersOnShip is null || spawnPoint.PlayersOnShip.Count <= 0
				? string.Empty
				: string.Join(", ", spawnPoint.PlayersOnShip.ToArray());

			SpawnPointOptionUI option = Instantiate(SpawnPointOptionPrefab, SpawnPointsHolder);
			option.Initialise(name, crew, delegate
			{
				SpawnPointScreen.SetActive(value: false);
				ChooseSpawn(spawnPoint);
			});
		}
	}
}
