using System;
using OpenHellion.Math;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[Serializable]
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class OrbitData
	{
		public long ParentGUID;

		public long? GUID;

		public SpaceObjectType? ObjectType;

		public double Eccentricity;

		public double SemiMajorAxis;

		public double LongitudeOfAscendingNode;

		public double ArgumentOfPeriapsis;

		public double Inclination;

		public double SolarSystemPeriapsisTime;

		public static OrbitData FromOrbit(OrbitParameters orbit)
		{
			return new OrbitData
			{
				ParentGUID = orbit.Parent.Guid,
				Eccentricity = orbit.Eccentricity,
				SemiMajorAxis = orbit.SemiMajorAxis,
				Inclination = orbit.Inclination,
				ArgumentOfPeriapsis = orbit.ArgumentOfPeriapsis,
				LongitudeOfAscendingNode = orbit.LongitudeOfAscendingNode,
				SolarSystemPeriapsisTime = orbit.SolarSystemTimeAtPeriapsis
			};
		}

		public void InitialiseOrbit(OrbitParameters orbit, OrbitParameters parentOrbit, double solarSystemTime)
		{
			orbit.InitFromElements(parentOrbit, -1.0, -1.0, -1.0, Eccentricity, SemiMajorAxis, Inclination, ArgumentOfPeriapsis, LongitudeOfAscendingNode, solarSystemTime - SolarSystemPeriapsisTime, solarSystemTime);
		}
	}
}
