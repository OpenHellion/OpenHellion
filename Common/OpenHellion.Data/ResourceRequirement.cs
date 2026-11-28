using System;

namespace OpenHellion.Data
{
	[Serializable]
	public class ResourceRequirement : ISceneData
	{
		public DistributionSystemType ResourceType;

		public float Nominal;

		public float Standby;
	}
}
