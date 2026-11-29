// SettingsData.cs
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

namespace OpenHellion.Data
{
	public class SettingsData
	{
		public int SettingsVersion;

		public bool ShowTutorial;

		public bool DisableChat;

		public bool ShowTips;

		public bool AutoStabilization;

		public float HeadBobStrength;

		public bool ShowCrosshair;

		public string LanguageCode;

		public float MouseSensitivity;

		public bool InvertMouse;

		public bool InvertMouseWhileDriving;

		public string BindingOverridesJson;

		public int ResolutionIndex;

		public int QualityIndex;

		public int TextureIndex;

		public int ShadowIndex;

		public int AntialiasingIndex;

		public bool VolumetricLights;

		public bool Fullscreen;

		public bool AmbientOcclusion;

		public bool MotionBlur;

		public bool EyeAdaptation;

		public bool Bloom;

		public bool ChromaticAberration;

		public float MasterVolume;

		public float VoiceVolume;

		public float AmbienceVolume;

		public SettingsData()
		{
			SettingsVersion = Globals.SettingsVersion;

			ShowTutorial = true;
			DisableChat = false;
			ShowTips = true;
			AutoStabilization = true;
			HeadBobStrength = 0f;
			ShowCrosshair = true;
			LanguageCode = "en-GB";

			MouseSensitivity = 1f;
			InvertMouse = false;
			InvertMouseWhileDriving = false;
			BindingOverridesJson = string.Empty;

			ResolutionIndex = 0;
			QualityIndex = 2;
			TextureIndex = 1;
			ShadowIndex = 2;
			AntialiasingIndex = 1;
			VolumetricLights = false;
			Fullscreen = true;
			AmbientOcclusion = true;
			MotionBlur = false;
			EyeAdaptation = true;
			Bloom = true;
			ChromaticAberration = true;

			MasterVolume = 80f;
			VoiceVolume = 100f;
			AmbienceVolume = 100f;
		}
	}
}
