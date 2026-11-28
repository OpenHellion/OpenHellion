using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class DisposableHackingToolStats : DynamicObjectStats
	{
		public bool? Use;
	}
}
