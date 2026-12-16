using System.Collections.Generic;
using OpenHellion.Data;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;

namespace ZeroGravity;

public class PersistenceObjectDataPlayer : PersistenceObjectData
{
	public class LastKnownVesselData
	{
		public long VesselGuid;

		public long SpawnRuleId;

		public OrbitData LastKnownOrbit;

		public double LastKnownSignature;
	}

	public long FakeGUID;

	public long ParentGUID;

	public SpaceObjectType ParentType;

	public double[] ParentPosition;

	public double[] ParentVelocity;

	public double[] LocalPosition;

	public double[] LocalRotation;

	public bool IsAlive;

	public string DisplayName;

	public string Username;

	public string PlayerId;

	public Gender Gender;

	public byte HeadType;

	public byte HairType;

	public float Health;

	public float MaxHealth;

	public CharacterAnimationData AnimationData;

	public int AnimationStatsMask;

	public double[] Velocity;

	public double[] AngularVelocity;

	public int? CurrentRoomID;

	public float CoreTemperature;

	public List<PersistenceObjectData> ChildObjects;

	public List<QuestDetails> Quests;

	public List<ItemCompoundType> Blueprints;

	public List<LastKnownVesselData> LastKnownVessels;
}
