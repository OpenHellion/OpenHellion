// StaticDataVectorTests.cs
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

using OpenHellion.Data;
using OpenHellion.Data.Utility;
using OpenHellion.Math;

namespace HellionServer.Tests;

public class StaticDataVectorTests
{
	private static readonly string DataDirectory = Path.Combine(AppContext.BaseDirectory, "Data");

	[Test]
	public void StructureVectorsAreWellFormed()
	{
		List<StructureSceneData> structures = JsonSerialiser.Load<List<StructureSceneData>>(Path.Combine(DataDirectory, "Structures.json"));
		Assert.That(structures, Is.Not.Empty);
		Assert.Multiple(() =>
		{
			foreach (StructureSceneData structure in structures)
			{
				foreach (DoorData door in structure.Doors ?? [])
				{
					Assert.DoesNotThrow(() => door.PositionRelativeToDockingPort.ToVector3D(), $"{structure.GameName} door {door.InSceneID}");
				}
				foreach (SceneDockingPortData dockingPort in structure.DockingPorts ?? [])
				{
					Assert.DoesNotThrow(() => dockingPort.Position.ToVector3D(), $"{structure.GameName} docking port {dockingPort.InSceneID} position");
					Assert.DoesNotThrow(() => dockingPort.Rotation.ToQuaternionD(), $"{structure.GameName} docking port {dockingPort.InSceneID} rotation");
					foreach (SceneDockingPortExecutorMerge mergeExecutor in dockingPort.MergeExecutors)
					{
						Assert.DoesNotThrow(() => mergeExecutor.Position.ToVector3D(), $"{structure.GameName} docking port {dockingPort.InSceneID} merge executor {mergeExecutor.InSceneID}");
					}
				}
				foreach (SpawnPointData spawnPoint in structure.SpawnPoints ?? [])
				{
					Assert.DoesNotThrow(() => spawnPoint.Position.ToVector3D(), $"{structure.GameName} spawn point {spawnPoint.InSceneID} position");
					Assert.DoesNotThrow(() => spawnPoint.Rotation.ToQuaternionD(), $"{structure.GameName} spawn point {spawnPoint.InSceneID} rotation");
				}
				foreach (DynamicObjectSceneData item in structure.DynamicObjects ?? [])
				{
					Assert.DoesNotThrow(() => item.Position.ToVector3D(), $"{structure.GameName} item {item.ItemID} position");
					Assert.DoesNotThrow(() => item.Forward.ToVector3D(), $"{structure.GameName} item {item.ItemID} forward");
					Assert.DoesNotThrow(() => item.Up.ToVector3D(), $"{structure.GameName} item {item.ItemID} up");
				}
			}
		});
	}

	[Test]
	public void AsteroidMiningPointVectorsAreWellFormed()
	{
		List<CelestialSceneData> asteroids = JsonSerialiser.Load<List<CelestialSceneData>>(Path.Combine(DataDirectory, "Asteroids.json"));
		Assert.That(asteroids, Is.Not.Empty);
		Assert.Multiple(() =>
		{
			foreach (CelestialSceneData asteroid in asteroids)
			{
				foreach (AsteroidMiningPointData miningPoint in asteroid.MiningPoints)
				{
					Assert.DoesNotThrow(() => miningPoint.Position.ToVector3D(), $"{asteroid.GameName} mining point {miningPoint.InSceneID}");
				}
			}
		});
	}

	[Test]
	public void BoxColliderVectorsAreWellFormed()
	{
		string[] collisionFiles = Directory.GetFiles(Path.Combine(DataDirectory, "Collision"), "*.json");
		Assert.That(collisionFiles, Is.Not.Empty);
		Assert.Multiple(() =>
		{
			foreach (string collisionFile in collisionFiles)
			{
				foreach (BoxColliderData box in JsonSerialiser.Load<ServerCollisionData>(collisionFile).BoxColliders)
				{
					Assert.DoesNotThrow(() => box.Center.ToVector3D(), $"{Path.GetFileName(collisionFile)} box centre");
					Assert.DoesNotThrow(() => box.Size.ToVector3D(), $"{Path.GetFileName(collisionFile)} box size");
				}
			}
		});
	}
}
