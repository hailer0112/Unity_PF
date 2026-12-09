using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Storybook.EditorTools
{
    // Release build of the scenes enabled in Build Profiles, into Builds/Taleblight-Win64.
    // Menu: Storybook/Build Windows, or batch mode: -executeMethod Storybook.EditorTools.WindowsBuild.Run
    public static class WindowsBuild
    {
        const string Folder = "Builds/Taleblight-Win64";

        [MenuItem("Storybook/Build Windows")]
        public static void Run()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(Folder, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[WindowsBuild] {report.summary.result}: {report.summary.totalErrors} errors, " +
                $"{report.summary.totalSize / (1024f * 1024f):0.0} MB, {report.summary.totalTime}");

            // Debug symbols folder that Unity says not to ship.
            foreach (string dir in Directory.GetDirectories(Folder, "*_BackUpThisFolder_ButDontShipItWithYourGame"))
                Directory.Delete(dir, true);
            foreach (string dir in Directory.GetDirectories(Folder, "*_BurstDebugInformation_DoNotShip"))
                Directory.Delete(dir, true);

            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
