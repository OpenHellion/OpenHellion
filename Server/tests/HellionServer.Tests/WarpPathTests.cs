// WarpPathTests.cs
//
// Copyright (C) 2026, OpenHellion contributors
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
// along with this program. If not, see <https://www.gnu.org/licenses/>.

using OpenHellion.Math;

namespace HellionServer.Tests;

public class WarpPathTests
{
	private static readonly WarpPath Path = new(new OrbitParameters(), new Vector3D(100.0, 0.0, 0.0), new Vector3D(100.0, 0.0, 8000.0), 50.0, 90.0);

	[TestCase(0.0, 0.0)]
	[TestCase(50.0, 0.0)]
	[TestCase(60.0, 1000.0)]
	[TestCase(70.0, 4000.0)]
	[TestCase(80.0, 7000.0)]
	[TestCase(90.0, 8000.0)]
	[TestCase(500.0, 8000.0)]
	public void AcceleratesToTheMiddleThenBrakes(double solarSystemTime, double expectedDistance)
	{
		Vector3D position = Path.GetPositionRelativeToReferenceBody(solarSystemTime);

		Assert.That((position - new Vector3D(100.0, 0.0, expectedDistance)).Magnitude, Is.LessThan(1e-9));
	}
}
