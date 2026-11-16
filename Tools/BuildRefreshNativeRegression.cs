using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OutBuild
{
    // Disposable project only: verify Unity actually discovers the pause callback.
    public sealed class BuildRefreshNativeObserver : IPreprocessBuildWithReport
    {
        public static bool Seen, Reject;
        public int callbackOrder { get { return int.MinValue + 1; } }
        public void OnPreprocessBuild(BuildReport report)
        {
            Seen = true;
            if (!BuildRefreshPause.IsPaused) throw new Exception("Build callback did not pause discovery");
            if (Reject) throw new BuildFailedException("Expected validation build rejection");
        }
    }
    public static class BuildRefreshNativeRegression
    {
        public static void Run()
        {
            try
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Camera", typeof(Camera));
                EditorSceneManager.SaveScene(scene, "Assets/BuildRefreshScene.unity");
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/BuildRefreshScene.unity", true) };
                var preset = new BuildPreset { name = "PauseValidation", namingTemplate = "pause-test" };
                string output = Path.Combine(BuildStorage.Root, "NativeBuild");
                var result = BuildJobs.Build(preset, "1.0", 1, false, output, new string[0]);
                if (result.result != "Succeeded" || !BuildRefreshNativeObserver.Seen || BuildRefreshPause.IsPaused)
                    throw new Exception("BuildJobs success did not release pause");
                Debug.Log("BUILD_REFRESH_NATIVE_SUCCESS_PASS");
                BuildRefreshNativeObserver.Seen = false;
                BuildRefreshNativeObserver.Reject = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { "Assets/BuildRefreshScene.unity" }, target = EditorUserBuildSettings.activeBuildTarget,
                    locationPathName = Path.Combine(output, "expected-rejection.exe") });
                if (!BuildRefreshNativeObserver.Seen || report.summary.result == BuildResult.Succeeded)
                    throw new Exception("Expected native build rejection was not observed");
                EditorApplication.delayCall += () => {
                    if (BuildRefreshPause.IsPaused) { Debug.LogError("Native failure stranded discovery pause"); EditorApplication.Exit(1); }
                    else { Debug.Log("BUILD_REFRESH_NATIVE_FAILURE_RECOVERY_PASS"); EditorApplication.Exit(0); }
                };
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
