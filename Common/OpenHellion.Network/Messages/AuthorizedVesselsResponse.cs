using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class AuthorizedVesselsResponse : NetworkData
	{
		public long[] GUIDs;
	}
}
