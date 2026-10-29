using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public sealed class AdsAndroidEditorIntegration : IPreprocessBuildWithReport
{
    static AdsAndroidEditorIntegration() { EditorApplication.delayCall += ConfigureOptionalIntegrations; }
    public int callbackOrder => -100;
    private static void ConfigureOptionalIntegrations()
    {
        var target = NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
        var defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        // Firebase is discovered by the SDK-free adapter. Remove the obsolete saved
        // symbol so deleting the SDK cannot leave a compile-time dependency behind.
        bool changed = SetDefine(defines, "ADSCALLER_FIREBASE", false);
        changed |= SetDefine(defines, "ADSCALLER_APPSFLYER", false);
        if (changed) PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
        AdsCallerSdkBootstrap.Reconcile();
        if (FindType("Firebase.FirebaseApp") == null) RemoveAbsentFirebaseSettings();
        RemoveAbsentVendorGradleSettings();
    }
    public static void RemoveAbsentFirebaseSettings()
    {
        // EDM regenerates these sections from installed SDK XML. A source checkout
        // without Firebase must not keep the previous machine's Firebase artifacts.
        string gradle = "Assets/Plugins/Android/mainTemplate.gradle";
        if (File.Exists(gradle))
        {
            string original = File.ReadAllText(gradle);
            string cleaned = Regex.Replace(original, @"(?m)^.*// Assets/Firebase/Editor/[^\r\n]*(?:\r?\n|$)", string.Empty);
            if (original != cleaned) File.WriteAllText(gradle, cleaned);
        }
        string settings = "Assets/Plugins/Android/settingsTemplate.gradle";
        if (File.Exists(settings))
        {
            string original = File.ReadAllText(settings);
            string cleaned = Regex.Replace(original, @"(?m)^\s*maven\s*\{\s*\r?\n[^\r\n]*Assets/GeneratedLocalRepo/Firebase/m2repository[^\r\n]*\r?\n\s*\}\s*\r?\n", string.Empty);
            if (original != cleaned) File.WriteAllText(settings, cleaned);
        }
        string path = "Assets/Plugins/Android/AndroidManifest.xml";
        if (!File.Exists(path)) return;
        var manifest = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        XNamespace android = "http://schemas.android.com/apk/res/android";
        bool changed = false;
        foreach (var activity in manifest.Descendants("activity").Where(e => (string)e.Attribute(android + "name") == "com.google.firebase.MessagingUnityPlayerActivity"))
        {
            activity.SetAttributeValue(android + "name", "com.unity3d.player.UnityPlayerActivity");
            changed = true;
        }
        foreach (var service in manifest.Descendants("service").Where(e => (string)e.Attribute(android + "name") == "com.google.firebase.messaging.MessageForwardingService").ToArray())
        { service.Remove(); changed = true; }
        if (changed) manifest.Save(path);
    }
    public static void RemoveAbsentVendorGradleSettings()
    {
        var absent = new[] {
            new { type = "MaxSdk", root = "Assets/MaxSdk/" },
            new { type = "GoogleMobileAds.Api.MobileAds", root = "Assets/GoogleMobileAds/" },
            new { type = "AppsFlyerSDK.AppsFlyerAdRevenue", root = "Assets/AppsFlyer/" }
        }.Where(v => FindType(v.type) == null).Select(v => v.root).ToArray();
        foreach (string path in new[] { "Assets/Plugins/Android/mainTemplate.gradle", "Assets/Plugins/Android/settingsTemplate.gradle" })
        {
            if (!File.Exists(path)) continue;
            string original = File.ReadAllText(path);
            // Remove only resolver entries attributed exclusively to missing vendors.
            string cleaned = Regex.Replace(original, @"(?m)^.*// Assets/[^\r\n]*(?:\r?\n|$)", match => {
                string comment = match.Value.Substring(match.Value.IndexOf("// Assets/", StringComparison.Ordinal));
                var roots = Regex.Matches(comment, @"Assets/[^/]+/").Cast<Match>().Select(m => m.Value).Distinct();
                return roots.All(root => absent.Contains(root)) ? string.Empty : match.Value;
            });
            cleaned = Regex.Replace(cleaned, @"(?m)^\s*maven\s*\{\s*\r?\n\s*\}\s*\r?\n", string.Empty);
            if (cleaned != original) File.WriteAllText(path, cleaned);
        }
    }
    private static bool SetDefine(System.Collections.Generic.List<string> defines, string symbol, bool present)
    {
        if (present && !defines.Contains(symbol)) { defines.Add(symbol); return true; }
        return !present && defines.Remove(symbol);
    }
    private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
    public static void SyncSdkSettings(AdsCallerConfig config)
    {
        string googleId = GoogleAppId(config);
        // Some SDK settings assets are created lazily; use their own factory before searching.
        var type = FindType("GoogleMobileAds.Editor.GoogleMobileAdsSettings");
        type?.GetMethod("LoadInstance", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
        FindType("AppLovinSettings")?.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
        Sync("AppLovinSettings", config.MaxSdkKey, new[] { "sdkKey", "SdkKey", "_sdkKey" });
        Sync("GoogleMobileAdsSettings", googleId, new[] { "adMobAndroidAppId" });
        // MAX's AdMob mediation integration also writes APPLICATION_ID into the
        // generated manifest. Both SDKs must use the same config-owned value.
        Sync("AppLovinSettings", googleId, new[] { "adMobAndroidAppId" });
    }
    private static string GoogleAppId(AdsCallerConfig config) => config.useGoogleTestAds ? "ca-app-pub-3940256099942544~3347511713" : config.AdMobAppId;
    private static void Sync(string type, string value, string[] fields)
    {
        value = value ?? string.Empty;
        foreach (string guid in AssetDatabase.FindAssets("t:" + type))
        {
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath(guid));
            var so = new SerializedObject(asset);
            foreach (string field in fields)
            {
                var p = so.FindProperty(field); if (p == null || p.stringValue == value) continue;
                p.stringValue = value; so.ApplyModifiedProperties(); EditorUtility.SetDirty(asset); break;
            }
        }
    }
    public void OnPreprocessBuild(BuildReport report)
    {
        AdsCallerSdkBootstrap.Reconcile();
        // Only settings actually referenced by enabled build scenes drive SDK settings.
        var paths = AssetDatabase.GetDependencies(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), true);
        var configs = paths.Select(AssetDatabase.LoadAssetAtPath<AdsCallerConfig>).Where(c => c != null).Distinct().ToArray();
        if (configs.Length > 1 && (configs.Select(GoogleAppId).Distinct().Count() > 1 || configs.Select(c => c.MaxSdkKey).Distinct().Count() > 1))
            throw new BuildFailedException("Build scenes reference conflicting AdsCallerConfig SDK credentials. Use one shared configuration.");
        foreach (var config in configs)
        {
            ValidateForBuild(config);
            SyncSdkSettings(config);
        }
        AssetDatabase.SaveAssets();
    }

    public static void ValidateForBuild(AdsCallerConfig config)
    {
        if (config == null) throw new BuildFailedException("AdsCallerConfig is missing.");
        var issues = config.ValidateConfiguration().Concat(AdsCallerSdkStatus.Inspect(new SerializedObject(config))
            .Where(s => s.required && !s.installed).Select(s => s.name + " SDK is absent.")).ToArray();
        foreach (var issue in issues) Logger.Warn("[AdsCaller/Build] " + issue);
        var errors = issues.Where(issue => !issue.StartsWith("Consent is externally managed", StringComparison.Ordinal)).ToArray();
        if (errors.Length > 0)
            throw new BuildFailedException("AdsCaller configuration is incomplete:\n- " + string.Join("\n- ", errors));
    }

    public static void FixGoogleMetadataNamespace(string libraryPath)
    {
        // GMA 11's metadata-only androidlib and its Java AAR share a namespace.
        // AGP 9 rejects this. Change only the generated metadata module, leaving
        // the SDK AAR, source assets and application metadata intact.
        string gradlePath = Path.Combine(libraryPath, "build.gradle");
        string manifestPath = Path.Combine(libraryPath, "AndroidManifest.xml");
        if (!File.Exists(gradlePath) || !File.Exists(manifestPath)) return;
        string gradle = File.ReadAllText(gradlePath);
        const string original = "com.google.unity.ads";
        const string replacement = "com.google.unity.ads.settings";
        var pattern = new Regex(@"(?m)^(\s*namespace\s*(?:=\s*)?)[""']com\.google\.unity\.ads[""']");
        if (!pattern.IsMatch(gradle)) return;
        var manifest = XDocument.Load(manifestPath, LoadOptions.PreserveWhitespace);
        if ((string)manifest.Root?.Attribute("package") != original) return;
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var application = manifest.Root.Element("application");
        // Inspect source inputs only; incremental builds leave generated R.jar
        // files under build/, which do not make this a code-bearing library.
        bool containsCode = new[] { "src", "libs", "bin" }.Select(d => Path.Combine(libraryPath, d))
            .Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories))
            .Any(p => new[] { ".java", ".kt", ".jar", ".aar" }.Contains(Path.GetExtension(p)));
        if (containsCode || application?.Attribute(android + "name") != null ||
            (application != null && application.Elements().Any(e => e.Name != "meta-data" && e.Name != "uses-library")))
            throw new BuildFailedException("GoogleMobileAdsPlugin.androidlib is no longer metadata-only. Update the Google Mobile Ads SDK to use unique library namespaces.");
        manifest.Root.SetAttributeValue("package", replacement);
        manifest.Save(manifestPath);
        File.WriteAllText(gradlePath, pattern.Replace(gradle, "$1\"" + replacement + "\""));
        Logger.Note("[AdsCaller/Build] Assigned a unique namespace to Google Mobile Ads metadata.");
    }
}

#if UNITY_ANDROID
public sealed class AdsAndroidGradleIntegration : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 1000;
    public void OnPostGenerateGradleAndroidProject(string path) =>
        AdsAndroidEditorIntegration.FixGoogleMetadataNamespace(Path.Combine(path, "GoogleMobileAdsPlugin.androidlib"));
}
#endif
