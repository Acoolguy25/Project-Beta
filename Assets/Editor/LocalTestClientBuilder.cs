// Builds a Linux development client for local multiplayer tests (for example a second racer next
// to the client Editor, in a cloud container where a third Editor does not fit in memory).
//
// The build joins a local server directly when it runs with PROJECT_BETA_DIRECT_CONNECTION=1 (see
// NetworkSettings.ConfigureLocalDirectConnection for the other variables). Only MainMenu and the
// chosen universe's scenes go in, so the build stays small and quick.
//
// Batch mode:
//   Unity -batchmode -quit -projectPath . -executeMethod LocalTestClientBuilder.BuildFromCommandLine \
//         -testUniverse obby -testOutput Builds/LinuxTestClient
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class LocalTestClientBuilder {
    const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    const string DefaultOutput = "Builds/LinuxTestClient";
    static readonly string[] ClientDefines = { "UNITY_CLIENT" };

    [MenuItem("Ryan/Testing/Build Linux Test Client (Obby)")]
    static void BuildObbyFromMenu() => Build("obby", DefaultOutput);

    public static void BuildFromCommandLine() {
        string universe = ReadArgument("-testUniverse") ?? "obby";
        string output = ReadArgument("-testOutput") ?? DefaultOutput;
        bool ok = Build(universe, output);
        if (Application.isBatchMode)
            EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool Build(string universe, string outputFolder) {
        string universeFolder = $"/UniverseData/{universe}/";
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled && (s.path == MainMenuScene || s.path.Contains(universeFolder)))
            .Select(s => s.path)
            .ToArray();
        if (!scenes.Contains(MainMenuScene) || scenes.Length < 2) {
            Debug.LogError($"[LocalTestClientBuilder] No scenes for universe '{universe}' in the build settings.");
            return false;
        }

        var options = new BuildPlayerOptions {
            scenes = scenes,
            locationPathName = Path.Combine(outputFolder, "ProjectBetaClient.x86_64"),
            target = BuildTarget.StandaloneLinux64,
            subtarget = (int)StandaloneBuildSubtarget.Player,
            options = BuildOptions.Development,
            extraScriptingDefines = ClientDefines,
        };
        Debug.Log($"[LocalTestClientBuilder] Building {universe} test client: {string.Join(", ", scenes)}");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        bool ok = report.summary.result == BuildResult.Succeeded;
        Debug.Log($"[LocalTestClientBuilder] {report.summary.result} in {report.summary.totalTime}, {report.summary.totalSize / (1024 * 1024)} MB at {options.locationPathName}");
        return ok;
    }

    static string ReadArgument(string name) {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
#endif
