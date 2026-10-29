using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class OptionalFirebaseVersionValidation
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("ADS_VERIFY_OUTPUT");
        Directory.CreateDirectory(output);
        bool android = Environment.GetEnvironmentVariable("ADS_VERIFY_ANDROID") == "1";
        bool firebase = Environment.GetEnvironmentVariable("ADS_VERIFY_FIREBASE") == "1";
        string composition = Environment.GetEnvironmentVariable("ADS_VERIFY_KIND");
        Check(AdsCallerUpmExport.NormalizeVersion("2.5") == "2.5.0", "Short version normalization");
        Check(AdsCallerUpmExport.NormalizeVersion("2.5.3-beta.1") == "2.5.3-beta.1", "Prerelease version");
        foreach (string invalid in new[] { "", "banana", "01.2.3", "2.5/other" })
        {
            bool rejected = false;
            try { AdsCallerUpmExport.NormalizeVersion(invalid); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid version accepted: " + invalid);
        }
        if (android)
        {
            var adapter = Type.GetType("AdsCallerFirebaseAdapter, AdsCaller.Firebase", true);
            Check(!adapter.Assembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("Firebase")), "Firebase compile dependency");
            bool present = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("Firebase.FirebaseApp") != null);
            Check(present == firebase, "SDK state incorrect");
            var owner = new GameObject("OptionalFirebaseValidation");
            var config = ScriptableObject.CreateInstance(Type.GetType("AdsCallerConfig, AdsCaller.Android", true));
            try
            {
                config.GetType().GetField("enableFirebase").SetValue(config, true);
                adapter.GetMethod("Install").Invoke(null, new object[] { owner, config });
                Check((owner.GetComponent(adapter) != null) == firebase, "Optional Firebase installation");
                if (firebase)
                {
                    var app = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Firebase.FirebaseApp")).First(t => t != null);
                    var analytics = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Firebase.Analytics.FirebaseAnalytics")).First(t => t != null);
                    var parameter = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Firebase.Analytics.Parameter")).First(t => t != null);
                    Check(app.GetMethod("CheckAndFixDependenciesAsync", Type.EmptyTypes) != null, "Firebase initialization API");
                    Check(analytics.GetMethod("LogEvent", new[] { typeof(string), parameter.MakeArrayType() }) != null, "Firebase revenue API");
                    Check(Activator.CreateInstance(parameter, "value", 1.5d) != null, "Firebase numeric parameter constructor");
                    Check(Activator.CreateInstance(parameter, "ad_source", "test") != null, "Firebase string parameter constructor");
                }
                else
                {
                    var integration = Type.GetType("AdsAndroidEditorIntegration, AdsCaller.Android.Editor", true);
                    integration.GetMethod("RemoveAbsentFirebaseSettings").Invoke(null, null);
                    Check(!File.ReadAllText("Assets/Plugins/Android/mainTemplate.gradle").Contains("// Assets/Firebase/Editor/"), "Stale Gradle dependency");
                    Check(!File.ReadAllText("Assets/Plugins/Android/settingsTemplate.gradle").Contains("/Firebase/m2repository"), "Stale Maven repository");
                    Check(!File.ReadAllText("Assets/Plugins/Android/AndroidManifest.xml").Contains("com.google.firebase"), "Stale Firebase activity/service");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); UnityEngine.Object.DestroyImmediate(config); }
        }
        AdsCallerPackageExporter.ExportTarballsWithCatalogForValidation(composition, Path.Combine(output,"tarballs"), false, true, false);
        AdsCallerPackageExporter.ExportWithCatalogForValidation(composition, Path.Combine(output,"installer.unitypackage"), false, true, false);
        Debug.Log("OPTIONAL_FIREBASE_VERSION_PASS " + output);
    }
}
