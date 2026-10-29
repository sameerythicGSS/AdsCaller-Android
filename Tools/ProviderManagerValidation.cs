using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Run only in disposable validation projects, never the editable release sources.</summary>
public static class ProviderManagerValidation
{
    private static int assertions;
    private static bool Legacy => Environment.GetEnvironmentVariable("ADSCALLER_PROVIDER_LEGACY") == "1";
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new InvalidOperationException(message); }

    public static void Verify()
    {
        try
        {
            Check(Environment.GetEnvironmentVariable("ADSCALLER_PROVIDER_FIXTURE") == "1", "Not a disposable fixture.");
            var hasOnline = AdsCallerProviderManager.HasOnline;
            var hasCross = AdsCallerProviderManager.HasCrossPromo;
            Check(hasOnline || hasCross, "No provider detected.");
            var sentinel = "Assets/KeepMe.txt";
            File.WriteAllText(sentinel, "owned by the game");
            AssetDatabase.ImportAsset(sentinel);
            var before = AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".prefab") || p.EndsWith(".asset"))
                .Where(File.Exists).ToDictionary(p => p, File.ReadAllBytes);
            AdsCallerProviderManager.KeepBoth();
            Check(File.Exists(AdsCallerProviderManager.ReceiptPath), "Selection not persisted.");
            Check(!AdsCallerProviderManager.ShouldPrompt, "Batch import opened a modal.");
            Check(!AdsCallerProviderManager.NeedsChoice, "Recorded choice was lost.");
            Check(before.All(p => File.ReadAllBytes(p.Key).SequenceEqual(p.Value)), "Keep Both changed saved assets.");
            Check(!AdsCallerProviderRemoval.ContainsPath("Assets/MaxSdk", "Assets/MaxSdkOther/owned.txt"), "Sibling path mistaken for SDK.");
            Check(AdsCallerProviderRemoval.ContainsPath("Assets/MaxSdk", "Assets/MaxSdk/Scripts/A.cs"), "Owned path missed.");
            string original = "{\"dependencies\":{\"com.gss.adscaller.android\":\"file:C:/a/b\",\"com.gss.adscaller.core\":\"3.1.1\",\"com.other.game\":\"https://host/repo.git#release\"},\"scopedRegistries\":[{\"name\":\"Game registry\",\"url\":\"https://registry\"}]}";
            string manifest = AdsCallerProviderRemoval.RemoveManifestDependencies(original, new[] { "com.gss.adscaller.android" });
            Check(!manifest.Contains("com.gss.adscaller.android"), "Online dependency not removed.");
            Check(manifest.Contains("com.gss.adscaller.core") && manifest.Contains("com.other.game") && manifest.Contains("scopedRegistries"), "Shared manifest data changed.");
            Check(AdsCallerProviderRemoval.RemoveManifestDependencies(original, new[] { "com.unknown" }) == original, "No-op manifest changed.");
            bool rejected = false;
            try { AdsCallerProviderRemoval.RemoveManifestDependencies("{\"dependencies\":{\"bad\":123}}", new[] { "bad" }); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected, "Nonstandard manifest accepted.");
            if (!(hasOnline && hasCross))
            {
                Check(!AdsCallerProviderRemoval.Preview(hasOnline).CanApply, "Allowed last-provider removal.");
                Debug.Log("PROVIDER_MANAGER_PASS assertions=" + assertions);
                return;
            }
            string choice = Environment.GetEnvironmentVariable("ADSCALLER_REMOVE_PROVIDER");
            bool removeOnline = choice == "online";
            var plan = AdsCallerProviderRemoval.Preview(removeOnline);
            Check(plan.CanApply, "Initial preflight blocked: " + string.Join("\n", plan.blockers));
            Check(Legacy ? plan.assets.Any(p => p.Contains(removeOnline ? "/Providers/" : "/SalonAds"))
                : plan.packages.Any(p => p.EndsWith(removeOnline ? ".android" : ".crosspromo") || removeOnline && p.EndsWith(".amazon")), "Provider package missed.");
            if (removeOnline)
                Check(Legacy ? plan.assets.Contains("Assets/MaxSdk") : plan.packages.Contains("com.gss.adscaller.sdk.max"), "Exclusive MAX SDK retained: " + string.Join("\n", plan.retained));
            Check(!plan.assets.Contains("Assets/AdsCaller/Resources"), "Shared feedback UI selected for removal.");
            Check(AdsCallerProviderManager.NeedsChoice == false, "Remembered provider decision changed.");
            // Inactive platform references must block just as active references do.
            string callerName = removeOnline ? "AdsCaller" : "AdsCallerSalon";
            const string external = "Assets/GameProviderDependency.cs";
            File.WriteAllText(external, "#if NEVER_DEFINED\npublic class GameProviderDependency { public " + callerName + " provider; }\n#endif\n");
            var blocked = AdsCallerProviderRemoval.Preview(removeOnline);
            Check(!blocked.CanApply && blocked.blockers.Any(p => p.Contains(external)), "Inactive game dependency not blocked: " + string.Join("\n", blocked.blockers));
            File.WriteAllText(external, "// Disposable preflight dependency fixture.\n");
            if (removeOnline)
            {
                File.WriteAllText(external, "#if NEVER_DEFINED\npublic class GameSdkDependency { public MaxSdkBase.AdInfo ad; }\n#endif\n");
                var shared = AdsCallerProviderRemoval.Preview(true);
                Check(shared.CanApply && !(Legacy ? shared.assets.Contains("Assets/MaxSdk") : shared.packages.Contains("com.gss.adscaller.sdk.max"))
                    && shared.retained.Any(p => p.Contains(external)), "Shared MAX SDK would be deleted: " + string.Join("\n", shared.blockers));
                File.WriteAllText(external, "// Disposable preflight dependency fixture.\n");
            }
            // Build a real combined scene and prefab. Keeping both above left its initial policy intact.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, "Assets/ProviderTest.unity");
            AdsCallerSetup.Apply(scene, true, true);
            var mediator = scene.GetRootGameObjects().SelectMany(g => g.GetComponents<MonoBehaviour>()).First(c => c.GetType().Name == "AdsMediator");
            var so = new SerializedObject(mediator);
            so.FindProperty("minimumFullscreenIntervalSeconds").floatValue = 13;
            so.FindProperty("testAds").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
            var combined = new GameObject("MyCombinedBootstrap");
            foreach (var root in scene.GetRootGameObjects().Where(g => g != combined))
                UnityEngine.Object.Instantiate(root, combined.transform);
            PrefabUtility.SaveAsPrefabAsset(combined, "Assets/MyCombinedBootstrap.prefab");
            UnityEngine.Object.DestroyImmediate(combined);
            Debug.Log("PROVIDER_MANAGER_PASS assertions=" + assertions);
        }
        catch (Exception e) { Debug.LogError("PROVIDER_MANAGER_FAILED " + e); EditorApplication.Exit(1); }
    }

    public static void Remove()
    {
        try
        {
            bool removeOnline = Environment.GetEnvironmentVariable("ADSCALLER_REMOVE_PROVIDER") == "online";
            string callerName = removeOnline ? "AdsCaller" : "AdsCallerSalon";
            var plan = AdsCallerProviderRemoval.Preview(removeOnline);
            Check(plan.CanApply, "Combined preflight blocked: " + string.Join("\n", plan.blockers));
            string backup = AdsCallerProviderRemoval.Apply(plan);
            Check(!string.IsNullOrEmpty(backup) && Directory.Exists(backup), "Recovery backup missing.");
            Check(File.Exists(backup + "/Packages/manifest.json"), "Manifest backup missing.");
            Check(File.Exists(backup + "/Assets/ProviderTest.unity"), "Scene backup missing.");
            Check(File.ReadAllText("Assets/KeepMe.txt") == "owned by the game", "Unrelated content removed.");
            var manifest = File.ReadAllText("Packages/manifest.json");
            Check(!plan.packages.Any(p => manifest.Contains("\"" + p + "\"")), "Removed dependency remains in manifest.");
            Check(Legacy ? File.Exists("Assets/AdsCaller/Scripts/AdsCaller.Core.asmdef") : manifest.Contains("com.gss.adscaller.core"), "Core removed.");
            var scene = EditorSceneManager.OpenScene("Assets/ProviderTest.unity");
            var components = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
            Check(components.All(c => c != null), "Scene has missing components.");
            Check(!components.Any(c => c.GetType().Name == callerName), "Removed provider remains in scene.");
            Check(components.Any(c => c.GetType().Name == (removeOnline ? "AdsCallerSalon" : "AdsCaller")), "Remaining provider removed from scene.");
            var mediator = components.First(c => c.GetType().Name == "AdsMediator"); var so = new SerializedObject(mediator);
            Check(so.FindProperty("minimumFullscreenIntervalSeconds").floatValue == 13 && so.FindProperty("testAds").boolValue, "Pacing or test policy changed.");
            Check(!so.FindProperty("useAdvancedRouting").boolValue, "Hybrid routing remains after single-provider selection.");
            Debug.Log("PROVIDER_MANAGER_REMOVAL_PASS assertions=" + assertions);
        }
        catch (Exception e) { Debug.LogError("PROVIDER_MANAGER_FAILED " + e); EditorApplication.Exit(1); }
    }

    public static void AfterReload()
    {
        try
        {
            bool removedOnline = Environment.GetEnvironmentVariable("ADSCALLER_REMOVE_PROVIDER") == "online";
            Check(removedOnline ? !AdsCallerProviderManager.HasOnline && AdsCallerProviderManager.HasCrossPromo
                : AdsCallerProviderManager.HasOnline && !AdsCallerProviderManager.HasCrossPromo, "Provider selection did not survive reload.");
            var scene = EditorSceneManager.OpenScene("Assets/ProviderTest.unity");
            foreach (var root in scene.GetRootGameObjects())
                Check(root.GetComponentsInChildren<MonoBehaviour>(true).All(c => c != null), "Missing script after reload.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MyCombinedBootstrap.prefab");
            Check(prefab != null && prefab.GetComponentsInChildren<MonoBehaviour>(true).All(c => c != null), "Combined prefab broken after reload.");
            var popup = AdsCallerAssets.Load<GameObject>("Assets/AdsCaller/Resources/AdsCallerUI/AdNotAvailable.prefab");
            Check(popup != null, "Shared feedback popup removed.");
            string gradle = File.ReadAllText("Assets/Plugins/Android/mainTemplate.gradle");
            Check(gradle.Contains("com.other.game:unrelated-sdk"), "Unrelated Gradle dependency removed.");
            Check(gradle.Contains("com.applovin:applovin-sdk") != removedOnline, "MAX native dependency cleanup mismatch.");
            Debug.Log("PROVIDER_MANAGER_RELOAD_PASS assertions=" + assertions);
        }
        catch (Exception e) { Debug.LogError("PROVIDER_MANAGER_FAILED " + e); EditorApplication.Exit(1); }
    }
}
