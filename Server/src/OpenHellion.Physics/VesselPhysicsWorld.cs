// VesselPhysicsWorld.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using Jitter2;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;
using OpenHellion.Data;
using OpenHellion.Math;

namespace OpenHellion.Physics;

public sealed class VesselPhysicsWorld : IBroadPhaseFilter
{
	public readonly record struct Contact(long VesselGuidA, long VesselGuidB, double NormalImpulse, Vector3D RelativeVelocity);

	public readonly record struct CollidedVesselMotion(long VesselGuid, Vector3D Velocity, Vector3D AngularVelocity);

	private const double StepSeconds = 1.0 / 60.0;

	private const double RestitutionOfVesselPair = 0.85 * 0.85;

	private const double FrictionOfVesselPair = 0.7 * 0.7;

	private readonly World _world = new() { Gravity = JVector.Zero, AllowDeactivation = false };

	private readonly Dictionary<long, RigidBody> _bodiesByVesselGuid = [];

	private readonly HashSet<RigidBody> _bodiesWithoutContactResponse = [];

	public VesselPhysicsWorld()
	{
		_world.BroadPhaseFilter = this;
	}

	public bool Contains(long vesselGuid)
	{
		return _bodiesByVesselGuid.ContainsKey(vesselGuid);
	}

	public void Add(long vesselGuid, double mass, ReadOnlySpan<(ServerCollisionData Colliders, Vector3D Position, QuaternionD Rotation)> parts)
	{
		if (_bodiesByVesselGuid.ContainsKey(vesselGuid))
		{
			throw new InvalidOperationException($"Vessel {vesselGuid} already has a physics body.");
		}

		List<RigidBodyShape> shapes = [];
		JVector boundsMin = new(double.MaxValue, double.MaxValue, double.MaxValue);
		JVector boundsMax = new(double.MinValue, double.MinValue, double.MinValue);
		foreach ((ServerCollisionData colliders, Vector3D partPosition, QuaternionD partRotation) in parts)
		{
			List<Vector3D[]> partSpaceHulls = [];
			foreach (BoxColliderData box in colliders.BoxColliders)
			{
				partSpaceHulls.Add([.. Enumerable.Range(0, 8).Select(corner => new Vector3D(
					box.Center[0] + ((corner & 1) == 0 ? -0.5 : 0.5) * box.Size[0],
					box.Center[1] + ((corner & 2) == 0 ? -0.5 : 0.5) * box.Size[1],
					box.Center[2] + ((corner & 4) == 0 ? -0.5 : 0.5) * box.Size[2]))]);
			}
			foreach (ConvexColliderData convex in colliders.ConvexColliders)
			{
				partSpaceHulls.Add([.. Enumerable.Range(0, convex.Vertices.Length / 3).Select(vertex =>
					new Vector3D(convex.Vertices[vertex * 3], convex.Vertices[vertex * 3 + 1], convex.Vertices[vertex * 3 + 2]))]);
			}

			foreach (Vector3D[] partSpaceHull in partSpaceHulls)
			{
				JVector[] bodySpacePoints = [.. partSpaceHull.Select(point => ToJitter(partPosition + partRotation * point))];
				foreach (JVector point in bodySpacePoints)
				{
					boundsMin = JVector.Min(boundsMin, point);
					boundsMax = JVector.Max(boundsMax, point);
				}
				shapes.Add(new PointCloudShape(bodySpacePoints));
			}
		}

		JVector extents = shapes.Count == 0 ? JVector.One : boundsMax - boundsMin;
		RigidBody body = _world.CreateRigidBody();
		body.AddShapes(shapes, MassInertiaUpdateMode.Preserve);
		body.SetMassInertia(JSymmetricMatrix.CreateScale(
			mass / 12.0 * (extents.Y * extents.Y + extents.Z * extents.Z),
			mass / 12.0 * (extents.X * extents.X + extents.Z * extents.Z),
			mass / 12.0 * (extents.X * extents.X + extents.Y * extents.Y)), mass);
		body.Damping = (0.0, 0.0);
		body.Restitution = RestitutionOfVesselPair;
		body.Friction = FrictionOfVesselPair;
		body.Tag = vesselGuid;
		_bodiesByVesselGuid.Add(vesselGuid, body);
	}

