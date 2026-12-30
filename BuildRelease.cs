// BuildRelease.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see <https://www.gnu.org/licenses/>.

using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

string repositoryRoot = GetScriptDirectory();
string clientProject = Path.Combine(repositoryRoot, "Client");
string serverProject = Path.Combine(repositoryRoot, "Server", "src", "HellionServer", "HellionServer.csproj");
string soundBankSource = Path.Combine(clientProject, "WwiseProject", "GeneratedSoundBanks");

(string Name, string UnityBuildTarget, string UnityModule, string WwisePlatform, string ClientExecutable, string DotnetOperatingSystem, string[] ServerArchitectures)[] platforms =
[
	("windows", "Win64", "WindowsStandaloneSupport", "Windows", "HELLION.exe", "win", ["x64"]),
	("linux", "Linux64", "LinuxStandaloneSupport", "Linux", "HELLION.x86_64", "linux", ["x64", "arm64"])
];

const string helpMenu = """
	Builds release archives of the client and server into Builds/<version>.

	Usage: dotnet run BuildRelease.cs <argument>

	  -windows   Windows x64 client and server
	  -linux     Linux x64 client, x64 server and ARM64 server
	  -both      Everything above
	""";

if (args.Length == 0)
{
	Console.WriteLine(helpMenu);
	return 1;
}

