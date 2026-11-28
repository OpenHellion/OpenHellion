using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class UpdateVesselDataMessage : NetworkData
	{
		public List<VesselDataUpdate> VesselsDataUpdate;
	}
}
