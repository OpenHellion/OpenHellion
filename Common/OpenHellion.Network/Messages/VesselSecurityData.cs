using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselSecurityData
	{
		public string VesselName;

		public List<VesselSecurityAuthorizedPerson> AuthorizedPersonel;
	}
}