try
{
	string[] unknownArguments = args.Except(["-windows", "-linux", "-both"]).ToArray();
	if (unknownArguments.Length > 0)
	{
		throw new InvalidOperationException($"Unknown argument {string.Join(' ', unknownArguments)}.\n\n{helpMenu}");
	}

	var selectedPlatforms = platforms.Where(platform => args.Contains("-both") || args.Contains("-" + platform.Name)).ToArray();

	string version = ReadSetting(Path.Combine(clientProject, "ProjectSettings", "ProjectSettings.asset"), @"^  bundleVersion: (\S+)\s*$");
	string unityVersion = ReadSetting(Path.Combine(clientProject, "ProjectSettings", "ProjectVersion.txt"), @"^m_EditorVersion: (\S+)\s*$");
	string unityEditorDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Unity", "Hub", "Editor", unityVersion, "Editor");
	string unityExecutable = Path.Combine(unityEditorDirectory, "Unity.exe");

	List<string> problems = [];

	if (!File.Exists(unityExecutable))
	{
		problems.Add($"Unity {unityVersion} is not installed at {unityExecutable}.");
	}

	if (IsUnityProjectOpen(clientProject))
	{
		problems.Add("The project is open in the Unity editor. Close it first.");
	}

	foreach (var platform in selectedPlatforms)
	{
		if (!Directory.Exists(Path.Combine(unityEditorDirectory, "Data", "PlaybackEngines", platform.UnityModule)))
		{
			problems.Add($"Unity {unityVersion} lacks the {platform.UnityModule} module. Install it from Unity Hub.");
		}

		if (!File.Exists(Path.Combine(soundBankSource, platform.WwisePlatform, "Init.bnk")))
		{
			problems.Add($"No {platform.WwisePlatform} soundbanks in {soundBankSource}. Generate them in Wwise.");
		}
	}

	if (problems.Count > 0)
	{
		throw new InvalidOperationException(string.Join("\n", problems));
	}

	string outputDirectory = Path.Combine(repositoryRoot, "Builds", version);
	string stagingDirectory = Path.Combine(outputDirectory, "staging");
	if (Directory.Exists(stagingDirectory))
	{
		Directory.Delete(stagingDirectory, recursive: true);
	}

	Directory.CreateDirectory(outputDirectory);
	foreach (var platform in selectedPlatforms)
	{
		foreach (string archiveFromEarlierRun in Directory.GetFiles(outputDirectory, $"OpenHellion-*-{platform.Name}-*"))
		{
			File.Delete(archiveFromEarlierRun);
		}
	}

	Console.WriteLine($"Building {version} into {outputDirectory}");
	RunProcess("dotnet", ["clean", serverProject, "--configuration", "Release", "--nologo", "--verbosity", "quiet"]);

	foreach (var platform in selectedPlatforms)
	{
		foreach (string architecture in platform.ServerArchitectures)
		{
			string serverName = $"OpenHellion-Server-{version}-{platform.Name}-{architecture}";
			string serverDirectory = Path.Combine(stagingDirectory, serverName);
			Console.WriteLine($"Publishing {serverName}");
			RunProcess("dotnet", ["publish", serverProject, "--configuration", "Release", "--runtime", $"{platform.DotnetOperatingSystem}-{architecture}", "--self-contained", "true", $"-p:Version={version}", "-p:DebugType=none", "--output", serverDirectory, "--nologo", "-consoleLoggerParameters:ErrorsOnly"]);

			string? serverVersion = FileVersionInfo.GetVersionInfo(Path.Combine(serverDirectory, "HellionServer.dll")).ProductVersion?.Split('+')[0];
			if (serverVersion != version)
			{
				throw new InvalidOperationException($"{serverName} was built as version {serverVersion}, but the client version is {version}.");
			}

			File.Copy(Path.Combine(repositoryRoot, "LICENSE"), Path.Combine(serverDirectory, "LICENSE"));
			PackAndDelete(serverDirectory, outputDirectory, platform.Name, executableNames: ["HellionServer", "createdump"]);
		}
	}

	foreach (var platform in selectedPlatforms)
	{
		string clientName = $"OpenHellion-{version}-{platform.Name}-x64";
		string clientDirectory = Path.Combine(stagingDirectory, clientName);
		string clientExecutable = Path.Combine(clientDirectory, platform.ClientExecutable);
		string unityLog = Path.Combine(outputDirectory, $"unity-{platform.Name}.log");
		Directory.CreateDirectory(clientDirectory);

		Console.WriteLine($"Building {clientName}, log: {unityLog}");
		RunProcess(unityExecutable, ["-batchmode", "-quit", "-projectPath", clientProject, "-buildTarget", platform.UnityBuildTarget, "-executeMethod", "OpenHellion.Build.ReleasePlayerBuilder.BuildActiveTargetFromCommandLine", "-releasePlayerPath", clientExecutable, "-releaseVersion", version, "-logFile", unityLog]);

		if (!File.Exists(clientExecutable))
		{
			throw new InvalidOperationException($"Unity reported success but did not create {clientExecutable}. See {unityLog}.");
		}

		if (platform.UnityBuildTarget == "Win64")
		{
			using PEReader executableReader = new(File.OpenRead(clientExecutable));
			if (executableReader.PEHeaders.CoffHeader.Machine != Machine.Amd64)
			{
				throw new InvalidOperationException($"{clientExecutable} is {executableReader.PEHeaders.CoffHeader.Machine}, not x64. Set the architecture to Intel 64-bit in Unity's build window.");
			}
		}

		string builtSoundBanks = Path.Combine(clientDirectory, "HELLION_Data", "StreamingAssets", "Audio", "GeneratedSoundBanks", platform.WwisePlatform);
		foreach (string sourceBank in Directory.GetFiles(Path.Combine(soundBankSource, platform.WwisePlatform), "*.bnk"))
		{
			FileInfo builtBank = new(Path.Combine(builtSoundBanks, Path.GetFileName(sourceBank)));
			if (!builtBank.Exists || builtBank.Length != new FileInfo(sourceBank).Length)
			{
				throw new InvalidOperationException($"Soundbank {builtBank.FullName} is missing or incomplete in the build. See {unityLog}.");
			}
		}

		File.Copy(Path.Combine(repositoryRoot, "LICENSE"), Path.Combine(clientDirectory, "LICENSE"));
		File.Copy(Path.Combine(clientProject, "Properties.ini"), Path.Combine(clientDirectory, "Properties.ini"));
		File.Copy(Path.Combine(clientProject, "steam_appid.txt"), Path.Combine(clientDirectory, "steam_appid.txt"));
		PackAndDelete(clientDirectory, outputDirectory, platform.Name, executableNames: [platform.ClientExecutable]);
	}

	Directory.Delete(stagingDirectory, recursive: true);

	Console.WriteLine($"\nFinished {version}:");
	foreach (var platform in selectedPlatforms)
	{
		foreach (string archive in Directory.GetFiles(outputDirectory, $"OpenHellion-*-{platform.Name}-*"))
		{
			Console.WriteLine($"  {Path.GetFileName(archive)}  {new FileInfo(archive).Length / 1048576.0:F0} MB");
		}
	}

	return 0;
}
catch (Exception exception)
{
	Console.Error.WriteLine("\nBUILD FAILED\n" + (exception is InvalidOperationException ? exception.Message : exception.ToString()));
	return 1;
}

