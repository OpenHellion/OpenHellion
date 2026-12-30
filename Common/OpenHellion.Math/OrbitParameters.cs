using System;
using System.Collections.Generic;

namespace OpenHellion.Math
{
	public class OrbitParameters
	{
		public const double AstronomicalUnitLength = 149597870700.0;

		public const double GravitationalConstant = 6.67384E-11;

		public const double MaxObjectDistance = 897587224200.0;

		private double _mass;

		private double _radius;

		private double _rotationPeriod = 86400.0;

		private double _gravParameter;

		private double _gravityInfluenceRadius;

		private double _gravityInfluenceRadiusSquared;

		private OrbitParameters _parent;

		private double _eccentricity;

		private double _semiMajorAxis;

		private double _semiMinorAxis;

		private double _inclination;

		private double _argumentOfPeriapsis;

		private double _longitudeOfAscendingNode;

		private double _orbitalPeriod;

		private double _timeSincePeriapsis;

		private double _solarSystemTimeAtPeriapsis;

		private double _lastValidTrueAnomaly;

		private double _lastValidTimeSincePeriapsis;

		public Vector3D RelativePosition = Vector3D.Zero;

		public Vector3D RelativeVelocity = Vector3D.Zero;

		public long Guid;

		public static Action<string> ReportInvalidState = message => throw new InvalidOperationException(message);

		public Vector3D Position => _parent != null ? _parent.Position + RelativePosition : RelativePosition;

		public Vector3D Velocity => _parent != null ? _parent.Velocity + RelativeVelocity : RelativeVelocity;

		public double OrbitalPeriod => _orbitalPeriod;

		public double Radius => _radius;

		public double GravParameter => _gravParameter;

		public double GravityInfluenceRadius => _gravityInfluenceRadius;

		public double GravityInfluenceRadiusSquared => _gravityInfluenceRadiusSquared;

		public OrbitParameters Parent => _parent;

		public bool IsOrbitValid => _semiMajorAxis != 0.0 && _semiMinorAxis != 0.0;

		public double TimeSincePeriapsis => _timeSincePeriapsis;

		public double SolarSystemTimeAtPeriapsis => _solarSystemTimeAtPeriapsis;

		public double Eccentricity => _eccentricity;

		public double LongitudeOfAscendingNode => _longitudeOfAscendingNode;

		public double ArgumentOfPeriapsis => _argumentOfPeriapsis;

		public double Inclination => _inclination;

		public double PeriapsisDistance => CalculatePeriapsisDistance(this);

		public double ApoapsisDistance => CalculateApoapsisDistance(this);

		public double SemiMajorAxis => _semiMajorAxis;

		public double SemiMinorAxis => _semiMinorAxis;

		public double Circumference => CalculateCircumference(this);

		public double DistanceAtTrueAnomaly => CalculateDistanceAtTrueAnomaly(this, CalculateTrueAnomaly(this, _timeSincePeriapsis));

		public void InitFromElements(OrbitParameters parent, double mass, double radius, double rotationPeriod, double eccentricity, double semiMajorAxis, double inclination, double argumentOfPeriapsis, double longitudeOfAscendingNode, double timeSincePeriapsis, double solarSystemTime)
		{
			FixEccentricity(ref eccentricity);
			if (!(eccentricity < 1.0) && parent?._parent == null)
			{
				ReportInvalidState($"Orbit of {Guid} initialised as escape trajectory around the star with eccentricity {eccentricity}.");
			}
			_parent = parent;
			if (mass > 0.0)
			{
				_mass = mass;
			}
			if (radius > 0.0)
			{
				_radius = radius;
			}
			if (rotationPeriod > 0.0)
			{
				_rotationPeriod = rotationPeriod;
			}
			_eccentricity = eccentricity;
			_semiMajorAxis = semiMajorAxis;
			_inclination = inclination;
			_argumentOfPeriapsis = argumentOfPeriapsis;
			_longitudeOfAscendingNode = longitudeOfAscendingNode;
			_solarSystemTimeAtPeriapsis = solarSystemTime - timeSincePeriapsis;
			_gravParameter = 6.67384E-11 * _mass;
			if (parent != null)
			{
				if (eccentricity < 1.0)
				{
					_orbitalPeriod = System.Math.PI * 2.0 * System.Math.Sqrt(System.Math.Pow(semiMajorAxis, 3.0) / parent._gravParameter);
				}
				else
				{
					_orbitalPeriod = System.Math.PI * 2.0 * System.Math.Sqrt(System.Math.Pow(0.0 - semiMajorAxis, 3.0) / parent._gravParameter);
				}
				if (eccentricity < 1.0)
				{
					_semiMinorAxis = semiMajorAxis * System.Math.Sqrt(1.0 - eccentricity * eccentricity);
				}
				else
				{
					_semiMinorAxis = semiMajorAxis * System.Math.Sqrt(eccentricity * eccentricity - 1.0);
				}
				UpdateOrbit(solarSystemTime);
				_gravityInfluenceRadius = semiMajorAxis * (1.0 - eccentricity) * System.Math.Pow(mass / (3.0 * parent._mass), 1.0 / 3.0);
				_gravityInfluenceRadiusSquared = _gravityInfluenceRadius * _gravityInfluenceRadius;
			}
			else
			{
				RelativePosition = Vector3D.Zero;
				RelativeVelocity = Vector3D.Zero;
				_orbitalPeriod = 0.0;
				_timeSincePeriapsis = 0.0;
				_semiMajorAxis = 0.0;
				_semiMinorAxis = 0.0;
				_gravityInfluenceRadius = double.PositiveInfinity;
				_gravityInfluenceRadiusSquared = double.PositiveInfinity;
			}
		}

