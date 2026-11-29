// SettingsScreen.cs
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
using System.Text.RegularExpressions;
using OpenHellion.Data;
using OpenHellion.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZeroGravity;
using ConfigAction = OpenHellion.IO.ControlsSubsystem.ConfigAction;

namespace OpenHellion.UI
{
	/// <summary>
	///		Builds the settings screen from one table of rows, and moves values between the screen and <see cref="SettingsData"/>.
	///		Adding a setting means adding its field to the settings data and one row to <see cref="Rows"/>.
	/// </summary>
	public static class SettingsScreen
	{
		private enum Tab
		{
			Game,
			Controls,
			Video,
			Audio
		}

		private enum RowKind
		{
			Header,
			Toggle,
			Slider,
			Choice,
			KeyBinding,
			ResetKeyBindings
		}

		private struct Row
		{
			public Tab Tab;
			public RowKind Kind;
			public string ControlName;
			public Func<string> Label;
			public float SliderMinimum;
			public float SliderMaximum;
			public Func<List<string>> Choices;
			public Func<SettingsData, object> GetValue;
			public Action<SettingsData, object> SetValue;
			public ConfigAction BindingAction;
			public string BindingCompositePart;
		}

		private const int MainMenuSceneIndex = 1;

		private const string ListeningForKeyClass = "settings-key-binding--listening";

		private const string HighlightColour = "<color=#A0D3F8>";

