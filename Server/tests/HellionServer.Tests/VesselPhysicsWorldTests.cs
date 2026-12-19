// VesselPhysicsWorldTests.cs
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
using OpenHellion.Physics;

namespace HellionServer.Tests;

public class VesselPhysicsWorldTests
{
	private static readonly Vector3D SolarSystemScalePosition = new Vector3D(1.5e11, -2.0e10, 3.0e9);

	private static readonly ServerCollisionData TenMetreCube = new ServerCollisionData
	{
		BoxColliders = [new BoxColliderData { Center = [0f, 0f, 0f], Size = [10f, 10f, 10f] }],
		ConvexColliders = []
	};

	[Test]
	public void OverlappingVesselsFarFromOriginBounceApartAndReportImpulse()
	{
		VesselPhysicsWorld world = new VesselPhysicsWorld();
		world.Add(1, 1000.0, [(TenMetreCube, Vector3D.Zero, QuaternionD.Identity)]);
		world.Add(2, 1000.0, [(TenMetreCube, Vector3D.Zero, QuaternionD.Identity)]);
		world.SetMotion(1, SolarSystemScalePosition - new Vector3D(4.95, 0.0, 0.0), QuaternionD.Identity, new Vector3D(5.0, 0.0, 0.0), Vector3D.Zero);
		world.SetMotion(2, SolarSystemScalePosition + new Vector3D(4.95, 0.0, 0.0), QuaternionD.Identity, new Vector3D(-5.0, 0.0, 0.0), Vector3D.Zero);

		(List<VesselPhysicsWorld.Contact> contacts, List<VesselPhysicsWorld.CollidedVesselMotion> collidedVesselMotions) = world.Step();

		Assert.Multiple(() =>
		{
			Assert.That(collidedVesselMotions, Has.Count.EqualTo(2));
			Assert.That(collidedVesselMotions.Single(motion => motion.VesselGuid == 1).Velocity.X, Is.EqualTo(-0.85 * 0.85 * 5.0).Within(1e-6));
			Assert.That(collidedVesselMotions.Single(motion => motion.VesselGuid == 2).Velocity.X, Is.EqualTo(0.85 * 0.85 * 5.0).Within(1e-6));
			Assert.That(contacts.Sum(contact => contact.NormalImpulse), Is.EqualTo(1000.0 * (5.0 + 0.85 * 0.85 * 5.0)).Within(1e-3));
		});
	}

	[Test]
	public void VesselWithoutContactResponsePassesThrough()
	{
		VesselPhysicsWorld world = new VesselPhysicsWorld();
		world.Add(1, 1000.0, [(TenMetreCube, Vector3D.Zero, QuaternionD.Identity)]);
		world.Add(2, 1000.0, [(TenMetreCube, Vector3D.Zero, QuaternionD.Identity)]);
		world.SetMotion(1, SolarSystemScalePosition - new Vector3D(4.95, 0.0, 0.0), QuaternionD.Identity, new Vector3D(5.0, 0.0, 0.0), Vector3D.Zero);
		world.SetMotion(2, SolarSystemScalePosition + new Vector3D(4.95, 0.0, 0.0), QuaternionD.Identity, new Vector3D(-5.0, 0.0, 0.0), Vector3D.Zero);
		world.SetContactResponse(1, false);

		(List<VesselPhysicsWorld.Contact> contacts, List<VesselPhysicsWorld.CollidedVesselMotion> collidedVesselMotions) = world.Step();

		Assert.Multiple(() =>
		{
			Assert.That(contacts, Is.Empty);
			Assert.That(collidedVesselMotions, Is.Empty);
		});
	}

	[Test]
	public void EveryCollisionFileBuildsABody()
	{
		VesselPhysicsWorld world = new VesselPhysicsWorld();
		string[] collisionFiles = Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Data", "Collision"), "*.json");
		for (int file = 0; file < collisionFiles.Length; file++)
		{
			ServerCollisionData colliders = JsonSerialiser.Load<ServerCollisionData>(collisionFiles[file]);
			Assert.That(colliders.BoxColliders, Is.Not.Null, collisionFiles[file]);
			Assert.That(colliders.ConvexColliders, Is.Not.Null, collisionFiles[file]);
			world.Add(file + 1, 1000.0, [(colliders, Vector3D.Zero, QuaternionD.Identity)]);
		}

		Assert.That(collisionFiles, Is.Not.Empty);
	}
}