		public void InitFromPeriapsis(OrbitParameters parent, double mass, double radius, double rotationPeriod, double eccentricity, double periapsisDistance, double inclination, double argumentOfPeriapsis, double longitudeOfAscendingNode, double timeSincePeriapsis, double solarSystemTime)
		{
			FixEccentricity(ref eccentricity);
			double semiMajorAxis = periapsisDistance / (1.0 - eccentricity);
			InitFromElements(parent, mass, radius, rotationPeriod, eccentricity, semiMajorAxis, inclination, argumentOfPeriapsis, longitudeOfAscendingNode, timeSincePeriapsis, solarSystemTime);
		}

		public void InitFromPeriapisAndApoapsis(OrbitParameters parent, double periapsisDistance, double apoapsisDistance, double inclination, double argumentOfPeriapsis, double longitudeOfAscendingNode, double trueAnomalyAngleDeg, double solarSystemTime)
		{
			_parent = parent;
			_inclination = inclination;
			_argumentOfPeriapsis = argumentOfPeriapsis;
			_longitudeOfAscendingNode = longitudeOfAscendingNode;
			_semiMajorAxis = (periapsisDistance + apoapsisDistance) / 2.0;
			_eccentricity = (apoapsisDistance - periapsisDistance) / (apoapsisDistance + periapsisDistance);
			if (_eccentricity < 1.0)
			{
				_orbitalPeriod = System.Math.PI * 2.0 * System.Math.Sqrt(System.Math.Pow(_semiMajorAxis, 3.0) / parent._gravParameter);
			}
			else
			{
				_orbitalPeriod = System.Math.PI * 2.0 * System.Math.Sqrt(System.Math.Pow(0.0 - _semiMajorAxis, 3.0) / parent._gravParameter);
			}
			_timeSincePeriapsis = CalculateTimeSincePeriapsis(this, CalculateMeanAnomalyFromTrueAnomaly(this, trueAnomalyAngleDeg * (System.Math.PI / 180.0)));
			InitFromElements(parent, 0.0, 0.0, 0.0, _eccentricity, _semiMajorAxis, inclination, argumentOfPeriapsis, longitudeOfAscendingNode, _timeSincePeriapsis, solarSystemTime);
		}

		public void InitFromStateVectors(OrbitParameters parent, Vector3D position, Vector3D velocity, double solarSystemTime, bool areValuesRelative)
		{
			if (parent == null)
			{
				throw new Exception("Parent object cannot be null only sun has no parent.");
			}
			if (parent._gravParameter == 0.0)
			{
				throw new Exception("Parent object grav parameter is not set.");
			}
			_parent = parent;
			RelativePosition = position;
			RelativeVelocity = velocity;
			if (!areValuesRelative)
			{
				RelativePosition -= parent.Position;
				RelativeVelocity -= parent.Velocity;
			}
			double rMag = RelativePosition.Magnitude;
			if (rMag < 1.0)
			{
				ReportInvalidState($"Orbit of {Guid} created at the centre of its parent {parent.Guid}.");
				return;
			}
			double minimumTangentialSpeed = 1E-4 * System.Math.Sqrt(parent._gravParameter / rMag);
			Vector3D h = Vector3D.Cross(RelativePosition, RelativeVelocity);
			if (h.Magnitude / rMag < minimumTangentialSpeed)
			{
				ReportInvalidState($"Orbit of {Guid} created as degenerate straight-line trajectory at speed {RelativeVelocity.Magnitude:F1} m/s, distance {rMag / 1000.0:F0} km.");
				Vector3D axis = h.SqrMagnitude > 0.0 ? h : Vector3D.Cross(RelativePosition, System.Math.Abs(RelativePosition.Y / rMag) < 0.9 ? Vector3D.Up : Vector3D.Right);
				RelativeVelocity += Vector3D.Cross(axis, RelativePosition).Normalized * (minimumTangentialSpeed - h.Magnitude / rMag);
				h = Vector3D.Cross(RelativePosition, RelativeVelocity);
			}
			_inclination = 180.0 - System.Math.Acos(h.Y / h.Magnitude) * (180.0 / System.Math.PI);
			Vector3D an = Vector3D.Cross(Vector3D.Up, h);
			double anMag = an.Magnitude;
			Vector3D eccentricityVec = Vector3D.Cross(RelativeVelocity, h) / parent._gravParameter - RelativePosition / rMag;
			_eccentricity = eccentricityVec.Magnitude;
			FixEccentricity(ref _eccentricity);
			if (!(_eccentricity < 1.0) && parent._parent == null)
			{
				ReportInvalidState($"Orbit of {Guid} entered escape trajectory around the star with eccentricity {_eccentricity} at speed {RelativeVelocity.Magnitude:F0} m/s, distance {rMag / 1000.0:F0} km.");
			}
			double orbitalEnergy = RelativeVelocity.SqrMagnitude / 2.0 - parent._gravParameter / rMag;
			if (_eccentricity < 1.0)
			{
				_semiMajorAxis = (0.0 - parent._gravParameter) / (2.0 * orbitalEnergy);
				_semiMinorAxis = _semiMajorAxis * System.Math.Sqrt(1.0 - _eccentricity * _eccentricity);
			}
			else
			{
				_semiMajorAxis = (0.0 - h.SqrMagnitude / parent._gravParameter) / (_eccentricity * _eccentricity - 1.0);
				_semiMinorAxis = _semiMajorAxis * System.Math.Sqrt(_eccentricity * _eccentricity - 1.0);
			}
			if (anMag.IsEpsilonEqualD(0.0))
			{
				_longitudeOfAscendingNode = 0.0;
				double trueAnomalyDeg = CalculateTrueAnomaly(this, RelativePosition, RelativeVelocity) * (180.0 / System.Math.PI);
				double referenceAngle = 0.0 - MathHelper.AngleSigned(Vector3D.Right, RelativePosition, Vector3D.Up);
				if (referenceAngle < 0.0)
				{
					referenceAngle += 360.0;
				}
				_argumentOfPeriapsis = referenceAngle - trueAnomalyDeg;
			}
			else
			{
				_longitudeOfAscendingNode = 180.0 - System.Math.Acos(an.X / anMag) * (180.0 / System.Math.PI);
				if (an.Z > 0.0)
				{
					_longitudeOfAscendingNode = 360.0 - _longitudeOfAscendingNode;
				}
				if (_eccentricity.IsEpsilonEqualD(0.0, 1E-10))
				{
					_argumentOfPeriapsis = 0.0;
				}
				else
				{
					_argumentOfPeriapsis = 180.0 - System.Math.Acos(MathHelper.Clamp(Vector3D.Dot(an, eccentricityVec) / (anMag * _eccentricity), -1.0, 1.0)) * (180.0 / System.Math.PI);
				}
				if (eccentricityVec.Y > 0.0 && !_argumentOfPeriapsis.IsEpsilonEqualD(0.0))
				{
					_argumentOfPeriapsis = 360.0 - _argumentOfPeriapsis;
				}
			}
			if (_eccentricity < 1.0)
			{
				_orbitalPeriod = System.Math.PI * 2.0 * System.Math.Sqrt(System.Math.Pow(_semiMajorAxis, 3.0) / parent._gravParameter);
			}
			else
			{
				_orbitalPeriod = System.Math.PI * 2.0 * System.Math.Sqrt(System.Math.Pow(0.0 - _semiMajorAxis, 3.0) / parent._gravParameter);
			}
			_timeSincePeriapsis = CalculateTimeSincePeriapsis(this, RelativePosition, RelativeVelocity);
			_solarSystemTimeAtPeriapsis = solarSystemTime - _timeSincePeriapsis;
		}