		private static readonly Row[] Rows =
		{
			HeaderRow(Tab.Game, () => Localization.GeneralSettings),
			SliderRow(Tab.Game, "HeadBobStrength", () => Localization.HeadBobStrength, 0f, 1f,
				settings => settings.HeadBobStrength,
				(settings, value) => settings.HeadBobStrength = value),
			ToggleRow(Tab.Game, "HideTutorial", () => Localization.HideTutorial,
				settings => !settings.ShowTutorial,
				(settings, value) => settings.ShowTutorial = !value),
			ToggleRow(Tab.Game, "DisableChat", () => "Disable chat",
				settings => settings.DisableChat,
				(settings, value) => settings.DisableChat = value),
			ToggleRow(Tab.Game, "HideTips", () => Localization.HideTips,
				settings => !settings.ShowTips,
				(settings, value) => settings.ShowTips = !value),
			ToggleRow(Tab.Game, "ShowCrosshair", () => Localization.ShowCrosshair,
				settings => settings.ShowCrosshair,
				(settings, value) => settings.ShowCrosshair = value),
			HeaderRow(Tab.Game, () => Localization.ShipSettings),
			ToggleRow(Tab.Game, "AutoStabilisation", () => Localization.AutoStabilization,
				settings => settings.AutoStabilization,
				(settings, value) => settings.AutoStabilization = value),
			HeaderRow(Tab.Game, () => Localization.GlobalSettings),
			ChoiceRow(Tab.Game, "Language", () => Localization.ChooseLanguage,
				() => Localization.Languages.Select(language => language.NativeName).ToList(),
				settings => Array.FindIndex(Localization.Languages,
					language => language.Code == settings.LanguageCode),
				(settings, index) => settings.LanguageCode = Localization.Languages[index].Code),

			HeaderRow(Tab.Controls, () => Localization.MouseSettings),
			SliderRow(Tab.Controls, "MouseSensitivity", () => Localization.Sensitivity, 0.1f, 10f,
				settings => settings.MouseSensitivity,
				(settings, value) => settings.MouseSensitivity = value),
			ToggleRow(Tab.Controls, "InvertMouse", () => Localization.InvertMouse,
				settings => settings.InvertMouse,
				(settings, value) => settings.InvertMouse = value),
			ToggleRow(Tab.Controls, "InvertMouseWhileDriving", () => Localization.InvertMouseWhileDriving,
				settings => settings.InvertMouseWhileDriving,
				(settings, value) => settings.InvertMouseWhileDriving = value),
			HeaderRow(Tab.Controls, () => Localization.KeyboardSettings),
			new Row { Tab = Tab.Controls, Kind = RowKind.ResetKeyBindings, ControlName = "ResetKeyBindings", Label = () => Localization.ResetControls },
			HeaderRow(Tab.Controls, () => Localization.Movement),
			KeyBindingRow(ConfigAction.Forward, "positive", () => Localization.Forward),
			KeyBindingRow(ConfigAction.Forward, "negative", () => Localization.Backward),
			KeyBindingRow(ConfigAction.Right, "positive", () => Localization.Right),
			KeyBindingRow(ConfigAction.Right, "negative", () => Localization.Left),
			KeyBindingRow(ConfigAction.Lean, "positive", () => Localization.RotationClockwise),
			KeyBindingRow(ConfigAction.Lean, "negative", () => Localization.RotationAnticlockwise),
			KeyBindingRow(ConfigAction.Jump, null,
				() => $"{Localization.Jump} / {HighlightColour}{Localization.Up}</color>"),
			KeyBindingRow(ConfigAction.Crouch, null,
				() => $"{Localization.Crouch} / {HighlightColour}{Localization.Down}</color>"),
			KeyBindingRow(ConfigAction.Sprint, null,
				() => $"{Localization.Sprint} / {HighlightColour}{Localization.Grab}</color> / {Localization.Stabilization}"),
			KeyBindingRow(ConfigAction.FreeLook, null, () => Localization.FreeLook),
			HeaderRow(Tab.Controls, () => Localization.Actions),
			KeyBindingRow(ConfigAction.Inventory, null,
				() => $"{Localization.Inventory} / {HighlightColour}{Localization.ExitPanel}</color>"),
			KeyBindingRow(ConfigAction.Journal, null, () => Localization.Journal),
			KeyBindingRow(ConfigAction.Interact, null, () => Localization.InteractTakeInHands),
			KeyBindingRow(ConfigAction.Drop, null, () => Localization.DropThrow),
			KeyBindingRow(ConfigAction.Equip, null,
				() => $"{Localization.EquipItem} / {HighlightColour}{Localization.Reload}</color> / {Localization.ChangeDockingPort}"),
			KeyBindingRow(ConfigAction.ChangeStance, null, () => Localization.ChangeStance),
			KeyBindingRow(ConfigAction.ToggleLights, null, () => Localization.ToggleLights),
			KeyBindingRow(ConfigAction.WeaponMod, null, () => Localization.WeaponModKey),
			KeyBindingRow(ConfigAction.Melee, null, () => Localization.Melee),
			HeaderRow(Tab.Controls, () => Localization.Ship),
			KeyBindingRow(ConfigAction.EngineToggle, null, () => Localization.EngineToggle),
			KeyBindingRow(ConfigAction.ThrustUp, null, () => Localization.EngineThrustUp),
			KeyBindingRow(ConfigAction.ThrustDown, null, () => Localization.EngineThrustDown),
			KeyBindingRow(ConfigAction.MatchVelocity, null, () => Localization.MatchVelocityControl),
			HeaderRow(Tab.Controls, () => Localization.Suit),
			KeyBindingRow(ConfigAction.ToggleVisor, null, () => Localization.ToggleVisor),
			KeyBindingRow(ConfigAction.ToggleJetpack, null, () => Localization.ToggleJetpack),
			KeyBindingRow(ConfigAction.HelmetRadar, null, () => Localization.HelmetRadar),
			KeyBindingRow(ConfigAction.TargetUp, null, () => Localization.TargetUp),
			KeyBindingRow(ConfigAction.TargetDown, null, () => Localization.TargetDown),
			KeyBindingRow(ConfigAction.FilterLeft, null, () => Localization.FilterLeft),
			KeyBindingRow(ConfigAction.FilterRight, null, () => Localization.FilterRight),
			HeaderRow(Tab.Controls, () => Localization.Communications),
			KeyBindingRow(ConfigAction.Chat, null, () => Localization.Chat),
			KeyBindingRow(ConfigAction.Talk, null, () => Localization.Talk),
			KeyBindingRow(ConfigAction.Radio, null, () => Localization.Radio),
			HeaderRow(Tab.Controls, () => Localization.QuickActions),
			KeyBindingRow(ConfigAction.Quick1, null, () => Localization.Quick1),
			KeyBindingRow(ConfigAction.Quick2, null, () => Localization.Quick2),
			KeyBindingRow(ConfigAction.Quick3, null, () => Localization.Quick3),
			KeyBindingRow(ConfigAction.Quick4, null, () => Localization.Quick4),

			HeaderRow(Tab.Video, () => Localization.BasicVideoSettings),
			ToggleRow(Tab.Video, "Fullscreen", () => Localization.FullScreen,
				settings => settings.Fullscreen,
				(settings, value) => settings.Fullscreen = value),
			ChoiceRow(Tab.Video, "Resolution", () => Localization.Resolution,
				() => Screen.resolutions
					.Select(resolution => $"{resolution.width}x{resolution.height} ({resolution.refreshRateRatio}Hz)")
					.ToList(),
				settings => settings.ResolutionIndex,
				(settings, index) => settings.ResolutionIndex = index),
			ChoiceRow(Tab.Video, "Quality", () => Localization.Quality,
				() => QualitySettings.names.ToList(),
				settings => settings.QualityIndex,
				(settings, index) => settings.QualityIndex = index),
			ChoiceRow(Tab.Video, "TextureQuality", () => Localization.TextureQuality,
				() => new List<string> { "Full resolution", "Half resolution", "Quarter resolution", "Eighth resolution" },
				settings => settings.TextureIndex,
				(settings, index) => settings.TextureIndex = index),
			ChoiceRow(Tab.Video, "ShadowQuality", () => Localization.Shadows,
				() => new List<string> { "Disabled", "Hard only", "Hard and soft" },
				settings => settings.ShadowIndex,
				(settings, index) => settings.ShadowIndex = index),
			ChoiceRow(Tab.Video, "Antialiasing", () => Localization.AntiAliasing,
				() => new List<string> { "None", "FXAA", "SMAA", "TAA" },
				settings => settings.AntialiasingIndex,
				(settings, index) => settings.AntialiasingIndex = index),
			HeaderRow(Tab.Video, () => Localization.AdvancedVideoSettings),
			ToggleRow(Tab.Video, "VolumetricLighting", () => Localization.VolumetricLighting,
				settings => settings.VolumetricLights,
				(settings, value) => settings.VolumetricLights = value),
			ToggleRow(Tab.Video, "AmbientOcclusion", () => Localization.AmbientOcclusion,
				settings => settings.AmbientOcclusion,
				(settings, value) => settings.AmbientOcclusion = value),
			ToggleRow(Tab.Video, "MotionBlur", () => Localization.MotionBlur,
				settings => settings.MotionBlur,
				(settings, value) => settings.MotionBlur = value),
			ToggleRow(Tab.Video, "EyeAdaptation", () => Localization.EyeAdaptation,
				settings => settings.EyeAdaptation,
				(settings, value) => settings.EyeAdaptation = value),
			ToggleRow(Tab.Video, "Bloom", () => Localization.Bloom,
				settings => settings.Bloom,
				(settings, value) => settings.Bloom = value),
			ToggleRow(Tab.Video, "ChromaticAberration", () => Localization.ChromaticAberration,
				settings => settings.ChromaticAberration,
				(settings, value) => settings.ChromaticAberration = value),

			HeaderRow(Tab.Audio, () => Localization.BasicAudioSettings),
			SliderRow(Tab.Audio, "MasterVolume", () => Localization.MasterVolume, 1f, 100f,
				settings => settings.MasterVolume,
				(settings, value) => settings.MasterVolume = value),
			SliderRow(Tab.Audio, "AmbienceVolume", () => Localization.AmbienceVolume, 1f, 100f,
				settings => settings.AmbienceVolume,
				(settings, value) => settings.AmbienceVolume = value),
			SliderRow(Tab.Audio, "VoiceVolume", () => Localization.VoiceVolume, 1f, 100f,
				settings => settings.VoiceVolume,
				(settings, value) => settings.VoiceVolume = value)
		};

