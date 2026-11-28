using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PlayerSpawnRequest : NetworkData
	{
		public SpawnSetupType SpawnSetupType;

		public long SpawnPointParentId;
	}
}
