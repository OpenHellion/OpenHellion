// InitialisingSceneManager.cs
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

using UnityEngine;
using UnityEngine.AddressableAssets;
using System;
using OpenHellion.IO;
using OpenHellion.Social;
using OpenHellion.UI;
using UnityEngine.SceneManagement;
using ZeroGravity;
using ZeroGravity.UI;
using Cysharp.Threading.Tasks;
using OpenHellion.Social.RichPresence;
using OpenHellion.Utility;

namespace OpenHellion
{
	/// <summary>
	/// 	Checks if the program has all required specifications and dependencies it needs to run.
	/// </summary>
	public class InitialisingSceneManager : MonoBehaviour
	{
		public enum SceneLoadTypeValue
		{
			Simple,
			PreloadWithCopy
		}

		public static SceneLoadTypeValue SceneLoadType = SceneLoadTypeValue.PreloadWithCopy;

		private const int SocialServerAttempts = 3;

		private const int SocialServerRetryDelayMs = 2000;

		[SerializeField] private StartupGUI _startupGUI;

		private void Awake()
		{
			Profile.Load();

			// Only load simple scenes if we have little available memory, regardless of settings.
			if (SystemInfo.systemMemorySize < 6000 || Application.isEditor)
			{
				SceneLoadType = SceneLoadTypeValue.Simple;
			}
			else
			{
				int property = new Properties("Properties.ini").GetProperty("load_type", (int)SceneLoadType);
				if (Enum.IsDefined(typeof(SceneLoadTypeValue), property))
				{
					SceneLoadType = (SceneLoadTypeValue)property;
				}
			}

			ControlsSubsystem.Reset();
			Settings.LoadSettings();

			Localization.LoadLanguage(Settings.SettingsData.LanguageCode);

			try
			{
				RichPresenceManager.Initialise();
				RichPresenceManager.UpdateStatus();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("Unhandled error when attempting to start rich presence. Exception: " + ex);
			}
		}

		private async UniTaskVoid Start()
		{
			HiResTime.Start();

			// Set some hard limits.
			if (SystemInfo.systemMemorySize < 4000 || SystemInfo.processorFrequency < 2000)
			{
				Debug.LogError("System has invalid specifications. Exiting...");
				GlobalGUI.ShowErrorMessage(Localization.SystemError, Localization.InvalidSystemSpesifications,
					Application.Quit);
				HiResTime.Stop();
			}
			else
			{
				if (SceneLoadType == SceneLoadTypeValue.PreloadWithCopy)
				{
					_startupGUI.OpenPreloading();
					try
					{
						await Addressables.LoadAssetsAsync<GameObject>("ArtificialBody", null)
							.ToUniTask(Progress.Create<float>(_startupGUI.UpdateProgressBar));
					}
					catch (Exception exception)
					{
						Debug.LogError("Preloading artificial bodies failed. Exiting... " + exception);
						GlobalGUI.ShowErrorMessage(Localization.SystemError, exception.Message, Application.Quit);
						HiResTime.Stop();
						return;
					}
					_startupGUI.ClosePreloading();
				}

				await ResolvePlayerIdentity();
				await UniTask.WaitWhile(() => !Profile.HasIdentity);
				await SceneManager.LoadSceneAsync(1, LoadSceneMode.Single);
			}
		}

		// Fetch our identity from the social server if there is one, derive it from a local username if not.
		private async UniTask ResolvePlayerIdentity()
		{
			// Pseudocode for when a social client exists:
			// for attempt in 1..SocialServerAttempts:
			//     try: hasSession = await socialClient.RestoreSession(); break
			//     catch: Debug.LogWarning($"Could not reach the social server: {exception.Message}")
			//     after the last attempt: ask Retry/Quit with Localization.NoSocialServerConnection, Quit ends the game
			//     await UniTask.Delay(SocialServerRetryDelayMs * attempt)
			// if !hasSession:
			//     UniTaskCompletionSource signedIn = new();
			//     Profile.OnRequireSignIn?.Invoke(() => signedIn.TrySetResult());
			//     await signedIn.Task;
			// the player's name and id now come from socialClient.GetDisplayName() and socialClient.GetPlayerId()
			// return


			if (!Profile.HasUsername)
			{
				Profile.OnRequireUsername?.Invoke();
				await UniTask.WaitWhile(() => !Profile.HasUsername);
			}

			Profile.PlayerId = Profile.DeriveId(Profile.Username);
			Profile.Save();
		}
	}
}