		/// <summary>
		///		Wires the tab, apply and exit buttons. Call once when the screen's document is loaded.
		/// </summary>
		public static void Initialise(VisualElement settingsScreen)
		{
			foreach (Tab tab in Enum.GetValues(typeof(Tab)))
			{
				settingsScreen.Q<Button>(tab.ToString()).clicked += () => ShowTab(settingsScreen, tab);
			}

			settingsScreen.Q<Button>("ApplySettingsButton").clicked += () => ApplySettingsFromScreen(settingsScreen);
			settingsScreen.Q<Button>("ExitSettingsButton").clicked += () => Close(settingsScreen);
			settingsScreen.visible = false;
		}

		public static void Open(VisualElement settingsScreen, SettingsData settings)
		{
			foreach (Tab tab in Enum.GetValues(typeof(Tab)))
			{
				TabContent(settingsScreen, tab).Clear();
			}

			foreach (Row row in Rows)
			{
				VisualElement tabContent = TabContent(settingsScreen, row.Tab);
				if (row.Kind == RowKind.Header)
				{
					var header = new Label(UppercaseOutsideRichTextTags(row.Label()));
					header.AddToClassList("main-menu-header");
					header.AddToClassList("settings-header");
					tabContent.Add(header);
					continue;
				}

				var rowElement = new VisualElement();
				rowElement.AddToClassList("setting-element");
				var label = new Label(UppercaseOutsideRichTextTags(row.Label()));
				label.AddToClassList("settings-element-label");
				rowElement.Add(label);

				VisualElement control;
				switch (row.Kind)
				{
					case RowKind.Toggle:
						control = new Toggle { value = (bool)row.GetValue(settings) };
						break;
					case RowKind.Slider:
						control = new Slider(row.SliderMinimum, row.SliderMaximum) { value = (float)row.GetValue(settings) };
						break;
					case RowKind.Choice:
						control = new DropdownField(row.Choices(), (int)row.GetValue(settings));
						break;
					case RowKind.KeyBinding:
						InputAction action = ControlsSubsystem.InputActions.FindAction(row.BindingAction.ToString(), true);
						int bindingIndex = FindBindingIndex(action, row.BindingCompositePart);
						var bindingButton = new HellionButton { text = action.GetBindingDisplayString(bindingIndex) };
						bindingButton.clicked += () =>
							StartListeningForKey(settingsScreen, bindingButton, action, bindingIndex, row.Label());
						control = bindingButton;
						break;
					case RowKind.ResetKeyBindings:
						var resetButton = new HellionButton { text = Localization.Default.ToUpper() };
						resetButton.clicked += () => GlobalGUI.ShowConfirmMessageBox(Localization.ResetControls,
							Localization.ResetControlsMessage, Localization.Yes, Localization.No,
							() => ResetKeyBindingsOnScreen(settingsScreen));
						control = resetButton;
						break;
					default:
						throw new ArgumentOutOfRangeException(nameof(row.Kind), row.Kind, "Settings row has no control.");
				}

				control.name = row.ControlName;
				control.AddToClassList("settings-element-control");
				rowElement.Add(control);
				tabContent.Add(rowElement);
			}

			ShowTab(settingsScreen, Tab.Game);
			settingsScreen.visible = true;
		}

