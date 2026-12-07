using System;

namespace OpenHellion.Utility
{
	public static class PivotGuid
	{
		public static long FromChildGuid(long childGuid)
		{
			if (childGuid <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(childGuid), childGuid, "Only a generated guid can have a pivot.");
			}

			return -childGuid;
		}
	}
}
