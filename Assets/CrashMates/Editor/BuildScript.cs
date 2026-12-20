using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrashMates.EditorTools
{
    /// <summary>
    /// Builds the game from the command line (GitHub Actions / GameCI calls Build()).
    /// The game builds itself at runtime, so the only scene is an empty one, created here if missing.
    /// </summary>
    public static class BuildScript
    {
        public const string ScenePath = "Assets/CrashMates/Scenes/Main.unity";

        [MenuItem("Two Brains One Dummy/Create or open the main scene")]
        public static void OpenMainScene()
        {
            EnsureScene();
            EditorSceneManager.OpenScene(ScenePath);
        }

        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "ForgeFrame";
            PlayerSettings.productName = "Two Brains, One Dummy";
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
        }

        /// <summary>Entry point for CI. Reads -customBuildPath (GameCI) or -buildPath.</summary>
        public static void Build()
        {
            string path = Arg("-customBuildPath") ?? Arg("-buildPath");
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string targetArg = Arg("-buildTarget") ?? Arg("-customBuildTarget");
            if (!string.IsNullOrEmpty(targetArg) && Enum.TryParse(targetArg, true, out BuildTarget parsed)) target = parsed;
            if (string.IsNullOrEmpty(path))
                path = target == BuildTarget.WebGL ? "Builds/WebGL/CrashMates" : "Builds/Windows/CrashMates.exe";

            Debug.Log($"[CrashMates] Building {target} to {path}");
            EnsureScene();
            ConfigurePlayer();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[CrashMates] Result: {summary.result}, {summary.totalErrors} errors, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime}");
            if (summary.result != BuildResult.Succeeded)
            {
                foreach (var step in report.steps)
                    foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                        Debug.LogError("[CrashMates] " + m.content);
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.Exit(0);
        }

        [MenuItem("Two Brains One Dummy/Build Windows")]
        static void BuildWindowsMenu() => BuildLocal(BuildTarget.StandaloneWindows64, "Builds/Windows/CrashMates.exe");

        [MenuItem("Two Brains One Dummy/Build Web")]
        static void BuildWebMenu() => BuildLocal(BuildTarget.WebGL, "Builds/WebGL/CrashMates");

        static void BuildLocal(BuildTarget target, string path)
        {
            EnsureScene();
            ConfigurePlayer();
            BuildPipeline.BuildPlayer(new[] { ScenePath }, path, target, BuildOptions.None);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