		public void InitFromCurrentStateVectors(double solarSystemTime)
		{
			InitFromStateVectors(_parent, RelativePosition, RelativeVelocity, solarSystemTime, areValuesRelative: true);
		}

		private static void FixEccentricity(ref double eccentricity)
		{
			if (eccentricity == 1.0)
			{
				eccentricity += 1E-11;
			}
		}

		private static double CalculateTrueAnomaly(OrbitParameters o, double timeSincePeriapsis)
		{
			double trueAnomaly;
			if (o._eccentricity < 1.0)
			{
				double tsp = timeSincePeriapsis % o._orbitalPeriod;
				if (tsp < 0.0)
				{
					tsp += o._orbitalPeriod;
				}
				double meanAnomaly = tsp / o._orbitalPeriod * 2.0 * System.Math.PI;
				double eccentricAnomaly = CalculateEccentricAnomaly(o, meanAnomaly);
				trueAnomaly = System.Math.Acos((System.Math.Cos(eccentricAnomaly) - o._eccentricity) / (1.0 - o._eccentricity * System.Math.Cos(eccentricAnomaly)));
				if (tsp > o._orbitalPeriod / 2.0)
				{
					trueAnomaly = System.Math.PI * 2.0 - trueAnomaly;
				}
			}
			else
			{
				double meanAnomaly = System.Math.PI * 2.0 * System.Math.Abs(timeSincePeriapsis) / o._orbitalPeriod;
				double eccentricAnomaly = System.Math.Sign(timeSincePeriapsis) * CalculateEccentricAnomaly(o, meanAnomaly);
				trueAnomaly = System.Math.Atan2(System.Math.Sqrt(o._eccentricity * o._eccentricity - 1.0) * System.Math.Sinh(eccentricAnomaly), o._eccentricity - System.Math.Cosh(eccentricAnomaly));
				if (trueAnomaly < 0.0)
				{
					trueAnomaly += System.Math.PI * 2.0;
				}
			}
			return trueAnomaly;
		}

		private static double CalculateTrueAnomaly(OrbitParameters o, Vector3D position, Vector3D velocity)
		{
			if (o._eccentricity.IsEpsilonEqualD(0.0, 1E-10))
			{
				Vector3D ascendingNodeAxis = QuaternionD.AngleAxis(0.0 - o._longitudeOfAscendingNode, Vector3D.Up) * Vector3D.Right;
				double trueAno = MathHelper.AngleSigned(ascendingNodeAxis, position, Vector3D.Cross(position, velocity).Normalized);
				if (trueAno < 0.0)
				{
					trueAno += 360.0;
				}
				return trueAno * (System.Math.PI / 180.0);
			}
			Vector3D eccentricityVec = Vector3D.Cross(velocity, Vector3D.Cross(position, velocity)) / o._parent._gravParameter - position / position.Magnitude;
			double trueAnomaly = System.Math.Acos(MathHelper.Clamp(Vector3D.Dot(eccentricityVec, position) / (o._eccentricity * position.Magnitude), -1.0, 1.0));
			if (Vector3D.Dot(position, velocity) < 0.0)
			{
				trueAnomaly = System.Math.PI * 2.0 - trueAnomaly;
			}
			if (double.IsNaN(trueAnomaly))
			{
				trueAnomaly = System.Math.PI;
			}
			return trueAnomaly;
		}

