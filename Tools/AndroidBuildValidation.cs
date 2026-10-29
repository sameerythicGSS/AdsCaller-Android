using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Runs only inside disposable validation projects.</summary>
public static class AndroidBuildValidation
{
    public static void Prepare()
    {
        if (!Application.dataPath.Contains("CleanProjects")) throw new InvalidOperationException("Build validation requires a disposable CleanProjects directory.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Camera").AddComponent<Camera>(); camera.backgroundColor = new Color(0.08f, 0.12f, 0.2f);
        foreach (string path in new[] { "Assets/AdsCaller/Prefabs/AdsMediator.prefab", "Assets/AdsCaller/Prefabs/AdsCaller.prefab" })
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        var config = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/AdsCaller/Data/AdsCallerConfig.asset");
        var so = new SerializedObject(config);
        so.FindProperty("useGoogleTestAds").boolValue = true;
        so.FindProperty("isAdsBypass").boolValue = false;
        foreach (string name in new[] { "bannerSource", "largeBannerSource", "interstitialSource", "rewardedSource", "appOpenSource" })
        {
            var property = so.FindProperty(name); property.enumValueIndex = Array.IndexOf(property.enumNames, "AdMob");
        }
        so.FindProperty("allowInterstitialNetworkFallback").boolValue = false;
        so.FindProperty("allowRewardedNetworkFallback").boolValue = false;
        so.FindProperty("enableFirebase").boolValue = false;
        so.FindProperty("enableAppsFlyer").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        var integration = FindType("AdsAndroidEditorIntegration");
        integration.GetMethod("SyncSdkSettings").Invoke(null, new object[] { config });
        EditorSceneManager.SaveScene(scene, "Assets/AdsValidation.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/AdsValidation.unity", true) };
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.adscaller.validation");
        PlayerSettings.productName = "AdsCaller Validation";
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
        PlayerSettings.Android.useCustomKeystore = false;
        EditorUserBuildSettings.buildAppBundle = false;
        AssetDatabase.SaveAssets();
        var resolver = FindType("GooglePlayServices.PlayServicesResolver");
        var resolve = resolver?.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name == "ResolveSync" && m.GetParameters().All(p => p.ParameterType == typeof(bool) || p.HasDefaultValue))
            .OrderBy(m => m.GetParameters().Length).FirstOrDefault();
        if (resolve != null)
        {
            var args = resolve.GetParameters().Select(p => p.ParameterType == typeof(bool) ? (object)true : p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            Debug.Log("ANDROID_RESOLVE " + resolve); resolve.Invoke(null, args);
        }
        else Debug.LogWarning("ANDROID_RESOLVE: No synchronous resolver found; build preprocessor will resolve dependencies.");
        Debug.Log("ANDROID_BUILD_PREPARED");
    }
    public static void Build()
    {
        string output = Environment.GetEnvironmentVariable("ADS_APK_OUTPUT");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/AdsValidation.unity" },
            locationPathName = output, target = BuildTarget.Android, options = BuildOptions.Development });
        File.WriteAllText(output + ".result.txt", report.summary.result + "\n" + report.summary.totalErrors + " errors\n" + report.summary.totalSize + " bytes");
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("ANDROID_BUILD_FAILED: " + report.summary.result);
        Debug.Log("ANDROID_BUILD_PASS " + output);
    }
    private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
}