	public bool Remove(long vesselGuid)
	{
		if (!_bodiesByVesselGuid.Remove(vesselGuid, out RigidBody body))
		{
			return false;
		}

		_bodiesWithoutContactResponse.Remove(body);
		_world.Remove(body);
		return true;
	}

	public void SetMotion(long vesselGuid, Vector3D position, QuaternionD rotation, Vector3D velocity, Vector3D angularVelocity)
	{
		if (!_bodiesByVesselGuid.TryGetValue(vesselGuid, out RigidBody body))
		{
			return;
		}

		body.Position = ToJitter(position);
		body.Orientation = new JQuaternion(rotation.X, rotation.Y, rotation.Z, rotation.W);
		body.Velocity = ToJitter(velocity);
		body.AngularVelocity = ToJitter(angularVelocity);
	}

	public void SetContactResponse(long vesselGuid, bool enabled)
	{
		if (!_bodiesByVesselGuid.TryGetValue(vesselGuid, out RigidBody body))
		{
			return;
		}

		if (enabled)
		{
			_bodiesWithoutContactResponse.Remove(body);
			return;
		}

		_bodiesWithoutContactResponse.Add(body);
		foreach (Arbiter arbiter in body.Contacts.ToArray())
		{
			_world.Remove(arbiter);
		}
	}

	public (List<Contact> Contacts, List<CollidedVesselMotion> CollidedVesselMotions) Step()
	{
		List<Contact> contacts = [];
		HashSet<RigidBody> collidedBodies = [];
		void CollectSolvedContacts(TimeStep substep)
		{
			foreach (RigidBody body in _bodiesByVesselGuid.Values)
			{
				foreach (Arbiter arbiter in body.Contacts)
				{
					if (arbiter.Body1 != body)
					{
						continue;
					}

					ref ContactData data = ref arbiter.Handle.Data;
					ReadOnlySpan<ContactData.Contact> points = [data.Contact0, data.Contact1, data.Contact2, data.Contact3];
					for (int point = 0; point < points.Length; point++)
					{
						if ((data.UsageMask & (ContactData.MaskContact0 << point)) != 0 && points[point].Impulse > 0.0)
						{
							contacts.Add(new Contact((long)arbiter.Body1.Tag, (long)arbiter.Body2.Tag, points[point].Impulse,
								ToVector3D(arbiter.Body1.Velocity - arbiter.Body2.Velocity)));
							collidedBodies.Add(arbiter.Body1);
							collidedBodies.Add(arbiter.Body2);
						}
					}
				}
			}
		}

		_world.PostSubStep += CollectSolvedContacts;
		_world.Step(StepSeconds, multiThread: false);
		_world.PostSubStep -= CollectSolvedContacts;

		List<CollidedVesselMotion> collidedVesselMotions = [];
		foreach (RigidBody body in collidedBodies)
		{
			collidedVesselMotions.Add(new CollidedVesselMotion((long)body.Tag, ToVector3D(body.Velocity), ToVector3D(body.AngularVelocity)));
		}
		return (contacts, collidedVesselMotions);
	}

	public bool Filter(IDynamicTreeProxy proxyA, IDynamicTreeProxy proxyB)
	{
		return !_bodiesWithoutContactResponse.Contains(((RigidBodyShape)proxyA).RigidBody) && !_bodiesWithoutContactResponse.Contains(((RigidBodyShape)proxyB).RigidBody);
	}

	private static JVector ToJitter(Vector3D vector)
	{
		return new JVector(vector.X, vector.Y, vector.Z);
	}

	private static Vector3D ToVector3D(JVector vector)
	{
		return new Vector3D(vector.X, vector.Y, vector.Z);
	}
}
