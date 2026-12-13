using System;
using OpenHellion;
using OpenHellion.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;
using ZeroGravity.Objects;

namespace ZeroGravity.UI
{
	public class PauseMenu : MonoBehaviour
	{
		public GameObject MainMenuPanel;

		public static bool DisableGameMenu;

		public Text LogoutMainMenu;

		[Title("Game menu options")] public GameObject InGameMenuScreen;

		[Title("Server info")] public GameObject ServerInfoScreen;

		public GameObject ServerRestart;

		public Text ServerRestartTime;

		[FormerlySerializedAs("_worldState")] [SerializeField] private World _world;

		private void Update()
		{
			if (ServerInfoScreen.activeInHierarchy)
			{
				if (_world.ServerRestartTime.HasValue)
				{
					ServerRestart.SetActive(true);
					TimeSpan timeSpan = _world.ServerRestartTime.Value - DateTime.UtcNow;
					ServerRestartTime.text =
						$"{(int)timeSpan.TotalHours:00}:{timeSpan.Minutes:00}:{timeSpan.Seconds:00}";
					if (timeSpan.TotalMinutes < 5.0)
					{
						ServerRestartTime.color = Colors.Red;
					}
					else
					{
						ServerRestartTime.color = Colors.White;
					}
				}
				else
				{
					ServerRestart.SetActive(false);
				}
			}

			if (Keyboard.current.escapeKey.wasPressedThisFrame && !DisableGameMenu)
			{
				if (GlobalGUI.IsSettingsScreenOpen)
				{
					GlobalGUI.CloseSettingsScreen();
				}
				else
				{
					ResumeButton();
				}
			}
		}

		public void MainMenu(bool isUp)
		{
			MainMenuPanel.SetActive(isUp);
			if (isUp)
			{
				ServerInfoScreen.SetActive(false);
				InGameMenuScreen.SetActive(true);
				LogoutMainMenu.text = Localization.Logout.ToUpper();
			}
		}

		public void OpenSettingsButton()
		{
			GlobalGUI.OpenSettingsScreen();
		}

		public void ResumeButton()
		{
			if (ServerInfoScreen.activeInHierarchy)
			{
				ServerInfoScreen.SetActive(false);
				InGameMenuScreen.SetActive(true);
				return;
			}

			_world.SimulationGUI.SwitchMenu(SimulationGUI.Menu.None);
		}

		public void LogoutButton()
		{
			GlobalGUI.ShowConfirmMessageBox(Localization.Logout, Localization.AreYouSureLogout, Localization.Yes,
				Localization.No, _world.LogOut);
		}

		public void ExitGameButton()
		{
			GlobalGUI.ShowConfirmMessageBox(Localization.ExitGame, Localization.AreYouSureExitGame, Localization.Yes,
				Localization.No, ExitGameYes);
		}

		public void ExitGameYes()
		{
			Application.Quit();
		}

		public void RespawnButton()
		{
			GlobalGUI.ShowConfirmMessageBox(Localization.Respawn, Localization.AreYouSureRespawn, Localization.Yes,
				Localization.No, PlayerRespawnYes);
		}

		public void PlayerRespawnYes()
		{
			_world.InGameGUI.QuestCutScene.OnCutSceneFinished();
			_world.SimulationGUI.SwitchMenu(SimulationGUI.Menu.None);
			_world.InWorldPanels.Detach();
			MyPlayer.Instance.Suicide();
		}

		public void ServerInfoButton()
		{
			InGameMenuScreen.SetActive(false);
			ServerInfoScreen.SetActive(true);
		}

		public void ReportIssueButton()
		{
			Application.OpenURL("https://github.com/OpenHellion/OpenHellion/issues/new/choose");
		}
	}
}
