using System;
using System.Threading.Tasks;

namespace ZeroGravity;

public static class Extensions
{
	public static void Invoke(Action continuationFunction, double time)
	{
		Task delay = Task.Delay(TimeSpan.FromSeconds(time)).ContinueWith(delegate
		{
			Task.Run(continuationFunction);
		});
	}

	public static bool IsNullOrEmpty(this string val)
	{
		return string.IsNullOrEmpty(val);
	}
}
