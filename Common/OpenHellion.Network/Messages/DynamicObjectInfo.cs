using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public struct DynamicObjectInfo
	{
		public long GUID;

		public DynamicObjectStats Stats;

		public DynamicObjectAttachData AttachData;
	}
}
