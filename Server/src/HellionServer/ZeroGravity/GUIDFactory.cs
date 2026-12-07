using System;

namespace ZeroGravity;

public static class GUIDFactory
{
	private static Random rand = new Random();

	public static long NextLongRandom(long min, long max)
	{
		byte[] buf = new byte[8];
		rand.NextBytes(buf);
		long longRand = BitConverter.ToInt64(buf, 0);
		return System.Math.Abs(longRand % (max - min)) + min;
	}

	public static long NextGuid()
	{
		long newGUID;
		do
		{
			newGUID = NextLongRandom(1000L, long.MaxValue);
		}
		while (Server.Instance.DoesObjectExist(newGUID));
		return newGUID;
	}

	public static long PlayerIdToGuid(Guid playerId)
	{
		long guid = BitConverter.ToInt64(playerId.ToByteArray(), 0) & long.MaxValue;
		return guid == 0 ? 1 : guid;
	}
}
