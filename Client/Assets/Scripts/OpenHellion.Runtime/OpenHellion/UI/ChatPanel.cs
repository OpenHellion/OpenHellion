// ChatPanel.cs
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
using Cysharp.Threading.Tasks;
using OpenHellion.IO;
using OpenHellion.Net;
using OpenHellion.Network.Messages;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZeroGravity;
using ZeroGravity.Objects;
using OpenHellion.Math;

namespace OpenHellion.UI
{
	/// <summary>
	/// 	Server-wide and local text chat (chat witin a radius). Typing /g or /l switches the channel messages are sent to.
	/// </summary>
	public class ChatPanel : MonoBehaviour
	{
		public GameObject InputBox;

		public TMP_InputField MessageInputField;

		public Transform MessageRowParent;

		public GameObject MessageRowTemplate;

		public Scrollbar ScrollbarVertical;

		public GameObject ScrollbarHandle;

		public int KeptMessageCount = 10;

		public float MessageVisibleSeconds = 5f;

		public Color GlobalColor = Color.white;

		public Color LocalColor = new Color(0.05882353f, 0.30980393f, 0.43529412f);

		public Color SystemColor = new Color(0.9254902f, 0.33333334f, 0f);

		[SerializeField] private World _world;

		private readonly List<(GameObject Row, float ArrivalTime)> _messageRows = new List<(GameObject, float)>();

		private ChatMessage.ChatChannel _sendChannel = ChatMessage.ChatChannel.Global;

		private string _lastSentMessageText = string.Empty;

		private void Awake()
		{
			MessageInputField.characterLimit = ChatMessage.MaximumTextLength;
			EventSystem.AddListener<ChatMessage>(ChatMessageListener);
		}

		private void Start()
		{
			if (!Settings.SettingsData.DisableChat)
			{
				AddMessageRow(Localization.System.ToUpper(), Localization.ChatPrivacyNotice, SystemColor);
			}
		}

		private void OnDestroy()
		{
			EventSystem.RemoveListener<ChatMessage>(ChatMessageListener);
		}

		// Late, so that every Update this frame still sees the chat in the state the keys were pressed in.
		private void LateUpdate()
		{
			if (!_world.IsChatOpened)
			{
				if (ControlsSubsystem.GetButtonDown(ControlsSubsystem.ConfigAction.Chat) && !Settings.SettingsData.DisableChat
					&& MyPlayer.Instance != null && MyPlayer.Instance.PlayerReady && !_world.InGameGUI.ConsoleIsUp && !_world.InGameGUI.IsInputFieldIsActive
					&& !_world.InGameGUI.OverlayCanvasIsOn && !ControlsSubsystem.GetButton(ControlsSubsystem.ConfigAction.Drop))
				{
					Open();
				}
			}
			else if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
			{
				string typedText = MessageInputField.text.Trim();
				if (typedText.Equals("/g", StringComparison.OrdinalIgnoreCase) || typedText.Equals("/l", StringComparison.OrdinalIgnoreCase))
				{
					_sendChannel = typedText.Equals("/g", StringComparison.OrdinalIgnoreCase) ? ChatMessage.ChatChannel.Global : ChatMessage.ChatChannel.Local;
					MessageInputField.text = string.Empty;
					ShowSendChannel();
				}
				else if (typedText.Length == 0)
				{
					Close();
				}
				else
				{
					_lastSentMessageText = typedText;
					SendChatMessage(_sendChannel, typedText).Forget();
					Close();
				}
			}
			else if (Keyboard.current.escapeKey.wasPressedThisFrame)
			{
				Close();
			}
			else if (Keyboard.current.upArrowKey.wasPressedThisFrame && _lastSentMessageText.Length > 0)
			{
				MessageInputField.text = _lastSentMessageText;
				MessageInputField.caretPosition = _lastSentMessageText.Length;
			}
			else
			{
				float scrollDelta = Mouse.current.scroll.y.ReadValue();
				if (scrollDelta.IsNotEpsilonZero())
				{
					ScrollbarVertical.value += Mathf.Clamp(scrollDelta, -1f, 1f) * 0.2f;
				}
			}

			if (_world.IsChatOpened && !MessageInputField.isFocused)
			{
				MessageInputField.Select();
				MessageInputField.ActivateInputField();
			}

			foreach ((GameObject row, float arrivalTime) in _messageRows)
			{
				row.SetActive(_world.IsChatOpened || Time.time - arrivalTime < MessageVisibleSeconds);
			}
		}

