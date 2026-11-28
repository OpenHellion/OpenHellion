using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class VesselRequest : NetworkData
	{
		public long GUID;

		public float Time;

		public GameScenes.SceneId RescueShipSceneID;

		public string RescueShipTag;
	}
}
