using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class SpawnPointDetails
	{
		public string Name;

		public bool IsPartOfCrew;

		public SpawnSetupType SpawnSetupType;

		public long SpawnPointParentID;

		public List<string> PlayersOnShip;
	}
}