		private void ChatMessageListener(NetworkData data)
		{
			if (Settings.SettingsData.DisableChat)
			{
				return;
			}

			var message = (ChatMessage)data;
			AddMessageRow(message.SenderName + ":", message.Text, message.Channel == ChatMessage.ChatChannel.Local ? LocalColor : GlobalColor);
		}

		private void AddMessageRow(string senderName, string text, Color textColor)
		{
			GameObject row = Instantiate(MessageRowTemplate, MessageRowParent);
			row.transform.Find("UsernameText").GetComponent<TMP_Text>().text = senderName;
			TMP_Text bodyText = row.transform.Find("BodyText").GetComponent<TMP_Text>();
			bodyText.color = textColor;
			bodyText.text = text;
			row.SetActive(true);

			_messageRows.Add((row, Time.time));
			if (_messageRows.Count > KeptMessageCount)
			{
				Destroy(_messageRows[0].Row);
				_messageRows.RemoveAt(0);
			}
		}

		private async UniTaskVoid SendChatMessage(ChatMessage.ChatChannel channel, string text)
		{
			NetworkData response = await NetworkController.SendReceiveAsync(new ChatMessage
			{
				Channel = channel,
				Text = text
			});
			if (response is { Status: NetworkData.MessageStatus.Failure })
			{
				AddMessageRow(Localization.System.ToUpper(), Localization.ChatRateLimited, SystemColor);
			}
		}

		private void Open()
		{
			_world.IsChatOpened = true;
			_world.InGameGUI.IsInputFieldIsActive = true;
			InputBox.SetActive(true);
			ScrollbarHandle.SetActive(true);
			MessageInputField.text = string.Empty;
			ShowSendChannel();
			ControlsSubsystem.ResetInputAxis();
			Globals.ToggleCursor(true);
			MyPlayer.Instance.FpsController.ToggleCameraController(false);
			MyPlayer.Instance.FpsController.ToggleCameraMovement(false);
			MyPlayer.Instance.FpsController.ToggleMovement(false);
			if (MyPlayer.Instance.CurrentActiveItem != null)
			{
				MyPlayer.Instance.CurrentActiveItem.PrimaryReleased();
			}
		}

		/// <summary>
		/// 	Closes the chat and throws away what was typed.
		/// </summary>
		public void Close()
		{
			_world.IsChatOpened = false;
			_world.InGameGUI.IsInputFieldIsActive = false;
			MessageInputField.text = string.Empty;
			MessageInputField.DeactivateInputField();
			InputBox.SetActive(false);
			ScrollbarHandle.SetActive(false);
			Globals.ToggleCursor(false);
			if (MyPlayer.Instance == null)
			{
				return;
			}

			MyPlayer.Instance.FpsController.ToggleCameraController(true);
			MyPlayer.Instance.FpsController.ToggleCameraMovement(true);
			if (MyPlayer.Instance.LockedToTrigger == null && !MyPlayer.Instance.InLockState
				&& !MyPlayer.Instance.InInteractState && !MyPlayer.Instance.InLerpingState)
			{
				MyPlayer.Instance.FpsController.ToggleMovement(true);
			}
		}

		private void ShowSendChannel()
		{
			MessageInputField.textComponent.color = _sendChannel == ChatMessage.ChatChannel.Local ? LocalColor : GlobalColor;
			((TMP_Text)MessageInputField.placeholder).text = _sendChannel == ChatMessage.ChatChannel.Local ? Localization.ChatGlobalHint : Localization.ChatLocalHint;
		}
	}
}
