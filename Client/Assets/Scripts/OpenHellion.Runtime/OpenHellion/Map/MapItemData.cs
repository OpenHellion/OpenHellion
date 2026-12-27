// MapItemData.cs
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

using OpenHellion.Math;
using ZeroGravity.Objects;
using ZeroGravity;
using OpenHellion.Network.Messages;

namespace OpenHellion.Map
{
	/// <summary>
	/// 	Client-side map model for a single vessel or asteroid, built from a <see cref="KnownVesselsMessage.KnownVessel"/>
	/// 	snapshot sent by the server.
	/// </summary>
	public class MapItemData : IMapMainObject
	{
		public long Guid { get; private set; }

		public SpaceObjectType Type { get; private set; }

		public string Name { get; private set; }

		public string Registration { get; private set; }

		public long SpawnRuleId { get; private set; }

		public double Signature { get; private set; }

		public bool IsTracked { get; private set; }

		public bool IsAlwaysVisible { get; private set; }

		public bool IsDistressSignalActive { get; private set; }

		public OrbitParameters Orbit { get; private set; }

		private WarpPath _warpPath;

		private SolarSystem _solarSystem;

		public CelestialBody ParentCelesitalBody { get; private set; }

		public double Radius => 30.0;

		public Vector3D Position => Orbit != null
			? Orbit.Position
			: _warpPath.ReferenceBody.Position + _warpPath.GetPositionRelativeToReferenceBody(_solarSystem.CurrentTime);

		public string Description => string.IsNullOrEmpty(Registration) ? Type.ToString() : Registration;

		public RadarVisibilityType RadarVisibilityType
		{
			get
			{
				if (IsAlwaysVisible)
				{
					return RadarVisibilityType.AlwaysVisible;
				}

				if (IsDistressSignalActive)
				{
					return RadarVisibilityType.Distress;
				}

				return IsTracked ? RadarVisibilityType.Visible : RadarVisibilityType.Unknown;
			}
		}

		/// <summary>
		/// 	Refreshes this item from a fresh server snapshot, reusing the existing orbit so it keeps
		/// 	ticking and the map object keeps its identity between refreshes.
		/// </summary>
		public void UpdateFrom(World world, KnownVesselsMessage.KnownVessel data)
		{
			Guid = data.Guid;
			Type = data.Type;
			Name = !string.IsNullOrEmpty(data.Name) ? data.Name
				: !string.IsNullOrEmpty(data.Registration) ? data.Registration
				: Localization.UnknownObject;
			Registration = data.Registration;
			SpawnRuleId = data.SpawnRuleId;
			Signature = data.Signature;
			IsTracked = data.IsTracked;
			IsAlwaysVisible = data.IsAlwaysVisible;
			IsDistressSignalActive = data.IsDistressSignalActive;
			_solarSystem = world.SolarSystem;
			ParentCelesitalBody = world.SolarSystem.FindCelestialBody(data.Orbit.ParentGUID);
			if (data.Warp is { } warp)
			{
				Orbit = null;
				_warpPath = new WarpPath(world.SolarSystem.FindCelestialBody(warp.ReferenceBodyGuid).Orbit,
					warp.StartPosition.ToVector3D(), warp.EndPosition.ToVector3D(), warp.StartTime, warp.EndTime);
			}
			else
			{
				Orbit ??= new OrbitParameters();
				data.Orbit.InitialiseOrbit(Orbit, ParentCelesitalBody.Orbit, world.SolarSystem.CurrentTime);
			}
		}
	}
}
