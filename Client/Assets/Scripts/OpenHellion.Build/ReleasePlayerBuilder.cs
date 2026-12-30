// ReleasePlayerBuilder.cs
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

using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace OpenHellion.Build
{
	public static class ReleasePlayerBuilder
	{
		public static void BuildActiveTargetFromCommandLine()
		{
			string playerPath = ReadCommandLineArgument("-releasePlayerPath");
			string releaseVersion = ReadCommandLineArgument("-releaseVersion");
			if (PlayerSettings.bundleVersion != releaseVersion)
			{
				throw new BuildFailedException($"The client version is {PlayerSettings.bundleVersion}, but the server was built as {releaseVersion}.");
			}

			PlayerSettings.SetManagedCodeVariant(NamedBuildTarget.Standalone, ManagedCodeVariant.Checked);
			AkPluginActivator.ActivateRelease();

			BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
				locationPathName = playerPath,
				target = EditorUserBuildSettings.activeBuildTarget,
				targetGroup = BuildTargetGroup.Standalone,
				subtarget = (int)StandaloneBuildSubtarget.Player,
				options = BuildOptions.CompressWithLz4HC
			});

			if (report.summary.result != BuildResult.Succeeded)
			{
				throw new BuildFailedException($"{report.summary.platform} build ended as {report.summary.result} with {report.summary.totalErrors} errors.");
			}
		}

		private static string ReadCommandLineArgument(string argumentName)
		{
			string[] arguments = Environment.GetCommandLineArgs();
			int argumentIndex = Array.IndexOf(arguments, argumentName);
			if (argumentIndex < 0 || argumentIndex + 1 >= arguments.Length)
			{
				throw new BuildFailedException($"Missing command line argument {argumentName} <value>.");
			}

			return arguments[argumentIndex + 1];
		}
	}
}
