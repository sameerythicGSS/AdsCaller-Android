using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Source-only regression runner. No live ad requests, credentials or third-party test SDKs required.</summary>
public static class AdsCallerValidation
{
    private static readonly List<string> Passed = new List<string>();
    private static void Check(bool condition, string name) { if (!condition) throw new Exception(name); Passed.Add(name); }
    public static void Run()
    {
        try
        {
            Sessions(); Mediator(); Configuration(); BuildValidation(); References(); Setup(); GradleMetadata(); SdkSettings();
            AdsAndroidEditorIntegration.SyncSdkSettings(AssetDatabase.LoadAssetAtPath<AdsCallerConfig>("Assets/AdsCaller/Data/AdsCallerConfig.asset"));
            AssetDatabase.SaveAssets();
            SamProjectReporting.Reporter.Publish();
            string output = Environment.GetEnvironmentVariable("ADS_VALIDATION_OUTPUT") ?? "Validation/Migration";
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, "assertions.txt"), Passed);
            AdsCallerPackageExporter.ExportForValidation("Main", Path.Combine(output, "AdsCaller-Android.unitypackage"), true, true);
            Debug.Log("ADS_VALIDATION_PASS " + Passed.Count);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    private static void Sessions()
    {
        int rewards = 0, results = 0; AdShowResult final = AdShowResult.Failed;
        Check(AdsShowSession.TryBegin(OutAdFormat.Rewarded, AdsProviderKind.Online, () => rewards++, o => { results++; final = o.Result; }, out var session), "reward session acquired");
        Check(!AdsShowSession.TryBegin(OutAdFormat.AppOpen, AdsProviderKind.CrossPromo, null, o => Check(o.Result == AdShowResult.Busy, "second fullscreen returns Busy"), out _), "cross-provider fullscreen exclusion");
        session.EarnReward(); session.EarnReward(); session.Complete(AdShowResult.Closed); session.Complete(AdShowResult.Failed);
        Check(rewards == 1 && results == 1 && final == AdShowResult.Completed, "duplicate SDK events grant and complete once");
        Check(!AdsFullscreenCoordinator.IsBusy, "terminal result releases lease");
        AdsShowSession.TryBegin(OutAdFormat.Rewarded, AdsProviderKind.Online, () => rewards++, o => final = o.Result, out session);
        session.Complete(AdShowResult.Closed); session.EarnReward();
        Check(rewards == 1 && final == AdShowResult.Closed, "late reward cannot grant after terminal close");
        AdsShowSession.TryBegin(OutAdFormat.Interstitial, AdsProviderKind.Online, null, o => final = o.Result, out session);
        session.Complete(AdShowResult.TimedOut, "uncertain native fullscreen", false);
        Check(AdsFullscreenCoordinator.IsBusy && final == AdShowResult.TimedOut, "native timeout retains lease");
        session.Release(); Check(!AdsFullscreenCoordinator.IsBusy, "late native close reconciles lease");
        AdsFullscreenCoordinator.TryAcquire("old", OutAdFormat.Interstitial, out int oldLease, out _); AdsFullscreenCoordinator.Release(oldLease);
        AdsFullscreenCoordinator.TryAcquire("new", OutAdFormat.Rewarded, out int newLease, out _); AdsFullscreenCoordinator.Release(oldLease);
        Check(AdsFullscreenCoordinator.IsBusy, "stale lease cannot release newer request"); AdsFullscreenCoordinator.Release(newLease);
    }
    private static void GradleMetadata()
    {
        string folder = Path.Combine("Library", "AdsCallerValidation", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string gradle = Path.Combine(folder, "build.gradle"), manifest = Path.Combine(folder, "AndroidManifest.xml");
        File.WriteAllText(gradle, "android {\n    namespace 'com.google.unity.ads'\n}\n");
        File.WriteAllText(manifest, "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"com.google.unity.ads\"><application><meta-data android:name=\"com.google.android.gms.ads.APPLICATION_ID\" android:value=\"test-app-id\" /></application></manifest>");
        AdsAndroidEditorIntegration.FixGoogleMetadataNamespace(folder);
        Check(File.ReadAllText(gradle).Contains("com.google.unity.ads.settings") && File.ReadAllText(manifest).Contains("test-app-id"), "AGP metadata namespace fix preserves app ID");
        string before = File.ReadAllText(manifest) + File.ReadAllText(gradle);
        AdsAndroidEditorIntegration.FixGoogleMetadataNamespace(folder);
        Check(before == File.ReadAllText(manifest) + File.ReadAllText(gradle), "AGP metadata namespace fix is idempotent");
        File.WriteAllText(gradle, "android {\n    namespace 'com.example.other'\n}\n");
        AdsAndroidEditorIntegration.FixGoogleMetadataNamespace(folder);
        Check(File.ReadAllText(gradle).Contains("com.example.other"), "AGP fix leaves other namespaces intact");
    }
    private static void SdkSettings()
    {
        var googleType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings")).FirstOrDefault(t => t != null);
        if (googleType == null || AdsCallerAssets.FindType("AppLovinSettings") == null) return;
        googleType.GetMethod("LoadInstance", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        var maxSettings = AdsCallerAssets.FindType("AppLovinSettings").GetProperty("Instance").GetValue(null);
        var assets = AssetDatabase.FindAssets("t:AppLovinSettings").Concat(AssetDatabase.FindAssets("t:GoogleMobileAdsSettings"))
            .Select(g => AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        var originals = assets.Select(EditorJsonUtility.ToJson).ToArray();
        var config = ScriptableObject.CreateInstance<AdsCallerConfig>(); config.useGoogleTestAds = true;
        try
        {
            AdsAndroidEditorIntegration.SyncSdkSettings(config);
            Check(assets.Length >= 2 && assets.All(a => new SerializedObject(a).FindProperty("adMobAndroidAppId").stringValue == "ca-app-pub-3940256099942544~3347511713"), "ScriptableObject synchronizes AdMob app ID in both SDKs");
        }
        finally
        {
            for (int i = 0; i < assets.Length; i++) { EditorJsonUtility.FromJsonOverwrite(originals[i], assets[i]); EditorUtility.SetDirty(assets[i]); }
            AssetDatabase.SaveAssets(); UnityEngine.Object.DestroyImmediate(config);
        }
    }
    private sealed class FakeProvider : IOutAdsProvider, IResultOutAdsProvider, IAdsAvailabilityProvider
    {
        public bool Ready = true; public int Shows, Hidden; public bool IsBannerAdShowing => false; public bool IsInitialized => true;
        public Action Reward; public Action<AdShowOutcome> Result;
        public event Action<AdAvailability> AvailabilityChanged { add { } remove { } }
        public AdAvailability GetAvailability(OutAdFormat f) => new AdAvailability(f, Ready ? AdAvailabilityState.Ready : AdAvailabilityState.NotReady);
        public void ShowInterstitial() { Shows++; }
        public void ShowInterstitial(Action<AdShowOutcome> result) { Shows++; Result = result; }
        public void ShowRewardedAd(Action reward, Action failure = null) { Shows++; Reward = reward; }
        public void ShowRewardedAd(Action reward, Action<AdShowOutcome> result) { Shows++; Reward = reward; Result = result; }
        public void ShowBanner() { Shows++; } public void ShowLargeBanner() { Shows++; }
        public void HideBanner() { Hidden++; } public void HideLargeBanner() { Hidden++; }
    }
    private static void Mediator()
    {
        var go = new GameObject("MediatorValidation"); var mediator = go.AddComponent<AdsMediator>();
        typeof(AdsMediator).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, mediator);
        mediator.removeAdsPlayerPrefKey = "AdsCaller.Validation." + Guid.NewGuid().ToString("N");
        var online = new FakeProvider(); var cross = new FakeProvider();
        AdsProviderRegistry.Register(AdsProviderKind.Online, online); AdsProviderRegistry.Register(AdsProviderKind.CrossPromo, cross);
        try
        {
            int rewards = 0, failures = 0;
            mediator.adsMode = EnumsJar_Salon.AdsMode.None;
            mediator.ShowInterstitial(); mediator.ShowBanner(); mediator.ShowRewardedAd(() => rewards++, () => failures++);
            Check(online.Shows == 0 && cross.Shows == 0 && rewards == 0 && failures == 1, "None mode never routes to a provider");
            mediator.adsMode = EnumsJar_Salon.AdsMode.Online; online.Ready = false;
            mediator.ShowRewardedAd(() => rewards++, () => failures++);
            Check(cross.Shows == 1, "unavailable primary falls back to CrossPromo");
            cross.Reward(); cross.Reward(); cross.Result(new AdShowOutcome(AdShowResult.Completed, OutAdFormat.Rewarded, AdsProviderKind.CrossPromo));
            cross.Result(new AdShowOutcome(AdShowResult.Failed, OutAdFormat.Rewarded, AdsProviderKind.CrossPromo));
            Check(rewards == 1 && failures == 1 && !AdsFullscreenCoordinator.IsBusy, "mediator protects duplicate reward/result callbacks");
            online.Ready = true; mediator.ShowRewardedAd(() => rewards++, () => failures++);
            online.Result(new AdShowOutcome(AdShowResult.Completed, OutAdFormat.Rewarded, AdsProviderKind.Online));
            Check(rewards == 1 && failures == 2, "Completed without a reward event does not fabricate a reward");
            mediator.ShowInterstitial(); online.Result(new AdShowOutcome(AdShowResult.TimedOut, OutAdFormat.Interstitial, AdsProviderKind.Online));
            Check(cross.Shows == 1, "uncertain fullscreen timeout does not trigger fallback");
            AdsMediator.RemoveAds(); Check(online.Hidden > 0 && cross.Hidden > 0, "remove ads hides both providers immediately");
        }
        finally
        {
            PlayerPrefs.DeleteKey(mediator.removeAdsPlayerPrefKey); PlayerPrefs.Save();
            AdsProviderRegistry.Unregister(AdsProviderKind.Online, online); AdsProviderRegistry.Unregister(AdsProviderKind.CrossPromo, cross);
            UnityEngine.Object.DestroyImmediate(go);
            typeof(AdsMediator).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
        }
    }
    private static void Configuration()
    {
        var config = ScriptableObject.CreateInstance<AdsCallerConfig>();
        config.adMobStrategy = EnumsJar.AdMobStrategy.HighMediumLow;
        config.AdMobRewardedId = ""; config.AdMobRewardedId_Medium = "medium"; config.AdMobRewardedId_Low = "low";
        Check(config.GoogleIds(OutAdFormat.Rewarded).SequenceEqual(new[] { "medium", "low" }), "waterfall skips missing tier IDs");
        config.useGoogleTestAds = true; config.GoogleIds(OutAdFormat.Rewarded);
        Check(config.AdMobRewardedId_Medium == "medium", "test ad mode preserves production IDs");
        config.canShowInterstitial = false;
        Check(!config.Uses(OutAdFormat.Interstitial, EnumsJar.AdNetworkSource.AdMob), "disabled format does not preload fallback");
        Check(typeof(AdsCaller).GetFields(BindingFlags.Instance | BindingFlags.Public).Count(f => f.IsDefined(typeof(SerializeField), true) || !typeof(Delegate).IsAssignableFrom(f.FieldType)) == 1, "only config is public serialized provider configuration");
        UnityEngine.Object.DestroyImmediate(config);
        Check(AssetDatabase.LoadAssetAtPath<AdsCallerConfig>("Assets/AdsCaller/Data/AdsCallerConfig.asset") != null, "moved config asset resolves");
        Check(!File.Exists("Assets/AdsCaller/SalonAds/Scripts/Core/AdsCallerSalon.cs"), "Android source has no CrossPromo placeholder");
    }
    private static void BuildValidation()
    {
        var config = ScriptableObject.CreateInstance<AdsCallerConfig>();
        bool rejected = false;
        try { AdsAndroidEditorIntegration.ValidateForBuild(config); }
        catch (UnityEditor.Build.BuildFailedException) { rejected = true; }
        Check(rejected, "production build rejects missing ad credentials");
        config.useGoogleTestAds = true;
        config.bannerSource = config.largeBannerSource = config.interstitialSource = config.rewardedSource = config.appOpenSource = EnumsJar.AdNetworkSource.AdMob;
        bool missingSdk = AdsCallerSdkStatus.Inspect(new SerializedObject(config)).Any(s => s.required && !s.installed);
        rejected = false;
        try { AdsAndroidEditorIntegration.ValidateForBuild(config); }
        catch (UnityEditor.Build.BuildFailedException) { rejected = true; }
        Check(rejected == missingSdk, "Google test configuration requires its selected SDKs");
        UnityEngine.Object.DestroyImmediate(config);
    }
    private static void References()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/AdsCaller/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid); var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Check(root.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0), "prefab scripts resolve: " + path);
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AdsCaller/Prefabs/AdsCaller.prefab");
        Check(prefab.GetComponent<AdsCaller>().config != null, "network prefab preserves config GUID reference");
    }
    private static void Setup()
    {
        const string receipt = "ProjectSettings/AdsCallerSetup.json";
        byte[] previous = File.Exists(receipt) ? File.ReadAllBytes(receipt) : null;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string path = "Assets/AdsCallerPackageValidation/RegressionSetup.unity";
        try
        {
        Directory.CreateDirectory("Assets/AdsCallerPackageValidation");
        EditorSceneManager.SaveScene(scene, path);
        AdsCallerSetup.Apply(scene, true, false);
        var first = AdsCallerAssets.Components(scene).First(c => c is AdsMediator).gameObject;
        first.GetComponent<AdsMediator>().minimumFullscreenIntervalSeconds = 77;
        AdsCallerSetup.Apply(scene, true, false);
        var second = AdsCallerAssets.Components(scene).First(c => c is AdsMediator).gameObject;
        Check(first == second && AdsCallerAssets.Components(scene).Count(c => c is AdsMediator) == 1, "setup reuses existing mediator");
        Check(second.GetComponent<AdsMediator>().minimumFullscreenIntervalSeconds == 77, "setup preserves existing custom settings");
        }
        finally
        {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.DeleteAsset(path);
        if (previous != null) File.WriteAllBytes(receipt, previous);
        else if (File.Exists(receipt)) File.Delete(receipt);
        }
    }
}