		private static double CalculateTrueAnomalyFromEccentricAnomaly(OrbitParameters o, double eccentricAnomaly)
		{
			double trueAnomaly;
			if (o._eccentricity < 1.0)
			{
				trueAnomaly = System.Math.Acos((System.Math.Cos(eccentricAnomaly) - o._eccentricity) / (1.0 - o._eccentricity * System.Math.Cos(eccentricAnomaly)));
				if (eccentricAnomaly > System.Math.PI)
				{
					trueAnomaly = System.Math.PI * 2.0 - trueAnomaly;
				}
			}
			else
			{
				trueAnomaly = System.Math.Atan2(System.Math.Sqrt(o._eccentricity * o._eccentricity - 1.0) * System.Math.Sinh(eccentricAnomaly), o._eccentricity - System.Math.Cosh(eccentricAnomaly));
				if (eccentricAnomaly < 0.0)
				{
					trueAnomaly = System.Math.PI * 2.0 - trueAnomaly;
				}
			}
			return trueAnomaly;
		}

		private static double CalculateEccentricAnomaly(OrbitParameters o, double meanAnomaly, double maxDeltaDiff = 1E-06, double maxCalculations = 50.0, double maxCalculationsExtremeEcc = 10.0)
		{
			if (o._eccentricity < 1.0)
			{
				if (o._eccentricity < 0.9)
				{
					double Et = 1.0;
					double E = meanAnomaly + o._eccentricity * System.Math.Sin(meanAnomaly) + 0.5 * o._eccentricity * o._eccentricity * System.Math.Sin(2.0 * meanAnomaly);
					int calcIndex2 = 0;
					while (System.Math.Abs(Et) > maxDeltaDiff && calcIndex2 < maxCalculations)
					{
						Et = (meanAnomaly - (E - o._eccentricity * System.Math.Sin(E))) / (1.0 - o._eccentricity * System.Math.Cos(E));
						E += Et;
						calcIndex2++;
					}
					return E;
				}
				double E3 = meanAnomaly + 0.85 * o._eccentricity * System.Math.Sign(System.Math.Sin(meanAnomaly));
				for (int index = 0; index < maxCalculationsExtremeEcc; index++)
				{
					double eccSinE = o._eccentricity * System.Math.Sin(E3);
					double EeccSinEM = E3 - eccSinE - meanAnomaly;
					double eccCosE1 = 1.0 - o._eccentricity * System.Math.Cos(E3);
					E3 += -5.0 * EeccSinEM / (eccCosE1 + System.Math.Sign(eccCosE1) * System.Math.Sqrt(System.Math.Abs(16.0 * eccCosE1 * eccCosE1 - 20.0 * EeccSinEM * eccSinE)));
				}
				return E3;
			}
			if (double.IsInfinity(meanAnomaly))
			{
				return meanAnomaly;
			}
			double Et2 = 1.0;
			double E2 = System.Math.Log(2.0 * meanAnomaly / o._eccentricity + 1.8);
			int calcIndex = 0;
			while (System.Math.Abs(Et2) > maxDeltaDiff && calcIndex < maxCalculations)
			{
				Et2 = (o._eccentricity * System.Math.Sinh(E2) - E2 - meanAnomaly) / (o._eccentricity * System.Math.Cosh(E2) - 1.0);
				E2 -= Et2;
				calcIndex++;
			}
			return E2;
		}

		private static double CalculateEccentricAnomalyFromTrueAnomaly(OrbitParameters o, double trueAnomaly)
		{
			double taCos = System.Math.Cos(trueAnomaly);
			double eccentricAnomaly;
			if (!(o._eccentricity < 1.0))
			{
				eccentricAnomaly = System.Math.Abs(o._eccentricity * taCos + 1.0) >= 1E-05 ? !(o._eccentricity * taCos >= -1.0) ? double.NaN : MathHelper.Acosh((o._eccentricity + taCos) / (1.0 + o._eccentricity * taCos)) : !(trueAnomaly >= System.Math.PI) ? double.PositiveInfinity : double.NegativeInfinity;
			}
			else
			{
				eccentricAnomaly = System.Math.Acos((o._eccentricity + taCos) / (1.0 + o._eccentricity * taCos));
				if (trueAnomaly > System.Math.PI)
				{
					eccentricAnomaly = System.Math.PI * 2.0 - eccentricAnomaly;
				}
			}
			return eccentricAnomaly;
		}

		private static double CalculateMeanAnomalyFromTrueAnomaly(OrbitParameters o, double trueAnomaly)
		{
			double eccentricAnomaly = CalculateEccentricAnomalyFromTrueAnomaly(o, trueAnomaly);
			return CalculateMeanAnomaly(o, trueAnomaly, eccentricAnomaly);
		}

		private static double CalculateMeanAnomaly(OrbitParameters o, double trueAnomaly, double eccentricAnomaly)
		{
			double meanAnomaly = eccentricAnomaly;
			if (o._eccentricity < 1.0)
			{
				meanAnomaly = eccentricAnomaly - o._eccentricity * System.Math.Sin(eccentricAnomaly);
			}
			else if (!double.IsInfinity(eccentricAnomaly))
			{
				meanAnomaly = (o._eccentricity * System.Math.Sinh(eccentricAnomaly) - eccentricAnomaly) * (trueAnomaly >= System.Math.PI ? -1.0 : 1.0);
			}
			return meanAnomaly;
		}

		private static double CalculateDistanceAtTrueAnomaly(OrbitParameters o, double trueAnomaly)
		{
			if (o._eccentricity < 1.0)
			{
				return o._semiMajorAxis * (1.0 - o._eccentricity * o._eccentricity) / (1.0 + o._eccentricity * System.Math.Cos(trueAnomaly));
			}
			return (0.0 - o._semiMajorAxis) * (o._eccentricity * o._eccentricity - 1.0) / (1.0 + o._eccentricity * System.Math.Cos(trueAnomaly));
		}

