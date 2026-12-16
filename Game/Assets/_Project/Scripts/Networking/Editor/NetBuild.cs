using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WaterWar.Networking.Editor
{
    /// <summary>
    /// Build the Linux dedicated server and development client for the NetSpike scene.
    /// Use -executeMethod; override the output folder with -buildPath &lt;dir&gt;.
    /// </summary>
    public static class NetBuild
    {
        private const string ScenePath = "Assets/_Project/Scenes/NetSpike.unity";

        [MenuItem("WaterWar/Networking/Build Linux Server")]
        public static void BuildLinuxServer()
        {
            Build("LinuxServer", "NetSpikeServer.x86_64", StandaloneBuildSubtarget.Server, BuildOptions.None);
        }

        [MenuItem("WaterWar/Networking/Build Linux Client")]
        public static void BuildLinuxClient()
        {
            Build("LinuxClient", "NetSpikeClient.x86_64", StandaloneBuildSubtarget.Player, BuildOptions.Development);
        }

        private static void Build(string folder, string executable, StandaloneBuildSubtarget subtarget, BuildOptions options)
        {
            int exitCode = 1;
            StandaloneBuildSubtarget previousSubtarget = EditorUserBuildSettings.standaloneBuildSubtarget;
            try
            {
                NamedBuildTarget named = subtarget == StandaloneBuildSubtarget.Server ? NamedBuildTarget.Server : NamedBuildTarget.Standalone;
                ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(named);
                if (backend != ScriptingImplementation.Mono2x)
                    throw new InvalidOperationException($"Scripting backend for {named.TargetName} is {backend}, expected Mono2x. Not changing it.");

                EditorUserBuildSettings.standaloneBuildSubtarget = subtarget;

                string outputDir = GetBuildPath() ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", folder));
                BuildPlayerOptions bpo = new()
                {
                    scenes = new[] { ScenePath },
                    locationPathName = Path.Combine(outputDir, executable),
                    target = BuildTarget.StandaloneLinux64,
                    subtarget = (int)subtarget,
                    options = options
                };

                BuildSummary summary = BuildPipeline.BuildPlayer(bpo).summary;
                Debug.Log($"NetBuild {folder}: result={summary.result}, size={summary.totalSize / (1024 * 1024)} MiB, time={summary.totalTime.TotalSeconds:0}s, errors={summary.totalErrors}, warnings={summary.totalWarnings}, output={outputDir}");
                exitCode = summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError($"NetBuild {folder} failed: {e}");
            }
            finally
            {
                EditorUserBuildSettings.standaloneBuildSubtarget = previousSubtarget;
            }

            if (Application.isBatchMode)
                EditorApplication.Exit(exitCode);
        }

        private static string GetBuildPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-buildPath")
                    continue;

                if (i + 1 >= args.Length)
                {
                    Debug.LogWarning("-buildPath needs a directory; using the default.");
                    return null;
                }

                // Resolve relative paths against the repo root, not the Unity project folder.
                string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                return Path.GetFullPath(args[i + 1], repoRoot);
            }
            return null;
        }
    }
}
