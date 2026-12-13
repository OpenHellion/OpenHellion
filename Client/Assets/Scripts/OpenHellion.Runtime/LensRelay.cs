// LensRelay.cs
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

using OpenHellion.Graphics;
using UnityEngine;

/// <summary>
/// 	Draws the enabled <see cref="Lens"/> (a warp's black hole) over the space background.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class LensRelay : CameraImageEffect
{
	public override Material GetMaterial()
	{
		Lens lens = Lens.Active;
		return lens != null && lens.isActiveAndEnabled ? lens.GetMaterial() : null;
	}
}
