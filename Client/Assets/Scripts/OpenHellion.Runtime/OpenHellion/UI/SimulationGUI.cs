// SimulationGUI.cs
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
using ZeroGravity;
using ZeroGravity.Objects;
using ZeroGravity.UI;

namespace OpenHellion.UI
{
	public class SimulationGUI : MonoBehaviour
	{
		public enum Menu
		{
			None,
			Pause,
			PlayerOverview
		}

		[SerializeField] private PauseMenu _pauseMenu;

		public PlayerOverview PlayerOverview;

		public Menu CurrentMenu { get; private set; }

		public void SwitchMenu(Menu menuToOpen)
		{
			if (menuToOpen == CurrentMenu)
			{
				return;
			}

			CurrentMenu = menuToOpen;

			_pauseMenu.gameObject.SetActive(menuToOpen == Menu.Pause);
			_pauseMenu.MainMenu(menuToOpen == Menu.Pause);
			PlayerOverview.gameObject.SetActive(menuToOpen == Menu.PlayerOverview);
			if (menuToOpen != Menu.PlayerOverview)
			{
				PlayerOverview.Inventory.LootingTarget = null;
			}

			bool isAnyMenuOpen = menuToOpen != Menu.None;
			Globals.ToggleCursor(isAnyMenuOpen);
			MyPlayer.Instance.FpsController.ToggleCameraController(!isAnyMenuOpen);
			MyPlayer.Instance.FpsController.ToggleCameraMovement(!isAnyMenuOpen);
			MyPlayer.Instance.FpsController.ToggleMovement(!isAnyMenuOpen);
			if (isAnyMenuOpen)
			{
				if (!MyPlayer.Instance.FpsController.IsZeroG && !MyPlayer.Instance.FpsController.IsJump)
				{
					MyPlayer.Instance.FpsController.ResetVelocity();
				}

				if (MyPlayer.Instance.CurrentActiveItem != null)
				{
					MyPlayer.Instance.CurrentActiveItem.PrimaryReleased();
				}
			}
		}
	}
}
