using System.Collections.Generic;
using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class UpdateBlueprintsMessage : NetworkData
	{
		public List<ItemCompoundType> Blueprints;
	}
}
