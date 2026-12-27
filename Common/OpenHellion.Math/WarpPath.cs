// WarpPath.cs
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

namespace OpenHellion.Math
{
	public readonly struct WarpPath
	{
		public readonly OrbitParameters ReferenceBody;

		public readonly Vector3D StartPosition;

		public readonly Vector3D EndPosition;

		public readonly double StartTime;

		public readonly double EndTime;

		public WarpPath(OrbitParameters referenceBody, Vector3D startPosition, Vector3D endPosition, double startTime, double endTime)
		{
			ReferenceBody = referenceBody;
			StartPosition = startPosition;
			EndPosition = endPosition;
			StartTime = startTime;
			EndTime = endTime;
		}

		public double GetTravelledFraction(double solarSystemTime)
		{
			double elapsedFraction = MathHelper.Clamp((solarSystemTime - StartTime) / (EndTime - StartTime), 0.0, 1.0);
			double remainingFraction = 1.0 - elapsedFraction;
			return elapsedFraction < 0.5
				? 2.0 * elapsedFraction * elapsedFraction
				: 1.0 - 2.0 * remainingFraction * remainingFraction;
		}

		public Vector3D GetPositionRelativeToReferenceBody(double solarSystemTime)
		{
			return Vector3D.Lerp(StartPosition, EndPosition, GetTravelledFraction(solarSystemTime));
		}
	}
}
