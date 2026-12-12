using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

public static class Debug
{
	internal static string OutputDir = "";

	public const string TimestampFormat = "HH:mm:ss.ffff";

	private static readonly BlockingCollection<(DateTime Time, string Message)> StateLogQueue = new();

	public static void Initialize()
	{
		string fileName = OutputDir + "server.log";
		try
		{
			foreach (string logName in new[] { "server", "state" })
			{
				if (File.Exists(OutputDir + logName + ".log"))
				{
					File.Move(OutputDir + logName + ".log", OutputDir + logName + "_old.log", true);
				}
			}
		}
		catch
		{
			// ignored
		}

		Trace.Listeners.Clear();

		ConsoleTraceListener consoleListener = new ConsoleTraceListener(useErrorStream: false)
		{
			TraceOutputOptions = TraceOptions.Callstack
		};
		Trace.Listeners.Add(consoleListener);

		TextWriterTraceListener writerListener = new TextWriterTraceListener(new StreamWriter(fileName, append: false))
		{
			TraceOutputOptions = TraceOptions.Callstack
		};
		Trace.Listeners.Add(writerListener);

		Trace.AutoFlush = true;

#if DEBUG
		new Thread(WriteStateLoop) { IsBackground = true, Name = "State log writer" }.Start();
#endif
	}

	[Conditional("DEBUG")]
	public static void State(string message)
	{
		StateLogQueue.Add((DateTime.UtcNow, message));
	}

	private static void WriteStateLoop()
	{
		StreamWriter stateLog = new StreamWriter(OutputDir + "state.log", append: false);
		foreach ((DateTime time, string message) in StateLogQueue.GetConsumingEnumerable())
		{
			stateLog.WriteLine(time.ToString(TimestampFormat) + " " + message);
			if (StateLogQueue.Count == 0)
			{
				stateLog.Flush();
			}
		}
	}

	public static string Callers(int skipFrames)
	{
		return string.Join(" < ", new StackTrace(skipFrames + 1).GetFrames().Take(4)
			.Select(m => m.GetMethod() is { Name: "MoveNext" } method ? method.DeclaringType?.Name : m.GetMethod()?.Name));
	}

	public static void Destroy()
	{
		Trace.Listeners.Clear();
	}

	private static void Write(string message, string category)
	{
		try
		{
			Trace.WriteLine(DateTime.UtcNow.ToString(TimestampFormat + " - " ) + message, category);
		}
		catch
		{
			// ignored
		}
	}

	private static string GetString(object value)
	{
		return value != null ? value.ToString() : "NULL";
	}

	[Conditional("DEBUG")]
	[Conditional("SHOW_ALL_LOGS")]
	public static void Log(string message)
	{
		Write(message, "Debug");
	}

	[Conditional("DEBUG")]
	[Conditional("SHOW_ALL_LOGS")]
	public static void LogFormat(string message, params object[] args)
	{
		Log(string.Format(message, args));
	}

	[Conditional("DEBUG")]
	[Conditional("SHOW_ALL_LOGS")]
	public static void Log(params object[] values)
	{
		if (values.Length == 1)
		{
			Log(GetString(values[0]));
		}
		else
		{
			Log(string.Join(" ", values));
		}
	}

	public static void UnformattedMessage(string message)
	{
		Trace.WriteLine(message);
	}

	public static void LogInfo(string message)
	{
		Write(message, "Info");
	}

	public static void LogInfoFormat(string message, params object[] values)
	{
		LogInfo(string.Format(message, values));
	}

	public static void LogInfo(params object[] values)
	{
		if (values.Length == 1)
		{
			LogInfo(GetString(values[0]));
		}
		else
		{
			LogInfo(string.Join(" ", values));
		}
	}

	public static void LogWarning(string message)
	{
		Write(message, "Warning");
	}

	public static void LogWarningFormat(string message, params object[] values)
	{
		LogWarning(string.Format(message, values));
	}

	public static void LogWarning(params object[] values)
	{
		if (values.Length == 1)
		{
			LogWarning(GetString(values[0]));
		}
		else
		{
			LogWarning(string.Join(" ", values));
		}
	}

	public static void LogError(string message)
	{
		Write(message, "Error");
	}

	public static void LogErrorFormat(string message, params object[] values)
	{
		LogError(string.Format(message, values));
	}


	public static void LogError(params object[] values)
	{
		if (values.Length == 1)
		{
			LogError(GetString(values[0]));
		}
		else
		{
			LogError(string.Join(" ", values));
		}
	}

	public static void LogException(Exception ex)
	{
		Write(ex.ToString(), "Exception");
	}

	/// <summary>
	/// 	When condition is false, log a failure naming the callers.
	/// </summary>
	/// <param name="condition">Condition to assert</param>
	[Conditional("DEBUG")]
	public static void Assert(bool condition)
	{
		if (!condition)
		{
			Write($"Assertion failed in {Callers(1)}.", "Fail");
		}
	}

	/// <summary>
	/// 	When condition is false, log the provided message.
	/// </summary>
	/// <param name="condition">Condition to check.</param>
	/// <param name="message">Message to log on fail.</param>
	[Conditional("DEBUG")]
	public static void Assert(bool condition, string message)
	{
		if (!condition)
		{
			Write(message, "Fail");
		}
	}
}
