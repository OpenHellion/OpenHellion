using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class GeneratorDetails
	{
		public int InSceneID;

		public SystemStatus Status;

		public SystemSecondaryStatus SecondaryStatus;

		public float Output;

		public float MaxOutput;

		public float OutputRate;

		public float InputFactor;

		public float PowerInputFactor;

		public IAuxDetails AuxDetails;

		public bool AutoRestart;

		public string DebugInfo;
	}
}
