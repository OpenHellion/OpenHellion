using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class AvailableSpawnPointsResponse : NetworkData
	{
		public bool CanContinue;

		public List<SpawnPointDetails> SpawnPoints;
	}
}
