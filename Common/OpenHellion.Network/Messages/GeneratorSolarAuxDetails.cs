using ProtoBuf;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class GeneratorSolarAuxDetails : IAuxDetails
	{
		public float ExposureToSunlight;
	}
}
