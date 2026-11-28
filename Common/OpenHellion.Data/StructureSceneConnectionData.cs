
namespace OpenHellion.Data
{
	public class StructureSceneConnectionData
	{
		public enum ConnectionType
		{
			AltCorp_Connection1 = 100,
			ScienceCorp_Connection1 = 200,
			ScienceCorp_Connection2 = 201
		}

		public int InSceneID;

		public ConnectionType Type;

		public bool IsOut;

		public float[] Position;
	}
}
