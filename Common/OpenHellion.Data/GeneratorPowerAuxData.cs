namespace OpenHellion.Data
{
	public class GeneratorPowerAuxData : SystemAuxData
	{
		public float ResponseTime;

		public override SystemAuxDataType AuxDataType
		{
			get { return SystemAuxDataType.PowerGenerator; }
		}
	}
}