		/// <summary>
		///		Closes the screen, asking whether to apply first if it has unapplied changes.
		/// </summary>
		public static void Close(VisualElement settingsScreen)
		{
			bool isListeningForKey = settingsScreen.Q(className: ListeningForKeyClass) != null;
			if (!settingsScreen.visible || isListeningForKey)
			{
				return;
			}

			bool screenHasUnappliedChanges = JsonSerialiser.Serialize(ReadSettingsFromScreen(settingsScreen)) !=
				JsonSerialiser.Serialize(Settings.SettingsData);
			if (!screenHasUnappliedChanges)
			{
				settingsScreen.visible = false;
				return;
			}

			GlobalGUI.ShowConfirmMessageBox(Localization.SaveGameSettings, Localization.AreYouSureYouWantToSave,
				Localization.Yes, Localization.No,
				() =>
				{
					ApplySettingsFromScreen(settingsScreen);
					settingsScreen.visible = false;
				},
				() =>
				{
					// Key bindings are edited live on the input actions, so discarding has to restore them.
					Settings.ApplySettings(Settings.SettingsData);
					settingsScreen.visible = false;
				});
		}

		private static void ApplySettingsFromScreen(VisualElement settingsScreen)
		{
			SettingsData settingsFromScreen = ReadSettingsFromScreen(settingsScreen);
			bool languageChanged = settingsFromScreen.LanguageCode != Settings.SettingsData.LanguageCode;

			Settings.SettingsData = settingsFromScreen;
			Settings.ApplySettings(settingsFromScreen);
			Settings.SaveSettings();

			if (languageChanged)
			{
				Localization.LoadLanguage(settingsFromScreen.LanguageCode);
				if (SceneManager.GetActiveScene().buildIndex == MainMenuSceneIndex)
				{
					SceneManager.LoadScene(MainMenuSceneIndex);
				}

				Open(settingsScreen, settingsFromScreen);
			}
		}

