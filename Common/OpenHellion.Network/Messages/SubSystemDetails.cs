using ProtoBuf;
using OpenHellion.Data;

namespace OpenHellion.Network.Messages
{
	[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
	public class SubSystemDetails
	{
		public int InSceneID;

		public SystemStatus Status;

		public SystemSecondaryStatus SecondaryStatus;

		public float OperationRate;

		public float InputFactor;

		public float PowerInputFactor;

		public IAuxDetails AuxDetails;

		public bool AutoRestart;

		public string DebugInfo;
	}
}
