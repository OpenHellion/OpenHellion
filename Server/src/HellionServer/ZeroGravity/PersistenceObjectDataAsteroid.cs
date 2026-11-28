using System.Collections.Generic;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity;

public class PersistenceObjectDataAsteroid : PersistenceObjectData
{
	public OrbitData OrbitData;

	public string Name;

	public string Tag;

	public GameScenes.SceneId SceneID;

	public bool IsAlwaysVisible;

	public double[] Rotation;

	public double[] AngularVelocity;

	public List<AsteroidMiningPointDetails> MiningPoints;
}
