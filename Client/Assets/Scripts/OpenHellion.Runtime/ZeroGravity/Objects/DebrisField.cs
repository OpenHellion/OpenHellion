using System;
using OpenHellion;
using OpenHellion.Math;
using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects
{
	public class DebrisField : IMapMainObject
	{
		public DebrisFieldType Type;

		public float FragmentsDensity;

		public float FragmentsVelocity;

		private int steps;

		private int maxSteps = 100;

		private double radiusSq;

		public float ScanningSensitivityMultiplier;

		public float RadarSignatureMultiplier;

		public string Name { get; set; }

		public double Radius { get; set; }

		public OrbitParameters Orbit { get; set; }

		public RadarVisibilityType RadarVisibilityType => RadarVisibilityType.Visible;

		public long Guid { get; set; }

		public CelestialBody ParentCelesitalBody => _world.SolarSystem.FindCelestialBody(Orbit.Parent.Guid);

		public Vector3D Position => Orbit.Position;

		private readonly World _world;

		public DebrisField(World world, DebrisFieldDetails data)
		{
			_world = world;
			Orbit = new OrbitParameters();
			data.Orbit.InitialiseOrbit(Orbit, world.SolarSystem.FindCelestialBody(data.Orbit.ParentGUID).Orbit, world.SolarSystem.CurrentTime);
			Name = data.Name;
			Type = data.Type;
			Radius = data.Radius;
			FragmentsDensity = data.FragmentsDensity;
			FragmentsVelocity = data.FragmentsVelocity;
			ScanningSensitivityMultiplier = data.ScanningSensitivityMultiplier;
			RadarSignatureMultiplier = data.RadarSignatureMultiplier;
			radiusSq = Radius * Radius;
			steps = (int)MathHelper.Clamp(System.Math.Ceiling(Orbit.Circumference / Radius / 2.0), 1.0, maxSteps);
		}

		public bool CheckObject(ArtificialBody ab)
		{
			return CheckObject(ab, out _);
		}

		public bool CheckObject(ArtificialBody ab, out Vector3D orbitVelocity)
		{
			orbitVelocity = Vector3D.Zero;
			Vector3D abWorldPosition = _world.SolarSystemPosition(ab.transform.position);
			if (_world.SolarSystem.GetParentCelestialBody(abWorldPosition) != ParentCelesitalBody)
			{
				return false;
			}

			QuaternionD rotation;
			Vector3D centerPosition;
			Orbit.GetOrbitPlaneData(out rotation, out centerPosition);
			Vector3D vector3D = abWorldPosition - (Orbit.Parent.Position + centerPosition);
			Vector3D vector3D2 = Vector3D.ProjectOnPlane(vector3D, rotation * Vector3D.Up);
			Vector3D vector3D3 = vector3D2.Normalized * Orbit.SemiMajorAxis;
			if ((vector3D3 - vector3D).SqrMagnitude <= radiusSq)
			{
				orbitVelocity = Orbit
					.VelocityAtEccentricAnomaly(
						Vector3D.Angle(rotation * Vector3D.Forward, vector3D2.Normalized) * (System.Math.PI / 180.0),
						false).Normalized;
				return true;
			}

			return false;
		}
	}
}