		private static double CalculateTimeSincePeriapsis(OrbitParameters o, double meanAnomaly)
		{
			if (o._eccentricity < 1.0)
			{
				return meanAnomaly / (System.Math.PI * 2.0) * o._orbitalPeriod;
			}
			return System.Math.Sqrt(System.Math.Pow(0.0 - o._semiMajorAxis, 3.0) / o._parent._gravParameter) * meanAnomaly;
		}

		private static double CalculateTimeSincePeriapsis(OrbitParameters o, Vector3D relPosition, Vector3D relVelocity)
		{
			if (o._eccentricity >= 1.0)
			{
				double hyperbolicAnomaly = System.Math.Asinh(Vector3D.Dot(relPosition, relVelocity) / (o._eccentricity * System.Math.Sqrt((0.0 - o._semiMajorAxis) * o._parent._gravParameter)));
				return CalculateTimeSincePeriapsis(o, o._eccentricity * System.Math.Sinh(hyperbolicAnomaly) - hyperbolicAnomaly);
			}
			double trueAnomaly = CalculateTrueAnomaly(o, relPosition, relVelocity);
			double eccentricAnomaly = CalculateEccentricAnomalyFromTrueAnomaly(o, trueAnomaly);
			double meanAnomaly = CalculateMeanAnomaly(o, trueAnomaly, eccentricAnomaly);
			return CalculateTimeSincePeriapsis(o, meanAnomaly);
		}

		private static double CalculatePeriapsisDistance(OrbitParameters o)
		{
			return o._semiMajorAxis * (1.0 - o._eccentricity);
		}

		private static double CalculateApoapsisDistance(OrbitParameters o)
		{
			return o._semiMajorAxis * (1.0 + o._eccentricity);
		}

		private static double CalculateCircumference(OrbitParameters o)
		{
			if (o._eccentricity.IsEpsilonEqualD(0.0))
			{
				return 2.0 * o._semiMajorAxis * System.Math.PI;
			}
			return System.Math.PI * (3.0 * (o._semiMajorAxis + o._semiMinorAxis) - System.Math.Sqrt((3.0 * o._semiMajorAxis + o._semiMinorAxis) * (o._semiMajorAxis + 3.0 * o._semiMinorAxis)));
		}

		public Vector3D PositionAtTrueAnomaly(double angleRad, bool getRelativePosition)
		{
			double distance = CalculateDistanceAtTrueAnomaly(this, angleRad);
			Vector3D ascendingNodeAxis = QuaternionD.AngleAxis(0.0 - _longitudeOfAscendingNode, Vector3D.Up) * Vector3D.Right;
			Vector3D inclinationAxis = QuaternionD.AngleAxis(_inclination, ascendingNodeAxis) * Vector3D.Up;
			Vector3D pos = QuaternionD.AngleAxis(0.0 - _argumentOfPeriapsis - angleRad * (180.0 / System.Math.PI), inclinationAxis) * ascendingNodeAxis * distance;
			if (getRelativePosition)
			{
				return pos;
			}
			return pos + _parent.Position;
		}

		public Vector3D PositionAtTimeAfterPeriapsis(double timeAfterPeriapsis, bool getRelativePosition)
		{
			double trueAnomaly = CalculateTrueAnomaly(this, timeAfterPeriapsis);
			return PositionAtTrueAnomaly(trueAnomaly, getRelativePosition);
		}

		public Vector3D PositionAfterTime(double time, bool getRelativePosition)
		{
			if (!IsOrbitValid)
			{
				return Vector3D.Zero;
			}
			double trueAnomaly = CalculateTrueAnomaly(this, _timeSincePeriapsis + time);
			if (getRelativePosition)
			{
				return PositionAtTrueAnomaly(trueAnomaly, getRelativePosition: true);
			}
			return _parent.PositionAfterTime(time, getRelativePosition: false) + PositionAtTrueAnomaly(trueAnomaly, getRelativePosition: true);
		}

		public Vector3D PositionAtEccentricAnomaly(double angleRad, bool getRelativePosition)
		{
			return PositionAtTrueAnomaly(CalculateTrueAnomalyFromEccentricAnomaly(this, angleRad), getRelativePosition);
		}

		public Vector3D VelocityAtTrueAnomaly(double trueAnomaly, bool getRelativeVelocity)
		{
			double cosTa = System.Math.Cos(trueAnomaly);
			double sinTa = System.Math.Sin(trueAnomaly);
			double sqGMp = System.Math.Sqrt(_parent._gravParameter / (_semiMajorAxis * (1.0 - _eccentricity * _eccentricity)));
			Vector3D ascendingNodeAxis = QuaternionD.AngleAxis(0.0 - _longitudeOfAscendingNode, Vector3D.Up) * Vector3D.Right;
			Vector3D inclinationAxis = QuaternionD.AngleAxis(_inclination, ascendingNodeAxis) * Vector3D.Up;
			Vector3D P = QuaternionD.AngleAxis(0.0 - _argumentOfPeriapsis, inclinationAxis) * ascendingNodeAxis;
			Vector3D Q = QuaternionD.AngleAxis(0.0 - _argumentOfPeriapsis - 90.0, inclinationAxis) * ascendingNodeAxis;
			Vector3D vel = P * ((0.0 - sinTa) * sqGMp) + Q * ((_eccentricity + cosTa) * sqGMp);
			if (getRelativeVelocity)
			{
				return vel;
			}
			return vel + _parent.Velocity;
		}

