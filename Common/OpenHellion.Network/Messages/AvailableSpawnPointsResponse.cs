using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class AvailableSpawnPointsResponse : NetworkData
	{
		public List<SpawnPointDetails> SpawnPoints;
	}
}
