using System.Collections.Generic;
using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class ResourceContainerDetails
	{
		public int InSceneID;

		public List<CargoResourceData> Resources;

		public float QuantityChangeRate;

		public float Output;

		public float OutputRate;

		public bool IsInUse;

		public IAuxDetails AuxDetails;
	}
}