		public Vector3D VelocityAtTimeAfterPeriapsis(double timeAfterPeriapsis, bool getRelativeVelocity)
		{
			double trueAnomaly = CalculateTrueAnomaly(this, timeAfterPeriapsis);
			return VelocityAtTrueAnomaly(trueAnomaly, getRelativeVelocity);
		}

		public Vector3D VelocityAfterTime(double time, bool getRelativeVelocity)
		{
			double trueAnomaly = CalculateTrueAnomaly(this, _timeSincePeriapsis + time);
			if (!IsOrbitValid)
			{
				return Vector3D.Zero;
			}
			if (getRelativeVelocity)
			{
				return VelocityAtTrueAnomaly(trueAnomaly, getRelativeVelocity);
			}
			return _parent.VelocityAfterTime(time, getRelativeVelocity: false) + VelocityAtTrueAnomaly(trueAnomaly, getRelativeVelocity: true);
		}

		public Vector3D VelocityAtEccentricAnomaly(double angleRad, bool getRelativePosition)
		{
			return VelocityAtTrueAnomaly(CalculateTrueAnomalyFromEccentricAnomaly(this, angleRad), getRelativePosition);
		}

		public void FillPositionAndVelocityAtTrueAnomaly(double angleRad, bool fillRelativeData, ref Vector3D position, ref Vector3D velocity)
		{
			position = PositionAtTrueAnomaly(angleRad, fillRelativeData);
			velocity = VelocityAtTrueAnomaly(angleRad, fillRelativeData);
		}

		public void FillPositionAndVelocityAfterTime(double time, bool fillRelativeData, out Vector3D position, out Vector3D velocity)
		{
			position = PositionAfterTime(time, fillRelativeData);
			velocity = VelocityAfterTime(time, fillRelativeData);
		}

		public double GetRotationAngle(double solarSystemTime)
		{
			if (_rotationPeriod == 0.0)
			{
				return 0.0;
			}
			return 360.0 * (solarSystemTime % _rotationPeriod / _rotationPeriod);
		}

		public double CalculatesMeanAnomalyFromTrueAnomaly(double trueAnomaly)
		{
			return CalculateMeanAnomalyFromTrueAnomaly(this, trueAnomaly);
		}

		public void UpdateOrbit(double solarSystemTime)
		{
			if (_parent == null)
			{
				return;
			}
			if (!IsOrbitValid)
			{
				ReportInvalidState($"Updating degenerate orbit of {Guid} with semi-major axis {_semiMajorAxis} and semi-minor axis {_semiMinorAxis}.");
			}
			if (IsOrbitValid)
			{
				_timeSincePeriapsis = solarSystemTime - _solarSystemTimeAtPeriapsis;
				if (_eccentricity < 1.0)
				{
					_timeSincePeriapsis -= System.Math.Floor(_timeSincePeriapsis / _orbitalPeriod) * _orbitalPeriod;
					double trueAnomaly = CalculateTrueAnomaly(this, _timeSincePeriapsis);
					RelativePosition = PositionAtTrueAnomaly(trueAnomaly, getRelativePosition: true);
					RelativeVelocity = VelocityAtTrueAnomaly(trueAnomaly, getRelativeVelocity: true);
					return;
				}
				double trueAnomaly2 = CalculateTrueAnomaly(this, _timeSincePeriapsis);
				RelativePosition = PositionAtTrueAnomaly(trueAnomaly2, getRelativePosition: true);
				RelativeVelocity = VelocityAtTrueAnomaly(trueAnomaly2, getRelativeVelocity: true);
				if (RelativePosition.IsInfinity() || RelativePosition.IsNaN())
				{
					Vector3D oldPos = PositionAtTrueAnomaly(_lastValidTrueAnomaly, getRelativePosition: true);
					Vector3D oldVel = VelocityAtTrueAnomaly(_lastValidTrueAnomaly, getRelativeVelocity: true);
					RelativePosition = oldPos + oldVel * (_timeSincePeriapsis - _lastValidTimeSincePeriapsis);
					RelativeVelocity = oldVel;
				}
				else
				{
					_lastValidTrueAnomaly = trueAnomaly2;
					_lastValidTimeSincePeriapsis = _timeSincePeriapsis;
				}
			}
		}


		public List<Vector3D> GetOrbitPositions(int numberOfPositions, double timeStep)
		{
			if (!IsOrbitValid)
			{
				return new List<Vector3D>();
			}
			List<Vector3D> retVal = new List<Vector3D>();
			if (_eccentricity < 1.0)
			{
				double theta = System.Math.PI * 2.0 / numberOfPositions;
				for (int j = 0; j < numberOfPositions; j++)
				{
					retVal.Add(PositionAtEccentricAnomaly(j * theta, getRelativePosition: true));
				}
			}
			else
			{
				for (int i = 0; i < numberOfPositions; i++)
				{
					retVal.Add(PositionAtTimeAfterPeriapsis(_timeSincePeriapsis + i * timeStep, getRelativePosition: true));
				}
			}
			return retVal;
		}

		public List<Vector3D> GetOrbitVelocities(int numberOfPositions, bool getRelativeVelocities, double timeStep)
		{
			if (!IsOrbitValid)
			{
				return new List<Vector3D>();
			}
			List<Vector3D> retVal = new List<Vector3D>();
			if (_eccentricity < 1.0)
			{
				double theta = System.Math.PI * 2.0 / numberOfPositions;
				for (int j = 0; j < numberOfPositions; j++)
				{
					retVal.Add(VelocityAtEccentricAnomaly(j * theta, getRelativeVelocities));
				}
			}
			else
			{
				for (int i = 0; i < numberOfPositions; i++)
				{
					retVal.Add(VelocityAtTimeAfterPeriapsis(_timeSincePeriapsis + i * timeStep, getRelativeVelocities));
				}
			}
			return retVal;
		}

