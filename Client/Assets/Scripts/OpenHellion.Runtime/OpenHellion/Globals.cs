// Globals.cs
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
using OpenHellion.Diagnostics;
using OpenHellion.IO;
using OpenHellion.Net;
using OpenHellion.Social;
using OpenHellion.Social.Message;
using OpenHellion.Social.RichPresence;
using OpenHellion.UI;
using UnityEngine;
using ZeroGravity;
using OpenHellion.Data;
using OpenHellion.Network.Messages;
using ZeroGravity.UI;
using OpenHellion.Network.Serialisation;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace OpenHellion
{
	/// <summary>
	///		A class that has data and functions that we can call anywhere in the game. This means that this class always exists, and can be called from anywhere.
	/// </summary>
	public class Globals : MonoBehaviour
	{
		private static readonly uint NetworkDataHash = ClassHasher.GetClassHashCode(typeof(NetworkData));

		private static readonly uint SceneDataHash = ClassHasher.GetClassHashCode(typeof(ISceneData));

		public static readonly uint CombinedHash = NetworkDataHash * SceneDataHash;

		public static ServerConnectionInfo? LastConnectedServer;

		[NonSerialized] public Action OnHellionQuit;

		public float DefaultCameraFov = 75f;

		public float SpecialCameraFov = 40f;

		public float MouseSpeedOnPanels = 30f;

		public const int SettingsVersion = 1;

		[SerializeField]
		private SceneLoader _sceneLoader;

		[SerializeField]
		private SpriteManager _spriteManager;

		[SerializeField]
		private SoundEffect _soundEffect;

		public static Globals Instance { get; private set; }

		public static SceneLoader SceneLoader
		{
			get
			{
				return Instance._sceneLoader;
			}
		}

		public static SpriteManager SpriteManager
		{
			get
			{
				return Instance._spriteManager;
			}
		}

		public static SoundEffect SoundEffect
		{
			get
			{
				return Instance._soundEffect;
			}
		}

		private void Awake()
		{
			if (Instance != null)
			{
				Debug.LogError("Two instances of GlobalFunctions found!");
				Destroy(this);
				return;
			}

			DiagnosticsLog.Write($"combined hash: {CombinedHash}");

			Instance = this;
			DontDestroyOnLoad(gameObject);

		}

		private void OnDisable()
		{
			RichPresenceManager.Shutdown();
		}

		private void OnApplicationQuit()
		{
			OnHellionQuit?.Invoke();
			NetworkController.Disconnect();
			HiResTime.Stop();
#if UNITY_EDITOR
			EditorApplication.ExitPlaymode();
#endif
		}

		/// <summary>
		/// 	Toggles the visibility and lock state of the cursor. No value inverts the current value.
		/// </summary>
		public static void ToggleCursor(bool? val = null)
		{
			Cursor.visible = !val.HasValue ? !Cursor.visible : val.Value;
			if (!Cursor.visible)
			{
				Cursor.lockState = CursorLockMode.Locked;
			}
			else
			{
				Cursor.lockState = CursorLockMode.None;
			}
		}

		/// <summary>
		///		Get an invite string that other players can use to connect to our game.
		/// </summary>
		/// <param name="spawnPointId">The spawn point to join. Leave as null to just invite to session.</param>
		/// <returns>Secret to join.</returns>
		public static string GetInviteString(VesselObjectID spawnPointId)
		{
			if (LastConnectedServer is not { } server)
			{
				return null;
			}

			InviteMessage inviteMessage = new InviteMessage
			{
				Time = Time.time,
				IpAddress = server.IpAddress,
				GamePort = server.GamePort,
				StatusPort = server.StatusPort,
				SpawnPointId = spawnPointId
			};
			return JsonSerialiser.Serialize(inviteMessage);
		}
	}
}
