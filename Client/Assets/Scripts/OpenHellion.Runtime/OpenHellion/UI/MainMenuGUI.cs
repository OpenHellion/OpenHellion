using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenHellion.Net;
using OpenHellion.Social.RichPresence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using ZeroGravity;
using OpenHellion.Network.Messages;
using ZeroGravity.UI;
using Cysharp.Threading.Tasks;

namespace OpenHellion.UI
{
	public class MainMenuGUI : MonoBehaviour
	{
		public enum Screen
		{
			None,
			CreateCharacter,
			StartingPoint
		}

		[Title("Start screen")] public SplashScreen SplashScreen;

		public ServerListGUI ServerList;

		public NewsPanel NewsPanel;

		public GameObject MainMenu;

		public GameObject Disclamer;

		public static bool ShowDisclaimer { get; private set; } = true;

		public TextMeshProUGUI VersionText;

		[Title("Disconnect screen")] public GameObject DisconnectScreen;

		public static bool WasDisconnectUncontrolled { private get; set; }

		// Set by GameStarter when a connection attempt fails.
		public static bool ReturnToServerList;

		[Title("Character screen")]
		public InputField CharacterInputField;

		public GameObject CreateCharacterPanel;

		public Text CurrentGenderText;

		[Title("Spawn point selection screen")]
		public SpawnSelectionGUI SpawnSelection;

		private Gender _currentGenderGUI;

		private Action<CharacterData> _onCharacterCreated;

		private void Awake()
		{
			if (WasDisconnectUncontrolled)
			{
				DisconnectScreen.SetActive(value: true);
				WasDisconnectUncontrolled = false;
			}

#if UNITY_DEBUG
			RichPresenceManager.SetAchievement(AchievementID.other_testing_squad_member);
#endif
		}

		private void Start()
		{
			// Localize text in child objects.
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

			Globals.ToggleCursor(true);
			Disclamer.SetActive(ShowDisclaimer);
			if (ShowDisclaimer)
			{
				SplashScreen.StartVideo(0);
			}
			else
			{
				DisclaimerAgree();
			}

			VersionText.text = string.Format(Localization.ClientVersion, Application.version);

			RichPresenceManager.UpdateStatus();

			if (ReturnToServerList)
			{
				ReturnToServerList = false;
				PlayButton();
			}
		}

		private void Update()
		{
			// Exiting the splash screen is handled by its own script.
			if (SplashScreen.VideoPlayer.isPlaying)
			{
				return;
			}

			if (Keyboard.current.anyKey.wasPressedThisFrame)
			{
				if (DisconnectScreen.activeInHierarchy)
				{
					DisconnectScreen.SetActive(false);
					return;
				}

				// Close the disclaimer.
				if (Disclamer.activeInHierarchy)
				{
					DisclaimerAgree();
					return;
				}
			}

			if (Keyboard.current.enterKey.wasPressedThisFrame)
			{
				if (MainMenu.activeInHierarchy)
				{
					PlayButton();
				}
				else if (CreateCharacterPanel.activeInHierarchy)
				{
					CreateCharacterButton();
				}
			}

			// If esc is clicked.
			if (Keyboard.current.escapeKey.wasPressedThisFrame)
			{
				if (NewsPanel.gameObject.activeInHierarchy)
				{
					NewsPanel.Close();
				}
			}

			RichPresenceManager.Update();
		}

		public void DisclaimerAgree()
		{
			ShowDisclaimer = false;
			Disclamer.SetActive(ShowDisclaimer);
			Globals.SoundEffect.SwitchAmbience("MainMenu");
			Globals.SoundEffect.Play(0, dontPlayIfPlaying: true);
		}

		public void DiscordButton()
		{
			Application.OpenURL("https://discord.gg/9nGWgQ8Uyf");
		}

		public void ReportIssueButton()
		{
			Application.OpenURL("https://github.com/OpenHellion/OpenHellion/issues/new/choose");
		}

		/// <param name="pollInvitesCallback">Polled while the screen is open.</param>
		public void ShowSpawnSelection(List<SpawnPointDetails> spawnPoints, bool canContinue,
			Func<UniTask<List<SpawnPointDetails>>> pollInvitesCallback, Action<SpawnPointDetails> onChosen)
		{
			SelectScreen(Screen.StartingPoint);
			SpawnSelection.Show(spawnPoints, canContinue, pollInvitesCallback, delegate(SpawnPointDetails chosenSpawn)
			{
				SelectScreen(Screen.None);
				if (chosenSpawn.SpawnSetupType is SpawnSetupType.None or SpawnSetupType.Continue)
				{
					onChosen(chosenSpawn);
				}
				else
				{
					SplashScreen.FreshStart(() => onChosen(chosenSpawn));
				}
			}, () => SelectScreen(Screen.None));
		}

		/// <summary>
		/// 	Open one of the most important screens on the main menu.
		/// </summary>
		public void SelectScreen(Screen screen)
		{
			switch (screen)
			{
				case Screen.None:
					MainMenu.SetActive(true);
					CreateCharacterPanel.SetActive(false);
					SpawnSelection.gameObject.SetActive(false);
					GlobalGUI.CloseLoadingScreen();
					break;
				case Screen.CreateCharacter:
					MainMenu.SetActive(false);
					CreateCharacterPanel.SetActive(true);
					SpawnSelection.gameObject.SetActive(false);
					GlobalGUI.CloseLoadingScreen();
					break;
				case Screen.StartingPoint:
					MainMenu.SetActive(false);
					CreateCharacterPanel.SetActive(false);
					SpawnSelection.gameObject.SetActive(true);
					GlobalGUI.CloseLoadingScreen();
					break;
			}
		}

		/// <summary>
		///		Starts connecting to multiplayer assuming you are on the main menu screen.
		/// </summary>
		public void PlayButton()
		{
			SelectScreen(Screen.None);
			ServerList.Open();
		}

		/// <summary>
		/// 	The settings button in the main menu.
		/// </summary>
		public void SettingsButton()
		{
			GlobalGUI.OpenSettingsScreen();
		}

		/// <summary>
		/// 	The quit button in the main menu.
		/// </summary>
		public void QuitButton()
		{
			Application.Quit();
		}

		public void ShowCharacterCreation(string suggestedName, Action<CharacterData> onCreated)
		{
			_onCharacterCreated = onCreated;
			CharacterInputField.text = suggestedName;
			SwitchCurrentGender();
			SelectScreen(Screen.CreateCharacter);
		}

		public void CreateCharacterButton()
		{
			if (CharacterInputField.text.IsNullOrEmpty())
			{
				return;
			}

			Action<CharacterData> onCreated = _onCharacterCreated;
			_onCharacterCreated = null;
			SelectScreen(Screen.None);

			onCreated?.Invoke(new CharacterData
			{
				DisplayName = CharacterInputField.text,
				Gender = _currentGenderGUI,
				HeadType = 1,
				HairType = 1
			});
		}

		public void SwitchCurrentGender()
		{
			_currentGenderGUI = _currentGenderGUI == Gender.Male ? Gender.Female : Gender.Male;
			CurrentGenderText.text = _currentGenderGUI.ToLocalizedString();
			//TODO: InventoryCharacterPreview.Instance.ChangeGender(_currentGenderGUI);
		}

		public void QuitGameButton()
		{
			GlobalGUI.ShowConfirmMessageBox(Localization.ExitGame, Localization.AreYouSureExitGame, Localization.Yes,
				Localization.No, Application.Quit);
		}
	}
}
