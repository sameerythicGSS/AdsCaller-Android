from pathlib import Path
import re,json
P=Path(__file__).resolve().parents[1]

def edit(rel,fn):
    p=P/rel; text=p.read_text(encoding='utf-8-sig'); p.write_text(fn(text),encoding='utf-8')

def mediator(s):
    if 'TryReserveProvider' in s: return s
    s=s.replace('if (IsAdsRemoved()) { LogUnavailable(OutAdFormat.Interstitial', 'if (adsMode == EnumsJar_Salon.AdsMode.None) return;\n        if (IsAdsRemoved()) { LogUnavailable(OutAdFormat.Interstitial',1)
    s=s.replace('if (bypassRewardedAd)', 'if (adsMode == EnumsJar_Salon.AdsMode.None) { RewardedFailure(failure); return; }\n        if (bypassRewardedAd)',1)
    s=s.replace('if (IsAdsRemoved()) return;', 'if (adsMode == EnumsJar_Salon.AdsMode.None || IsAdsRemoved()) return;')
    s=s.replace('AdsFullscreenCoordinator.TryAcquire(kind.ToString(), OutAdFormat.Interstitial, out int lease, out reason)', 'TryReserveProvider(provider, kind, OutAdFormat.Interstitial, out int lease, out reason)')
    s=s.replace('AdsFullscreenCoordinator.TryAcquire(kind.ToString(), OutAdFormat.Rewarded, out int lease, out reason)', 'TryReserveProvider(provider, kind, OutAdFormat.Rewarded, out int lease, out reason)')
    s=s.replace('resultProvider.ShowInterstitial(outcome =>\n            {', 'bool finished = false;\n            Action<AdShowOutcome> finish = outcome =>\n            {\n                if (finished || outcome.Result == AdShowResult.Started) return;\n                finished = true;')
    s=s.replace('else LogUnavailable(OutAdFormat.Interstitial, outcome.ToString());\n            });', 'else LogUnavailable(OutAdFormat.Interstitial, outcome.ToString());\n            };\n            try { resultProvider.ShowInterstitial(finish); }\n            catch (Exception e) { finish(new AdShowOutcome(AdShowResult.Failed, OutAdFormat.Interstitial, kind, e.Message)); }')
    s=s.replace('provider.ShowInterstitial();\n            AdsFullscreenCoordinator.Release(lease);', 'try { provider.ShowInterstitial(); } finally { AdsFullscreenCoordinator.Release(lease); }')
    s=s.replace('bool granted = false;', 'bool granted = false;\n        bool finished = false;')
    s=s.replace('if (granted) return; granted = true;', 'if (granted || finished) return; granted = true;')
    s=s.replace('resultProvider.ShowRewardedAd(grantOnce, outcome =>\n            {', 'Action<AdShowOutcome> finish = outcome =>\n            {\n                if (finished || outcome.Result == AdShowResult.Started) return;\n                finished = true;')
    s=s.replace('if (outcome.Result == AdShowResult.Completed || granted)\n                { lastFullscreenTime = Time.realtimeSinceStartup; if (!granted) grantOnce(); }', 'if (outcome.DidOpen) lastFullscreenTime = Time.realtimeSinceStartup;\n                if (granted) { }')
    s=s.replace('else { LogUnavailable(OutAdFormat.Rewarded, outcome.ToString()); RewardedFailure(failure); }\n            });', 'else { LogUnavailable(OutAdFormat.Rewarded, outcome.ToString()); RewardedFailure(failure); }\n            };\n            try { resultProvider.ShowRewardedAd(grantOnce, finish); }\n            catch (Exception e) { finish(new AdShowOutcome(AdShowResult.Failed, OutAdFormat.Rewarded, kind, e.Message)); }')
    s=s.replace('() => { AdsFullscreenCoordinator.Release(lease); grantOnce(); },\n            () => { AdsFullscreenCoordinator.Release(lease); RewardedFailure(failure); });', '() => { if (finished) return; grantOnce(); finished = true; AdsFullscreenCoordinator.Release(lease); },\n            () => { if (finished) return; finished = true; AdsFullscreenCoordinator.Release(lease); RewardedFailure(failure); });')
    s=s.replace('if (!allowProviderFallback || !TryGetReadyProvider(Other(primary)', 'string primaryReason = reason;\n            if (!allowProviderFallback || !TryGetReadyProvider(Other(primary)')
    s=s.replace('LogFallback(format, primary, reason);', 'LogFallback(format, primary, primaryReason);')
    s=s.replace('        if (format == OutAdFormat.Banner)\n        {\n            if (position.HasValue', '        // Hide the previous provider before transferring banner ownership.\n        HideFromBoth(p => { if (!ReferenceEquals(p, provider)) { if (format == OutAdFormat.Banner) p.HideBanner(); else p.HideLargeBanner(); } });\n        if (format == OutAdFormat.Banner)\n        {\n            if (position.HasValue')
    start=s.index('        if (activeProvider == null) InitializeProviders();', s.index('public void SwitchBanners'))
    end=s.index('\n    }',start)
    s=s[:start]+'''        if (largeBanner) { HideBanner(); ShowLargeBanner(); }
        else { HideLargeBanner(); ShowBanner(); }'''+s[end:]
    s=s.replace('result == AdShowResult.ProviderUnavailable || result == AdShowResult.TimedOut', 'result == AdShowResult.ProviderUnavailable')
    s=s.replace('callback?.Invoke();', 'AdsShowSession.InvokeSafely(callback);')
    s=s.replace('public static bool IsAdsRemoved() => PlayerPrefs.GetInt(Instance.removeAdsPlayerPrefKey, 0) == 1;', 'public static bool IsAdsRemoved() => PlayerPrefs.GetInt(_instance != null ? _instance.removeAdsPlayerPrefKey : "RemoveAds", 0) == 1;')
    s=s.replace('public static void RemoveAds() { PlayerPrefs.SetInt(Instance.removeAdsPlayerPrefKey, 1); PlayerPrefs.Save(); }', 'public static void RemoveAds() { PlayerPrefs.SetInt(_instance != null ? _instance.removeAdsPlayerPrefKey : "RemoveAds", 1); PlayerPrefs.Save(); HideFromBoth(p => { p.HideBanner(); p.HideLargeBanner(); }); }')
    pos=s.index('    private static bool TryGetReadyProvider')
    s=s[:pos]+'''    private static bool TryReserveProvider(IOutAdsProvider provider, AdsProviderKind kind, OutAdFormat format, out int lease, out string reason)
    {
        lease = 0; reason = string.Empty;
        if (provider is IManagedFullscreenProvider) return true;
        return AdsFullscreenCoordinator.TryAcquire(kind.ToString(), format, out lease, out reason);
    }

'''+s[pos:]
    return s

