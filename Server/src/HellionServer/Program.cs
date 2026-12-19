using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenHellion;
using OpenHellion.Math;
using OpenHellion.Utility;
using ZeroGravity;

public static class Program
{
	public static readonly CancellationTokenSource CancelToken = new CancellationTokenSource();

	private static void ProcessExit(object sender, EventArgs e)
	{
		Debug.Log("Exiting safely...");
		CancelToken.Cancel();
		Server.IsRunning = false;
		if (Server.PersistenceSaveInterval > 0.0)
		{
			Server.SavePersistenceDataOnShutdown = true;
		}
		Server.MainLoopEnded.WaitOne(10000);
	}

	private static async Task<int> Main(string[] args)
	{
		// Exit handlers.
		AppDomain.CurrentDomain.ProcessExit += new EventHandler(ProcessExit);
		Console.CancelKeyPress += new ConsoleCancelEventHandler(ProcessExit);

		// Parse arguments.
		Server.InitProperties(args);

		// Enable debugger.
		Debug.OutputDir = Server.ConfigDir;
		Debug.Initialize();
		OrbitParameters.ReportInvalidState = message => Debug.Assert(false, message);

		Debug.Log("Starting server with args:", string.Join(" ", args));

		if (!File.Exists(Server.ConfigDir + "GameServer.ini"))
		{
			Debug.LogInfo("GameServer.ini not found in folder " + Server.ConfigDir);
			return -1;
		}

		CheckIniFields();

		AppDomain.CurrentDomain.UnhandledException += UnhandledExceptionHandler;
		// Start the server.
		Server server = new Server();
		HiResTime.Start();
		await server.MainLoop();
		HiResTime.Stop();
		return 0;
	}

	private static void CheckIniFields()
	{
		if (!Server.Properties.TryGetProperty<int>("game_port", out var _))
		{
			Debug.LogError("Missing or invalid 'game_port' field.");
			Environment.Exit(1);
		}
		if (!Server.Properties.TryGetProperty<int>("status_port", out var _))
		{
			Debug.LogError("Missing or invalid 'status_port' field.");
			Environment.Exit(1);
		}
	}

	private static void UnhandledExceptionHandler(object sender, UnhandledExceptionEventArgs args)
	{
		try
		{
			Debug.LogException((Exception)args.ExceptionObject);
		}
		catch
		{
			File.WriteAllText(Server.ConfigDir + "unhandled_exception.txt", ((Exception)args.ExceptionObject).Message + ", " + ((Exception)args.ExceptionObject).StackTrace);
		}
	}
}
