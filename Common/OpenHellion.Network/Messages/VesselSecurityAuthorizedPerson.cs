using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselSecurityAuthorizedPerson
	{
		public AuthorizedPersonRank Rank;

		public string PlayerId;

		public string Name;
	}
}