static string GetScriptDirectory([CallerFilePath] string scriptPath = "")
{
	return Path.GetDirectoryName(scriptPath)!;
}

static string ReadSetting(string settingsFile, string pattern)
{
	Match match = Regex.Match(File.ReadAllText(settingsFile), pattern, RegexOptions.Multiline);
	return match.Success ? match.Groups[1].Value : throw new InvalidOperationException($"Could not find {pattern} in {settingsFile}.");
}

static bool IsUnityProjectOpen(string clientProject)
{
	string lockFile = Path.Combine(clientProject, "Temp", "UnityLockfile");
	if (!File.Exists(lockFile))
	{
		return false;
	}

	try
	{
		using FileStream exclusiveAccess = File.Open(lockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
		return false;
	}
	catch (IOException)
	{
		return true;
	}
}

static void RunProcess(string executable, string[] arguments)
{
	using Process process = Process.Start(new ProcessStartInfo(executable, arguments))!;
	process.WaitForExit();
	if (process.ExitCode != 0)
	{
		throw new InvalidOperationException($"{executable} {string.Join(' ', arguments)} exited with code {process.ExitCode}.");
	}
}

static void PackAndDelete(string sourceDirectory, string outputDirectory, string operatingSystem, string[] executableNames)
{
	string rootName = Path.GetFileName(sourceDirectory);
	string[] files = Directory.GetFiles(sourceDirectory, "*", SearchOption.AllDirectories)
		.Where(file => !file.Contains("DoNotShip") && !file.Contains("ButDontShipIt"))
		.Where(file => Path.GetExtension(file) != ".pdb")
		.Where(file => !file.Contains("GeneratedSoundBanks") || Path.GetExtension(file) is ".bnk" or ".wem")
		.ToArray();

	if (operatingSystem == "windows")
	{
		using ZipArchive zip = ZipFile.Open(Path.Combine(outputDirectory, rootName + ".zip"), ZipArchiveMode.Create);
		foreach (string file in files)
		{
			zip.CreateEntryFromFile(file, rootName + "/" + Path.GetRelativePath(sourceDirectory, file).Replace('\\', '/'));
		}
	}
	else
	{
		const UnixFileMode readableFile = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
		const UnixFileMode executableFile = readableFile | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

		using FileStream archiveStream = File.Create(Path.Combine(outputDirectory, rootName + ".tar.gz"));
		using GZipStream compressedStream = new(archiveStream, CompressionLevel.Optimal);
		using TarWriter tar = new(compressedStream);
		foreach (string file in files)
		{
			using FileStream content = File.OpenRead(file);
			tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, rootName + "/" + Path.GetRelativePath(sourceDirectory, file).Replace('\\', '/'))
			{
				DataStream = content,
				Mode = executableNames.Contains(Path.GetFileName(file)) ? executableFile : readableFile,
				ModificationTime = File.GetLastWriteTimeUtc(file)
			});
		}
	}

	Directory.Delete(sourceDirectory, recursive: true);
}