def wizard(s):
    if 'Existing component settings are preserved' in s:return s
    s=s.replace('using System.Reflection;', 'using System.Reflection;\nusing System.Linq;')
    s=s.replace('Application.dataPath.GetHashCode()', 'Hash128.Compute(Application.dataPath).ToString()')
    s=s.replace('static AdsCallerSetup()\n    {', 'static AdsCallerSetup()\n    {\n        if (Application.isBatchMode) return;')
    start=s.index('        if (VerifySceneConfigured(targetScenePath))',s.index('private void ExecuteSetup'))
    end=s.index('        Scene currentScene',start)
    s=s[:start]+s[end:]
    s=s.replace('    private bool _mainAdsPrefabExists', '    private bool _mediatorWasExisting;\n    private bool _mainAdsPrefabExists',1)
    s=s.replace('        GameObject mediatorInstance = InjectPrefab', '        _mediatorWasExisting = FindExistingComponent("AdsMediator") != null;\n        GameObject mediatorInstance = InjectPrefab')
    s=s.replace('if (mediatorInstance != null)', 'if (mediatorInstance != null && !_mediatorWasExisting)')
    s=s.replace('            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);', '''            var marker = prefab.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null);
            var existing = marker != null ? FindExistingComponent(marker.GetType().Name) : null;
            if (existing != null) return existing.gameObject; // Existing component settings are preserved.
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);''')
    pos=s.index('    private GameObject InjectPrefab')
    s=s[:pos]+'''    private static Component FindExistingComponent(string typeName)
    {
        return SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true))
            .FirstOrDefault(c => c != null && c.GetType().Name == typeName);
    }

'''+s[pos:]
    s=s.replace('private static AddRequest _addressablesRequest;\n    private static AddRequest _newtonsoftRequest;', 'private static AddAndRemoveRequest _packageRequest;')
    s=s.replace('_addressablesRequest = Client.Add("com.unity.addressables");\n        _newtonsoftRequest = Client.Add("com.unity.nuget.newtonsoft-json");', '''var installed = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Select(p => p.name).ToArray();
        var missing = new[] { "com.unity.addressables", "com.unity.nuget.newtonsoft-json" }.Where(p => !installed.Contains(p)).ToArray();
        if (missing.Length == 0) { _isWaitingForPackages = false; EditorPrefs.SetInt(PrefsResumePhase, 0); ExecutePostPackageSetup(); return; }
        _packageRequest = Client.AddAndRemove(missing);''')
    s=s.replace('_addressablesRequest == null || _newtonsoftRequest == null','_packageRequest == null').replace('_addressablesRequest.IsCompleted && _newtonsoftRequest.IsCompleted','_packageRequest.IsCompleted').replace('_addressablesRequest.Status == StatusCode.Success && _newtonsoftRequest.Status == StatusCode.Success','_packageRequest.Status == StatusCode.Success')
    return s

