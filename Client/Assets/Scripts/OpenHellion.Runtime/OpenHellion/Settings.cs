// Settings.cs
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
using System.IO;
using OpenHellion.Data;
using OpenHellion.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZeroGravity.Objects;

namespace OpenHellion
{
	/// <summary>
	///		Owns the settings the player has applied: loads them from disk, pushes them into the engine and saves them.
	/// </summary>
	public static class Settings
	{
		private const string SettingsFileName = "Settings.json";

		private const int MainRendererIndex = 0;

		private const int MainRendererWithAmbientOcclusionIndex = 2;

		public static SettingsData SettingsData = new SettingsData();

		public static Action OnSaveAction;

		public static void LoadSettings()
		{
			SettingsData loadedSettings = null;
			if (File.Exists(Path.Combine(Application.persistentDataPath, SettingsFileName)))
			{
				try
				{
					loadedSettings = JsonSerialiser.LoadPersistent<SettingsData>(SettingsFileName);
				}
				catch (Exception exception)
				{
					Debug.LogWarning($"Replacing unreadable settings file with defaults: {exception.Message}");
				}
			}

			bool settingsFileIsUsable = loadedSettings != null && loadedSettings.SettingsVersion == Globals.SettingsVersion;
			int highestResolutionIndex = Screen.resolutions.Length - 1;
			if (settingsFileIsUsable)
			{
				SettingsData = loadedSettings;
				SettingsData.ResolutionIndex =
					System.Math.Min(SettingsData.ResolutionIndex, highestResolutionIndex);
			}
			else
			{
				SettingsData = new SettingsData();
				SettingsData.ResolutionIndex = highestResolutionIndex;
			}

			ApplySettings(SettingsData);

			if (!settingsFileIsUsable)
			{
				SaveSettings();
			}
		}

		public static void ApplySettings(SettingsData settings)
		{
			ControlsSubsystem.RealSensitivity = settings.MouseSensitivity;
			ControlsSubsystem.InputActions.RemoveAllBindingOverrides();
			if (!string.IsNullOrEmpty(settings.BindingOverridesJson))
			{
				ControlsSubsystem.InputActions.LoadBindingOverridesFromJson(settings.BindingOverridesJson);
			}

			QualitySettings.SetQualityLevel(settings.QualityIndex, applyExpensiveChanges: true);
			QualitySettings.globalTextureMipmapLimit = settings.TextureIndex;
			Resolution resolution = Screen.resolutions[settings.ResolutionIndex];
			Screen.SetResolution(resolution.width, resolution.height, settings.Fullscreen);

			AkSoundEngine.SetRTPCValue(SoundManager.MasterVolume, settings.MasterVolume);
			AkSoundEngine.SetRTPCValue(SoundManager.AmbienceVolume, settings.AmbienceVolume);
			AudioListener.volume = settings.VoiceVolume / 100f;

			if (MyPlayer.Instance != null)
			{
				ApplyToMainCamera(MyPlayer.Instance.FpsController.MainCamera, settings);
			}
		}

		public static void ApplyToMainCamera(Camera mainCamera, SettingsData settings)
		{
			UniversalAdditionalCameraData cameraData = mainCamera.GetUniversalAdditionalCameraData();
			cameraData.antialiasing = (AntialiasingMode)settings.AntialiasingIndex;
			cameraData.SetRenderer(settings.AmbientOcclusion ? MainRendererWithAmbientOcclusionIndex : MainRendererIndex);

			VolumeProfile mainCameraOwnProfileCopy = mainCamera.GetComponent<Volume>().profile;
			if (!mainCameraOwnProfileCopy.TryGet(out Bloom bloom) ||
				!mainCameraOwnProfileCopy.TryGet(out MotionBlur motionBlur) ||
				!mainCameraOwnProfileCopy.TryGet(out ChromaticAberration chromaticAberration))
			{
				throw new InvalidOperationException(
					$"The volume on {mainCamera.name} lacks an effect that the video settings toggle.");
			}

			bloom.active = settings.Bloom;
			motionBlur.active = settings.MotionBlur;
			chromaticAberration.active = settings.ChromaticAberration;
		}

		public static void SaveSettings()
		{
			JsonSerialiser.SerializePersistent(SettingsData, SettingsFileName);
			OnSaveAction?.Invoke();
		}
	}
}
