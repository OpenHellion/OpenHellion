using System;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Conditional = System.Diagnostics.ConditionalAttribute;

namespace OpenHellion.Diagnostics
{
	public static partial class DiagnosticsLog
	{
		[AutoStaticsCleanup]
		private static StreamWriter _log = null;

		[AutoStaticsCleanup]
		private static int _frameOfLastRecorderDump = -1;

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void Write(string message)
		{
			_log ??= new StreamWriter(Path.Combine(Application.persistentDataPath,
				$"Diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.log")) { AutoFlush = true };
			_log.WriteLine($"{DateTime.UtcNow:HH:mm:ss.ffff} f{Time.frameCount} {message}");
		}

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void Assert(bool condition, string message)
		{
			if (condition)
			{
				return;
			}

			Debug.LogError("Assertion failed: " + message);
			Write("assertion failed: " + message);
			if (_frameOfLastRecorderDump != Time.frameCount)
			{
				_frameOfLastRecorderDump = Time.frameCount;
				FlightRecorder.WriteTo(line => Write("  " + line));
			}

			FlightRecorder.Record(FlightRecorder.FlightEventKind.AssertionFailed, 0, 0, message);
		}
	}
}