def exporter(s):
    if 'AndroidNetworkModule.json' in s:return s
    s=s.replace('Version = 2;', 'Version = 3;').replace('Version 2.', 'Version 3.')
    s=s.replace('private static readonly string[] NetworkAssets =', 'private static readonly string[] AmazonNetworkAssets =')
    s=s.replace('private static readonly string[] NetworkSdkAssets =', 'private static readonly string[] AmazonNetworkSdkAssets =')
    pos=s.index('    private static readonly string[] NetworkSampleAssets')
    s=s[:pos]+'''    private const string AndroidModulePath = "Assets/AdsCaller/AndroidNetworkModule.json";
    [Serializable] private sealed class NetworkModule { public int coreApi; public string[] assets; public string[] sdks; }
    private static NetworkModule AndroidModule => File.Exists(AndroidModulePath) ? JsonUtility.FromJson<NetworkModule>(File.ReadAllText(AndroidModulePath)) : null;
    private static string[] NetworkAssets => AndroidModule?.assets ?? AmazonNetworkAssets;
    private static string[] NetworkSdkAssets => AndroidModule?.sdks ?? AmazonNetworkSdkAssets;

    // Headless validation/export entry point, also used by clean-project import tests.
    public static void ExportForValidation(string composition, string output, bool samples, bool sdks)
    {
        var exporter = CreateInstance<AdsCallerPackageExporter>();
        try
        {
            exporter.includeSamples = samples; exporter.includeNetworkSdk = sdks;
            var kind = (PackageComposition)Enum.Parse(typeof(PackageComposition), composition);
            if (!exporter.ValidateComposition(kind, false)) throw new InvalidOperationException("Package preflight failed: " + composition);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            AssetDatabase.ExportPackage(exporter.BuildAssetList(kind), output, ExportPackageOptions.Recurse);
        }
        finally { DestroyImmediate(exporter); }
    }

'''+s[pos:]
    s=s.replace('Bundle MAX SDK and External Dependency Manager', 'Bundle installed network SDKs and External Dependency Manager')
    s=s.replace('packageName = "AdsCaller-Main";', 'packageName = AndroidModule != null ? "AdsCaller-Android" : "AdsCaller-Main";')
    s=s.replace('packageName = "AdsCaller-Combined";', 'packageName = AndroidModule != null ? "AdsCaller-Android-CrossPromo" : "AdsCaller-Combined";')
    s=s.replace('        if (errors.Count == 0)\n            return true;', '''        if (AndroidModule != null && AndroidModule.coreApi != AdsCoreApi.Version)
            errors.Add("Android provider and Core API versions do not match.");
        const string hashesPath = "Assets/AdsCaller/CoreRelease.json";
        if (File.Exists(hashesPath))
        {
            var release = JsonUtility.FromJson<CoreRelease>(File.ReadAllText(hashesPath));
            foreach (var entry in release.files)
                if (!File.Exists(entry.path) || Hash(File.ReadAllBytes(entry.path)) != entry.sha256)
                    errors.Add("Core content mismatch: " + entry.path + ". Synchronize release sources before exporting.");
        }
        else errors.Add("Missing CoreRelease.json");
        if (errors.Count == 0) return true;
        if (!showDialog) foreach (string error in errors) Debug.LogError("[AdsCallerPackageExporter] " + error);''')
    pos=s.index('    private static bool ValidateCore')
    s=s[:pos]+'''    [Serializable] private sealed class CoreRelease { public CoreFile[] files; }
    [Serializable] private sealed class CoreFile { public string path; public string sha256; }
    private static string Hash(byte[] bytes)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

'''+s[pos:]
    s=s.replace('"Assets/AdsCaller/Package-Composition.md",','"Assets/AdsCaller/Package-Composition.md",\n        "Assets/AdsCaller/CoreRelease.json",',1)
    return s

edit('Assets/AdsCaller/Scripts/Core/AdsMediator.cs',mediator)
edit('Assets/AdsCaller/Scripts/Editor/AdsCallerSetup.cs',wizard)
edit('Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs',exporter)

module={'coreApi':3,'assets':['Assets/AdsCaller/AndroidNetworkModule.json','Assets/AdsCaller/Data','Assets/AdsCaller/Docs','Assets/AdsCaller/Prefabs/AdsCaller.prefab','Assets/AdsCaller/Scripts/Core/AdsCaller.cs','Assets/AdsCaller/Scripts/Core/AdsCallerConfig.cs','Assets/AdsCaller/Scripts/Network','Assets/AdsCaller/Scripts/Editor/AdsCallerConfigEditor.cs','Assets/AdsCaller/Scripts/Editor/AdsCredentialsPopup.cs','Assets/AdsCaller/Scripts/Editor/AdsAndroidEditorIntegration.cs','Assets/AdsCaller/Scripts/Others/EnumsJar.cs','Assets/AdsCaller/Scripts/BypassedRewardedPanel.cs','Assets/AdsCaller/Scripts/GDPR/GDPRScriptTest.cs','Assets/AdsCaller/Resources'], 'sdks':['Assets/MaxSdk','Assets/ExternalDependencyManager','Assets/GoogleMobileAds','Assets/Plugins/Android/googlemobileads-unity.aar','Assets/Plugins/Android/GoogleMobileAdsPlugin.androidlib']}
(P/'Assets/AdsCaller/AndroidNetworkModule.json').write_text(json.dumps(module,indent=2))
print('Updated shared mediator, idempotent setup and module-aware exporter.')
