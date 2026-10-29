using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

[InitializeOnLoad]
public static class AdsCallerTarballInstallValidation
{
    private static AddAndRemoveRequest request;
    private static double deadline;
    private static string Token => Environment.GetEnvironmentVariable("ADS_TARBALL_INSTALL_TOKEN");
    static AdsCallerTarballInstallValidation()
    {
        if (!string.IsNullOrEmpty(Token))
        {
            deadline = EditorApplication.timeSinceStartup + 600;
            EditorApplication.update += Poll;
        }
    }

    public static void Run()
    {
        if (string.IsNullOrEmpty(Token)) throw new Exception("Disposable fixture token required");
        string[] tarballs = Directory.GetFiles(Environment.GetEnvironmentVariable("ADS_TARBALL_INSTALL_DIR"), "*.tgz");
        SessionState.SetString("AdsCaller.TarballTest", Token);
        request = Client.AddAndRemove(tarballs.Select(p => "file:" + p.Replace('\\', '/')).ToArray());
        Debug.Log("TARBALL_INSTALL_STARTED count=" + tarballs.Length);
    }

    private static void Poll()
    {
        if (SessionState.GetString("AdsCaller.TarballTest", "") != Token) return;
        if (request != null && request.IsCompleted && request.Status == StatusCode.Failure)
        {
            Debug.LogError("TARBALL_INSTALL_FAILED " + request.Error.message);
            EditorApplication.Exit(2); return;
        }
        if (EditorApplication.timeSinceStartup > deadline)
        {
            Debug.LogError("TARBALL_INSTALL_TIMEOUT"); EditorApplication.Exit(3); return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        int expectedCount = Directory.GetFiles(Environment.GetEnvironmentVariable("ADS_TARBALL_INSTALL_DIR"), "*.tgz").Length;
        var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
            .Where(p => p.name.StartsWith(AdsCallerPrefix, StringComparison.Ordinal)).ToArray();
        if (packages.Length != expectedCount) return;
        if (packages.Any(p => p.source.ToString() != "LocalTarball"))
            throw new Exception("Expected native LocalTarball package sources");
        // This code is compiled again after the imported runtime/editor assemblies become available.
        var core = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetType("AdsCoreApi") != null);
        if (core == null) return;
        var analytics = core.GetType("GSS.AdsCaller.FbAnalytics");
        if (analytics == null || core.GetType("FbAnalytics") != null)
            throw new Exception("TARBALL_INSTALL_FAILED Analytics must not collide with a game's global FbAnalytics");
        string prefabPath = AssetDatabase.GUIDToAssetPath("32794b83b3609a448ab284ffc72038ff");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null || prefab.GetComponent(analytics) == null)
            throw new Exception("TARBALL_INSTALL_FAILED Analytics prefab script reference was lost");
        if (!ValidateOfficialSdks(packages)) return;
        Debug.Log("TARBALL_INSTALL_PASS modules=" + packages.Length + " source=LocalTarball");
        SessionState.EraseString("AdsCaller.TarballTest");
        EditorApplication.Exit(0);
    }

    private const string AdsCallerPrefix = "com.adscaller.family.";

    private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(a => a.GetType(name)).FirstOrDefault(t => t != null);

    private static bool ValidateOfficialSdks(UnityEditor.PackageManager.PackageInfo[] packages)
    {
        string provider = Environment.GetEnvironmentVariable("ADS_OFFICIAL_PROVIDER");
        if (string.IsNullOrEmpty(provider)) return true;
        bool snapshots = Environment.GetEnvironmentVariable("ADS_OFFICIAL_SNAPSHOTS") == "1";
        if (packages.Any(p => p.name == AdsCallerPrefix + "sdk.edm") ||
            (!snapshots && packages.Any(p => p.name.StartsWith(AdsCallerPrefix + "sdk.", StringComparison.Ordinal))))
            throw new Exception("TARBALL_INSTALL_FAILED Official imports must not require private SDK packages");
        if (FindType("GooglePlayServices.PlayServicesResolver") == null)
            throw new Exception("TARBALL_INSTALL_FAILED Existing official EDM was not loaded");
        var max = FindType("MaxSdk");
        if (max == null || FindType("AdsCaller") == null ||
            !packages.Any(p => p.name == AdsCallerPrefix + "main." + provider))
            throw new Exception("TARBALL_INSTALL_FAILED Official MAX/provider assembly missing");
        string maxVersion = max.GetProperty("Version").GetValue(null).ToString();
        if (maxVersion != Environment.GetEnvironmentVariable("ADS_OFFICIAL_MAX_VERSION"))
            throw new Exception("TARBALL_INSTALL_FAILED Wrong MAX version: " + maxVersion);
        if (provider == "android")
        {
            if (FindType("GoogleMobileAds.Api.MobileAds") == null || FindType("GoogleMobileAds.Ump.Api.ConsentInformation") == null)
                throw new Exception("TARBALL_INSTALL_FAILED Official Google Mobile Ads/UMP missing");
            bool firebase = Environment.GetEnvironmentVariable("ADS_OFFICIAL_FIREBASE") == "1";
            // The Android editor integration enables its optional assembly after the first reload.
            if (firebase && FindType("AdsCallerFirebaseAdapter") == null) return false;
            if (!firebase && FindType("AdsCallerFirebaseAdapter") != null)
                throw new Exception("TARBALL_INSTALL_FAILED Firebase adapter compiled without the SDK");
            Debug.Log("OFFICIAL_SDK_FIREBASE_PASS enabled=" + firebase);
        }
        Debug.Log("OFFICIAL_SDK_INSTALL_PASS provider=" + provider + " max=" + maxVersion
            + " snapshots=" + snapshots + " privateEdmPackages=0");
        return true;
    }
}
