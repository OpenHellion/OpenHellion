using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ShotData
	{
		public enum HitBoxType
		{
			None = -1,
			Head = 0,
			Torso = 1,
			Arms = 2,
			Legs = 3,
			Abdomen = 4
		}

		public float[] Position;

		public float[] Orientation;

		public long parentGUID;

		public SpaceObjectType parentType;

		public float Range;

		public HitBoxType colliderType;

		public bool IsMeleeAttack;
	}
}