		public double GetTimeAfterPeriapsis(Vector3D position, Vector3D velocity, bool areValuesRelative)
		{
			if (!areValuesRelative)
			{
				position -= _parent.Position;
				velocity -= _parent.Velocity;
			}
			return CalculateTimeSincePeriapsis(this, position, velocity);
		}

		public void ChangeOrbitParent(OrbitParameters newParent)
		{
			RelativePosition = Position - newParent.Position;
			RelativeVelocity = Velocity - newParent.Velocity;
			_parent = newParent;
		}

		public void GetOrbitPlaneData(out QuaternionD rotation, out Vector3D centerPosition)
		{
			Vector3D ascendingNodeAxis = QuaternionD.AngleAxis(0.0 - _longitudeOfAscendingNode, Vector3D.Up) * Vector3D.Right;
			Vector3D inclinationAxis = QuaternionD.AngleAxis(_inclination, ascendingNodeAxis) * Vector3D.Up;
			Vector3D pos = (QuaternionD.AngleAxis(0.0 - _argumentOfPeriapsis, inclinationAxis) * ascendingNodeAxis).Normalized;
			rotation = QuaternionD.LookRotation(pos, Vector3D.Cross(-RelativePosition, RelativeVelocity).Normalized);
			centerPosition = pos * (CalculatePeriapsisDistance(this) - _semiMajorAxis);
		}

		public double TrueAnomalyAtZeroTime()
		{
			return CalculateTrueAnomaly(this, _orbitalPeriod - _solarSystemTimeAtPeriapsis % _orbitalPeriod);
		}

		public double TrueAnomalyAtZeroTimePlusTime(double extraTime)
		{
			return CalculateTrueAnomaly(this, extraTime);
		}

		public double TrueAnomalyAtZeroTimeFromCurrent(double extraTime)
		{
			return CalculateTrueAnomaly(this, _timeSincePeriapsis + extraTime);
		}

		public double TrueAnomalyAtCurrentTime()
		{
			return CalculateTrueAnomaly(this, _timeSincePeriapsis);
		}

		private static bool AreAnglesEqualDeg(double angle1, double angle2, double anglePrecissionDeg)
		{
			angle1 %= 360.0;
			angle2 %= 360.0;
			if (angle1 < 0.0)
			{
				angle1 += 360.0;
			}
			if (angle2 < 0.0)
			{
				angle2 += 360.0;
			}
			return angle1.IsEpsilonEqualD(angle2, anglePrecissionDeg) || (angle1 >= 360.0 - anglePrecissionDeg && angle2 <= anglePrecissionDeg - 360.0 + angle1) || (angle2 >= 360.0 - anglePrecissionDeg && angle1 <= anglePrecissionDeg - 360.0 + angle2);
		}

		public bool AreOrbitsOverlapping(OrbitParameters orbit, double axisPrecision = 1.0, double eccentricityPrecision = 1E-08, double anglePrecissionDeg = 1.0, double eccentricityZero = 0.001)
		{
			if (_parent != orbit._parent || !_eccentricity.IsEpsilonEqualD(orbit._eccentricity, eccentricityPrecision) || !_semiMajorAxis.IsEpsilonEqualD(orbit._semiMajorAxis, axisPrecision))
			{
				return false;
			}
			if (_eccentricity.IsEpsilonEqualD(0.0, eccentricityZero))
			{
				bool loanEq = AreAnglesEqualDeg(_longitudeOfAscendingNode, orbit._longitudeOfAscendingNode, anglePrecissionDeg);
				bool incEq = AreAnglesEqualDeg(_inclination, orbit._inclination, anglePrecissionDeg);
				if (incEq && (loanEq || _inclination.IsEpsilonEqualD(0.0, eccentricityZero)))
				{
					return true;
				}
				if (loanEq && (incEq || AreAnglesEqualDeg(_inclination, 180.0 - orbit._inclination, anglePrecissionDeg)))
				{
					return true;
				}
				return false;
			}
			return AreAnglesEqualDeg(_longitudeOfAscendingNode, orbit._longitudeOfAscendingNode, anglePrecissionDeg) && AreAnglesEqualDeg(_argumentOfPeriapsis, orbit._argumentOfPeriapsis, anglePrecissionDeg) && AreAnglesEqualDeg(_inclination, orbit._inclination, anglePrecissionDeg);
		}

		public void CopyDataFrom(OrbitParameters orbit, double solarSystemTime, bool exactCopy = false)
		{
			_parent = orbit._parent;
			_eccentricity = orbit._eccentricity;
			_semiMajorAxis = orbit._semiMajorAxis;
			_semiMinorAxis = orbit._semiMinorAxis;
			_inclination = orbit._inclination;
			_argumentOfPeriapsis = orbit._argumentOfPeriapsis;
			_longitudeOfAscendingNode = orbit._longitudeOfAscendingNode;
			_solarSystemTimeAtPeriapsis = orbit._solarSystemTimeAtPeriapsis;
			_orbitalPeriod = orbit._orbitalPeriod;
			if (exactCopy)
			{
				_timeSincePeriapsis = orbit._timeSincePeriapsis;
				RelativePosition = orbit.RelativePosition;
				RelativeVelocity = orbit.RelativeVelocity;
			}
			else
			{
				UpdateOrbit(solarSystemTime);
			}
		}

		public double CircularOrbitVelocityMagnitudeAtDistance(double distance)
		{
			return System.Math.Sqrt(_gravParameter / distance);
		}

