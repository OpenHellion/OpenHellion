using OpenHellion.Data;
using ZeroGravity.Objects;
using OpenHellion.Network.Messages;
using OpenHellion.Network;

namespace ZeroGravity;

public class PersistenceObjectDataRespawnObject : PersistenceObjectData
{
	public short ItemID;

	public long ParentGUID;

	public SpaceObjectType ParentType;

	public float[] Position;

	public float[] Rotation;

	public int? AttachPointID;

	public DynamicObjectAuxData AuxData;

	public float RespawnTime;

	public double Timer;
}
