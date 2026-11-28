using System.Collections.Generic;

namespace OpenHellion.Data
{
	public class ServerCollisionData : ISceneData
	{
		public List<PrimitiveColliderData> PrimitiveCollidersData;

		public List<MeshData> MeshCollidersData;
	}
}