		public double RandomOrbitVelocityMagnitudeAtDistance(double distance)
		{
			double e = MathHelper.RandomRange(0.0, 0.8);
			double a = distance / (1.0 - e);
			if (a + a - distance > _gravityInfluenceRadius)
			{
				a = _gravityInfluenceRadius * 0.8 / 2.0;
				e = 1.0 - distance / a;
			}
			if (a + a - distance > 897587224200.0)
			{
				a = 359034889680.0;
				e = 1.0 - distance / a;
			}
			if (e < 0.0)
			{
				e = 0.0;
			}
			return System.Math.Sqrt((e + 1.0) / distance * _gravParameter);
		}

		public string DebugString()
		{
			return $"P {(_parent != null ? _parent.Guid : -1)}, ECC {_eccentricity}, SMA {_semiMajorAxis}, INC {_inclination}, AOP {_argumentOfPeriapsis}, LOAN {_longitudeOfAscendingNode}, SSTAP {_solarSystemTimeAtPeriapsis}, TSP {_timeSincePeriapsis}";
		}

		public List<Vector3D> GetFlightPathPositions(IReadOnlyList<OrbitParameters> celestialOrbits, double solarSystemTime, int numberOfPositions, double timeStep, out bool parentChanged)
		{
			parentChanged = false;
			List<Vector3D> positions = new List<Vector3D>(numberOfPositions);
			OrbitParameters orbit = this;
			double elapsedTime = 0.0;
			while (positions.Count < numberOfPositions)
			{
				double segmentStartTime = elapsedTime;
				int segmentPositions = numberOfPositions - positions.Count;
				double startEccentricAnomaly = orbit._eccentricity < 1.0 ? CalculateEccentricAnomaly(orbit, 2.0 * System.Math.PI * orbit._timeSincePeriapsis / orbit._orbitalPeriod) : 0.0;
				double startMeanAnomaly = startEccentricAnomaly - orbit._eccentricity * System.Math.Sin(startEccentricAnomaly);
				double lastValidTrueAnomaly = 0.0;
				double lastValidTime = 0.0;
				for (int step = 0; step < segmentPositions; step++)
				{
					double trueAnomaly;
					Vector3D localPosition;
					if (orbit._eccentricity < 1.0)
					{
						double eccentricAnomaly = startEccentricAnomaly + (step + 1) * 2.0 * System.Math.PI / segmentPositions;
						double meanAnomaly = eccentricAnomaly - orbit._eccentricity * System.Math.Sin(eccentricAnomaly);
						elapsedTime = segmentStartTime + (meanAnomaly - startMeanAnomaly) / (2.0 * System.Math.PI) * orbit._orbitalPeriod;
						trueAnomaly = 2.0 * System.Math.Atan2(System.Math.Sqrt(1.0 + orbit._eccentricity) * System.Math.Sin(eccentricAnomaly / 2.0), System.Math.Sqrt(1.0 - orbit._eccentricity) * System.Math.Cos(eccentricAnomaly / 2.0));
						localPosition = orbit.PositionAtTrueAnomaly(trueAnomaly, true);
					}
					else
					{
						double time = orbit._timeSincePeriapsis + step * timeStep;
						elapsedTime = segmentStartTime + step * timeStep;
						trueAnomaly = CalculateTrueAnomaly(orbit, time);
						localPosition = orbit.PositionAtTrueAnomaly(trueAnomaly, true);
						if (localPosition.IsInfinity() || localPosition.IsNaN())
						{
							localPosition = orbit.PositionAtTrueAnomaly(lastValidTrueAnomaly, true) + orbit.VelocityAtTrueAnomaly(lastValidTrueAnomaly, true) * (time - lastValidTime);
						}
						else
						{
							lastValidTrueAnomaly = trueAnomaly;
							lastValidTime = time;
						}
					}

					positions.Add(orbit._parent == _parent ? localPosition : orbit._parent.PositionAfterTime(elapsedTime, false) - _parent.PositionAfterTime(elapsedTime, false) + localPosition);
					OrbitParameters newParent = null;
					if (localPosition.SqrMagnitude > orbit._parent._gravityInfluenceRadiusSquared)
					{
						newParent = orbit._parent._parent;
					}
					else
					{
						double distanceFromParent = localPosition.Magnitude;
						for (int index = 0; index < celestialOrbits.Count; index++)
						{
							OrbitParameters celestialOrbit = celestialOrbits[index];
							if (celestialOrbit._parent == orbit._parent
								&& distanceFromParent > celestialOrbit.PeriapsisDistance - celestialOrbit._gravityInfluenceRadius
								&& distanceFromParent < celestialOrbit.ApoapsisDistance + celestialOrbit._gravityInfluenceRadius
								&& localPosition.DistanceSquared(celestialOrbit.PositionAfterTime(elapsedTime, true)) < celestialOrbit._gravityInfluenceRadiusSquared)
							{
								newParent = celestialOrbit;
								break;
							}
						}
					}

					if (newParent != null)
					{
						Vector3D position = orbit._parent.PositionAfterTime(elapsedTime, false) + localPosition;
						Vector3D velocity = orbit._parent.VelocityAfterTime(elapsedTime, false) + orbit.VelocityAtTrueAnomaly(trueAnomaly, true);
						orbit = new OrbitParameters();
						orbit.InitFromStateVectors(newParent, position - newParent.PositionAfterTime(elapsedTime, false), velocity - newParent.VelocityAfterTime(elapsedTime, false), solarSystemTime, true);
						parentChanged = true;
						break;
					}
				}
			}
			return positions;
		}
	}
}
