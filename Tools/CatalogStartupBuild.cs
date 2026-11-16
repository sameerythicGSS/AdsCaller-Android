using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CatalogStartupBuild
{
    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/Validation/RF/")) throw new Exception("Disposable fixture required");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Startup Probe").AddComponent<CatalogStartupProbe>();
        new GameObject("Camera").AddComponent<Camera>();
        EditorSceneManager.SaveScene(scene, "Assets/CatalogRecoveryDevice.unity");
        var target = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Camera").AddComponent<Camera>();
        EditorSceneManager.SaveScene(target, "Assets/StartupTarget.unity");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.adscaller.catalogstartup.validation");
        PlayerSettings.productName = "Catalog Startup Validation";
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.Mono2x);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        // The reused fixture has a consumer-specific AppUI activity but no AppUI
        // package. Use Unity's stock activity for this separate validation app.
        string manifest = "Assets/Plugins/Android/AndroidManifest.xml";
        if (File.Exists(manifest))
            File.WriteAllText(manifest, File.ReadAllText(manifest)
                .Replace("com.unity3d.player.appui.AppUIGameActivity", "com.unity3d.player.UnityPlayerGameActivity")
                .Replace("usesCleartextTraffic=\"false\"", "usesCleartextTraffic=\"true\""));
        EditorUserBuildSettings.buildAppBundle = false;
        string output = Environment.GetEnvironmentVariable("ADS_STARTUP_APK") ?? Path.GetFullPath("../../CatalogStartup/device/fixed.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.BuildPlayerContent();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/CatalogRecoveryDevice.unity", "Assets/StartupTarget.unity" },
            locationPathName = output, target = BuildTarget.Android, options = BuildOptions.Development });
        File.WriteAllText(output + ".result.txt", report.summary.result + "\nErrors: " + report.summary.totalErrors);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
