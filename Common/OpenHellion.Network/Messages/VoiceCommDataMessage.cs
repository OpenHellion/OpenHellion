using System.Collections.Generic;
using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VoiceCommDataMessage : NetworkData, ISteamP2PMessage
	{
		public long SourceGUID;

		public bool IsRadioComm;

		public List<byte[]> AudioPackets;
	}
}
