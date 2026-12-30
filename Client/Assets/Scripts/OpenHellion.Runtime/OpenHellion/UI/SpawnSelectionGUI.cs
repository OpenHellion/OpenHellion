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
		private enum SpawnPointScreenState
		{
			InvitedSpawnPoints,
			DebugStarts
		}

		public enum StartingPointOption
		{
			NewGame = 2,
			FreshStart = 3,
			Continue = 4,
			Invite = 5,
			CustomStartingPoint = 6,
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

		public RawImage CurrentSpawnPointScreenshot;

		public Text CurrentSpawnPointDescription;

		private const int InvitePollIntervalMs = 5000;

		private Action<SpawnPointDetails> _onSpawnChosen;

		private Action _onExit;

		private List<SpawnPointDetails> _invitesSpawnPoints = new List<SpawnPointDetails>();

		private SpawnPointScreenState _spawnPointScreenState;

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
			UpdateInvitedSpawnPoints(spawnPoints ?? new List<SpawnPointDetails>(), inviteOptionButton);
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
					UpdateInvitedSpawnPoints(invitedSpawnPoints, inviteOptionButton);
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

			StartingPointOptionUI inviteOptionUI = Instantiate(StartingPointUI, SpawnOptions);
			inviteOptionUI.Type = StartingPointOption.Invite;
			inviteOptionUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.Invite);
			inviteOptionUI.GetComponent<Button>().onClick.AddListener(ShowInvitedSpawnPoints);

			if (Debug.isDebugBuild)
			{
				StartingPointOptionUI customStartOptionUI = Instantiate(StartingPointUI, SpawnOptions);
				customStartOptionUI.Type = StartingPointOption.CustomStartingPoint;
				customStartOptionUI.Data = StartingPointData.FirstOrDefault(m => m.Type == StartingPointOption.CustomStartingPoint);
				if (canContinue)
				{
					customStartOptionUI.GetComponent<Button>().onClick.AddListener(
						() => GlobalGUI.ShowConfirmMessageBox(Localization.FreshStartConfrimTitle, Localization.FreshStartConfrimText,
							Localization.Yes, Localization.No, ShowDebugStarts));
				}
				else
				{
					customStartOptionUI.GetComponent<Button>().onClick.AddListener(ShowDebugStarts);
				}
			}

			InstantiateFreshStartOptions();
			return inviteOptionUI.GetComponent<Button>();
		}

		private void ShowDebugStarts()
		{
			_spawnPointScreenState = SpawnPointScreenState.DebugStarts;
			SpawnPointsHolder.DestroyAll<SpawnPointOptionUI>();

			(SpawnSetupType SetupType, string Name, string Description)[] debugStarts =
			{
				(SpawnSetupType.TestShip, "Test ship", Localization.SpawnTestShipDescription),
				(SpawnSetupType.FreeRoamSteropes, Localization.FreeRoamSteropes, Localization.SpawnFreeRoamDescription),
				(SpawnSetupType.FreeRoamArges, Localization.FreeRoamArges, Localization.SpawnFreeRoamDescription),
				(SpawnSetupType.MiningSteropes, Localization.MiningSteropes, Localization.SpawnMiningDescription),
				(SpawnSetupType.MiningArges, Localization.MiningArges, Localization.SpawnMiningDescription)
			};
			foreach ((SpawnSetupType setupType, string name, string description) in debugStarts)
			{
				SpawnPointOptionUI option = Instantiate(SpawnPointOptionPrefab, SpawnPointsHolder);
				option.Initialise(name, string.Empty, delegate
				{
					SpawnPointScreen.SetActive(value: false);
					ChooseFreshStart(setupType);
				}, () => ShowSpawnPointInfo(Globals.SpriteManager.GetTexture(setupType), description));
			}

			ShowSpawnPointInfo(Globals.SpriteManager.GetTexture(debugStarts[0].SetupType), debugStarts[0].Description);
			SpawnPointScreen.SetActive(value: true);
		}

		private void ShowSpawnPointInfo(Texture2D screenshot, string description)
		{
			CurrentSpawnPointScreenshot.texture = screenshot;
			CurrentSpawnPointDescription.text = description;
		}

		private void ShowInvitedSpawnPoints()
		{
			_spawnPointScreenState = SpawnPointScreenState.InvitedSpawnPoints;
			ShowSpawnPointInfo(Globals.SpriteManager.DefaultSceneTexture, string.Empty);
			ListInvitedSpawnPoints();
			SpawnPointScreen.SetActive(value: true);
		}

		private void UpdateInvitedSpawnPoints(List<SpawnPointDetails> invitedSpawnPoints, Button inviteOptionButton)
		{
			_invitesSpawnPoints = invitedSpawnPoints;
			inviteOptionButton.interactable = invitedSpawnPoints.Count > 0;
			if (_spawnPointScreenState != SpawnPointScreenState.InvitedSpawnPoints)
			{
				return;
			}

			ListInvitedSpawnPoints();
			if (invitedSpawnPoints.Count == 0)
			{
				SpawnPointScreen.SetActive(value: false);
			}
		}

		private void ListInvitedSpawnPoints()
		{
			SpawnPointsHolder.DestroyAll<SpawnPointOptionUI>();
			foreach (SpawnPointDetails spawnPoint in _invitesSpawnPoints)
			{
				CreateInviteSpawnPoints(spawnPoint);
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
