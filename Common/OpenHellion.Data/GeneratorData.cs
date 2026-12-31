using System.Collections.Generic;

namespace OpenHellion.Data
{
	public class GeneratorData : ISceneData
	{
		public int InSceneID;

		public GeneratorType Type;

		public float PowerUpTime;

		public float CoolDownTime;

		public bool AutoReactivate;

		public float NominalOutput;

		public float OutputRate;

		public SystemStatus Status;

		public ResourceRequirement[] ResourceRequirements;

		public SystemSpawnSettings[] SpawnSettings;

		public List<int> MachineryPartSlots;

		public List<int> ResourceContainers;

		public SystemAuxData AuxData;
	}
}