		private static SettingsData ReadSettingsFromScreen(VisualElement settingsScreen)
		{
			SettingsData settingsFromScreen =
				JsonSerialiser.Deserialize<SettingsData>(JsonSerialiser.Serialize(Settings.SettingsData));

			foreach (Row row in Rows)
			{
				switch (row.Kind)
				{
					case RowKind.Toggle:
						row.SetValue(settingsFromScreen, settingsScreen.Q<Toggle>(row.ControlName).value);
						break;
					case RowKind.Slider:
						row.SetValue(settingsFromScreen, settingsScreen.Q<Slider>(row.ControlName).value);
						break;
					case RowKind.Choice:
						row.SetValue(settingsFromScreen, settingsScreen.Q<DropdownField>(row.ControlName).index);
						break;
				}
			}

			bool anyBindingIsOverridden = ControlsSubsystem.InputActions.bindings.Any(binding => binding.hasOverrides);
			settingsFromScreen.BindingOverridesJson = anyBindingIsOverridden
				? ControlsSubsystem.InputActions.SaveBindingOverridesAsJson()
				: string.Empty;

			return settingsFromScreen;
		}

		private static void ResetKeyBindingsOnScreen(VisualElement settingsScreen)
		{
			ControlsSubsystem.InputActions.RemoveAllBindingOverrides();
			foreach (Row row in Rows.Where(row => row.Kind == RowKind.KeyBinding))
			{
				InputAction action = ControlsSubsystem.InputActions.FindAction(row.BindingAction.ToString(), true);
				settingsScreen.Q<Button>(row.ControlName).text =
					action.GetBindingDisplayString(FindBindingIndex(action, row.BindingCompositePart));
			}
		}

		private static void StartListeningForKey(VisualElement settingsScreen, Button bindingButton, InputAction action,
			int bindingIndex, string bindingLabel)
		{
			string overridePathBeforeListening = action.bindings[bindingIndex].overridePath;
			bool actionWasEnabled = action.enabled;
			action.Disable();
			bindingButton.text = "...";
			bindingButton.AddToClassList(ListeningForKeyClass);

			void StopListening(InputActionRebindingExtensions.RebindingOperation operation)
			{
				operation.Dispose();
				if (actionWasEnabled)
				{
					action.Enable();
				}

				bindingButton.text = action.GetBindingDisplayString(bindingIndex);

				// The escape press that cancels listening must not also close the screen.
				bindingButton.schedule.Execute(() => bindingButton.RemoveFromClassList(ListeningForKeyClass)).StartingIn(100);
			}

			action.PerformInteractiveRebinding(bindingIndex)
				.WithExpectedControlType("Button")
				.WithControlsHavingToMatchPath("<Keyboard>")
				.WithControlsHavingToMatchPath("<Mouse>")
				.WithControlsExcluding("<Keyboard>/anyKey")
				.WithCancelingThrough("<Keyboard>/escape")
				.OnCancel(StopListening)
				.OnComplete(operation =>
				{
					StopListening(operation);
					WarnIfKeyIsAlreadyBound(settingsScreen, bindingButton, action, bindingIndex, overridePathBeforeListening);
				})
				.Start();
		}

