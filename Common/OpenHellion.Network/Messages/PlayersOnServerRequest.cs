using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class PlayersOnServerRequest : NetworkData
	{
		public VesselObjectID SpawnPointID;

		public VesselObjectID SecuritySystemID;
	}
}
