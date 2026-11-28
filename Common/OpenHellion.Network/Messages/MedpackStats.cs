using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class MedpackStats : DynamicObjectStats
	{
		public bool? Use;
	}
}
