using System;
using System.Linq;
using System.Reflection;
using AdsCallerAndroid;
using UnityEditor;
using UnityEngine;

public static class ThirdPartySdkValidation
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        passed++;
    }
    public static void Export()
    {
        string output = Environment.GetEnvironmentVariable("ADS_SDK_EXPORT");
        AdsCallerPackageExporter.ExportTarballsWithCatalogForValidation("Main", output, false, false, false);
        Debug.Log("SDK_FREE_EXPORT_PASS");
    }
    public static void Run()
    {
        AdsCallerSdkBootstrap.Reconcile();
        bool max = Environment.GetEnvironmentVariable("ADS_EXPECT_MAX") == "1";
        bool google = Environment.GetEnvironmentVariable("ADS_EXPECT_GOOGLE") == "1";
        bool apps = Environment.GetEnvironmentVariable("ADS_EXPECT_APPS") == "1";
        var config = ScriptableObject.CreateInstance<AdsCallerConfig>();
        var owner = new GameObject("SDK validation");
        try
        {
            var so = new SerializedObject(config);
            var rows = AdsCallerSdkStatus.Inspect(so).ToArray();
            Check(rows.Single(s => s.name == "AppLovin MAX").installed == max, "MAX detection");
            Check(rows.Single(s => s.name == "Google Mobile Ads").installed == google, "AdMob detection");
            Check(rows.Single(s => s.name == "Google UMP consent").installed == google, "UMP detection");
            Check(rows.Single(s => s.name == "AppsFlyer revenue").installed == apps, "AppsFlyer detection");
            Check(rows.Single(s => s.name == "AppLovin MAX").required, "Selected MAX is required even before IDs are entered");
            Check(rows.Single(s => s.name == "Google Mobile Ads").required, "Selected AdMob is required");
            Check(rows.Single(s => s.name == "Google UMP consent").required, "Automatic consent requires UMP");
            Check(!rows.Single(s => s.name == "Firebase Analytics").required, "Firebase stays optional");
            Check(!rows.Single(s => s.name == "AppsFlyer revenue").required, "AppsFlyer stays optional");
            Check(rows.Where(s => s.required && !s.installed).All(s => s.Label == "Absent — required"), "Missing required labels");
            Check(rows.Where(s => s.enabled && !s.required && !s.installed).All(s => s.Label == "Absent — optional"), "Missing optional labels");
            var editor = Editor.CreateEditor(config);
            Check(editor is AdsCallerConfigEditor, "ScriptableObject custom inspector exists without SDKs");
            UnityEngine.Object.DestroyImmediate(editor);
            var component = owner.AddComponent<AdsCaller>();
            component.config = config;
            editor = Editor.CreateEditor(component);
            Check(editor is AdsCallerEditor, "Component custom inspector exists without SDKs");
            UnityEngine.Object.DestroyImmediate(editor);
            var mediator = owner.AddComponent<AdsMediator>();
            editor = Editor.CreateEditor(mediator);
            Check(editor is AdsMediatorEditor, "Mediator custom inspector exists without SDKs");
            UnityEngine.Object.DestroyImmediate(editor);
            using (var network = AdsAndroidSdk.CreateNetwork("MAX", config, a => a()))
                Check(network == null, "Native MAX adapter is excluded from the Editor");
            using (var network = AdsAndroidSdk.CreateNetwork("AdMob", config, a => a()))
                Check(network == null, "Native AdMob adapter is excluded from the Editor");
            bool consent = true;
            using (var controller = AdsAndroidSdk.CreateConsent(config, a => a(), b => consent = b))
                { controller.Request(); Check(!consent && !controller.PrivacyOptionsRequired, "Editor consent never grants native ad permission"); }
            if (google)
            {
                var enumType = AdsAndroidSdk.FindType("GoogleMobileAds.Api.AdPosition");
                foreach (AdsBannerPosition p in Enum.GetValues(typeof(AdsBannerPosition)))
                    Check(Convert.ToInt32(Enum.Parse(enumType, p.ToString())) == (int)p, "Serialized banner position " + p);
            }
            if (apps)
            {
                AdsCallerAppsFlyerAdapter.Install(owner, config);
                var adapter = owner.GetComponent<AdsCallerAppsFlyerAdapter>();
                adapter.SendMessage("Start");
                AdsAnalytics.LogRevenue(new AdRevenueInfo("test", "MAX", "unit", "Rewarded", 0.001));
                AdsAnalytics.LogRevenue(new AdRevenueInfo("test", "AdMob", "unit", "Banner", 0.001));
                Check(adapter != null, "AppsFlyer revenue bridge binds official API");
            }
            config.useGoogleTestAds = true;
            config.bannerSource = config.largeBannerSource = config.interstitialSource = config.rewardedSource = config.appOpenSource = EnumsJar.AdNetworkSource.AdMob;
            bool rejected = false;
            try { AdsAndroidEditorIntegration.ValidateForBuild(config); }
            catch (UnityEditor.Build.BuildFailedException) { rejected = true; }
            Check(rejected == !google, "Build preflight rejects missing selected network SDKs");
            config.requestConsentOnInitialize = false;
            so.Update();
            Check(!AdsCallerSdkStatus.Inspect(so).Single(s => s.name == "Google UMP consent").required, "External consent does not require UMP");
            config.canShowBanner = config.canShowLargeBanner = config.canShowInterstitial = config.isUsingRewardedAd = config.isUsingAppOpenAd = false;
            so.Update();
            Check(!AdsCallerSdkStatus.Inspect(so).Any(s => s.required), "Disabled formats require no network SDK");
            config.canShowBanner = true;
            config.isAdsBypass = true;
            so.Update();
            Check(!AdsCallerSdkStatus.Inspect(so).Any(s => s.required), "Explicit bypass requires no network SDK");
            var settings = new UnityEditor.Build.Player.ScriptCompilationSettings {
                target = BuildTarget.Android, group = BuildTargetGroup.Android,
                options = UnityEditor.Build.Player.ScriptCompilationOptions.None
            };
            string output = "Library/ThirdPartySdkPlayerScripts";
            System.IO.Directory.CreateDirectory(output);
            var compilation = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings, output);
            Debug.Log("PLAYER_ASSEMBLIES " + string.Join(";", compilation.assemblies));
            Check(compilation.assemblies != null && compilation.assemblies.Count > 0, "Android player scripts compile");
            Check(compilation.assemblies.Any(p => System.IO.Path.GetFileName(p) == "AdsCaller.Android.MAX.dll") == max, "Player MAX assembly matches SDK presence");
            Check(compilation.assemblies.Any(p => System.IO.Path.GetFileName(p) == "AdsCaller.Android.AdMob.dll") == google, "Player AdMob assembly matches SDK presence");
            Debug.Log("THIRD_PARTY_SDK_PASS " + passed);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        finally { UnityEngine.Object.DestroyImmediate(owner); UnityEngine.Object.DestroyImmediate(config); }
    }
}
