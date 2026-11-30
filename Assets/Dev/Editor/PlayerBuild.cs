using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Nekuzaky.Adder.Dev
{
    /// <summary>
    /// Builds the demo as a Windows player, for Tools/Smoke.ps1: SC_Boot first, then every other demo scene.
    /// ADDER_BUILD_DIR is the output folder, ADDER_BUILD_RELEASE=1 makes a release build (development otherwise).
    /// </summary>
    public static class PlayerBuild
    {
        #region Main API

        public static void Run()
        {
            var folder = System.Environment.GetEnvironmentVariable("ADDER_BUILD_DIR");
            if (string.IsNullOrEmpty(folder)) folder = Path.GetFullPath("Build");
            var release = System.Environment.GetEnvironmentVariable("ADDER_BUILD_RELEASE") == "1";

            var scenes = Directory.GetFiles("Assets/Demo/Scenes", "*.unity")
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => path.EndsWith("SC_Boot.unity") ? 0 : 1)
                .ThenBy(path => path, System.StringComparer.Ordinal)
                .ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, "AdderDemo.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = release ? BuildOptions.None : BuildOptions.Development,
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[Adder] Player build {summary.result}: {scenes.Length} scenes, {summary.totalErrors} errors, {summary.totalWarnings} warnings, {summary.totalSize / (1024 * 1024)} MB, {(release ? "release" : "development")}, {options.locationPathName}");
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        #endregion
    }
}