		private static void WarnIfKeyIsAlreadyBound(VisualElement settingsScreen, Button bindingButton, InputAction reboundAction,
			int reboundBindingIndex, string overridePathBeforeListening)
		{
			string newKeyPath = reboundAction.bindings[reboundBindingIndex].effectivePath;
			foreach (Row row in Rows.Where(row => row.Kind == RowKind.KeyBinding))
			{
				InputAction otherAction = ControlsSubsystem.InputActions.FindAction(row.BindingAction.ToString(), true);
				int otherBindingIndex = FindBindingIndex(otherAction, row.BindingCompositePart);
				bool isTheReboundBinding = otherAction == reboundAction && otherBindingIndex == reboundBindingIndex;
				if (isTheReboundBinding || otherAction.bindings[otherBindingIndex].effectivePath != newKeyPath)
				{
					continue;
				}

				Row conflictingRow = row;
				GlobalGUI.ShowConfirmMessageBox(Localization.Controls,
					string.Format(Localization.DuplicateControlMessage, conflictingRow.Label()), Localization.Yes,
					Localization.No,
					() =>
					{
						otherAction.ApplyBindingOverride(otherBindingIndex, string.Empty);
						settingsScreen.Q<Button>(conflictingRow.ControlName).text =
							otherAction.GetBindingDisplayString(otherBindingIndex);
					},
					() =>
					{
						if (string.IsNullOrEmpty(overridePathBeforeListening))
						{
							reboundAction.RemoveBindingOverride(reboundBindingIndex);
						}
						else
						{
							reboundAction.ApplyBindingOverride(reboundBindingIndex, overridePathBeforeListening);
						}

						bindingButton.text = reboundAction.GetBindingDisplayString(reboundBindingIndex);
					});
				return;
			}
		}

		private static int FindBindingIndex(InputAction action, string compositePart)
		{
			for (int bindingIndex = 0; bindingIndex < action.bindings.Count; bindingIndex++)
			{
				InputBinding binding = action.bindings[bindingIndex];
				bool isWantedBinding = compositePart == null
					? !binding.isComposite && !binding.isPartOfComposite
					: binding.isPartOfComposite && binding.name == compositePart;
				if (isWantedBinding)
				{
					return bindingIndex;
				}
			}

			throw new InvalidOperationException(
				$"Action {action.name} has no {compositePart ?? "single"} binding to show in the settings screen.");
		}

		private static string UppercaseOutsideRichTextTags(string text)
		{
			return Regex.Replace(text, @"(?<=^|>)[^<]+", textOutsideTags => textOutsideTags.Value.ToUpper());
		}

		private static void ShowTab(VisualElement settingsScreen, Tab tabToShow)
		{
			foreach (Tab tab in Enum.GetValues(typeof(Tab)))
			{
				TabContent(settingsScreen, tab).style.display = tab == tabToShow ? DisplayStyle.Flex : DisplayStyle.None;
			}
		}

		private static ScrollView TabContent(VisualElement settingsScreen, Tab tab)
		{
			return settingsScreen.Q<ScrollView>(tab + "Settings") ??
				throw new InvalidOperationException($"The settings screen has no ScrollView named {tab}Settings.");
		}

		private static Row HeaderRow(Tab tab, Func<string> label)
		{
			return new Row { Tab = tab, Kind = RowKind.Header, Label = label };
		}

		private static Row ToggleRow(Tab tab, string controlName, Func<string> label, Func<SettingsData, bool> getValue,
			Action<SettingsData, bool> setValue)
		{
			return new Row
			{
				Tab = tab, Kind = RowKind.Toggle, ControlName = controlName, Label = label,
				GetValue = settings => getValue(settings), SetValue = (settings, value) => setValue(settings, (bool)value)
			};
		}

		private static Row SliderRow(Tab tab, string controlName, Func<string> label, float minimum, float maximum,
			Func<SettingsData, float> getValue, Action<SettingsData, float> setValue)
		{
			return new Row
			{
				Tab = tab, Kind = RowKind.Slider, ControlName = controlName, Label = label,
				SliderMinimum = minimum, SliderMaximum = maximum,
				GetValue = settings => getValue(settings), SetValue = (settings, value) => setValue(settings, (float)value)
			};
		}

		private static Row ChoiceRow(Tab tab, string controlName, Func<string> label, Func<List<string>> choices,
			Func<SettingsData, int> getIndex, Action<SettingsData, int> setIndex)
		{
			return new Row
			{
				Tab = tab, Kind = RowKind.Choice, ControlName = controlName, Label = label, Choices = choices,
				GetValue = settings => getIndex(settings), SetValue = (settings, index) => setIndex(settings, (int)index)
			};
		}

		private static Row KeyBindingRow(ConfigAction action, string compositePart, Func<string> label)
		{
			return new Row
			{
				Tab = Tab.Controls, Kind = RowKind.KeyBinding, ControlName = $"{action}{compositePart}KeyBinding",
				Label = label, BindingAction = action, BindingCompositePart = compositePart
			};
		}
	}
}
