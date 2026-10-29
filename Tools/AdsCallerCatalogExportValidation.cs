using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Run only in disposable validation projects.
public static class AdsCallerCatalogExportValidation
{
    private const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
    private static int assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("CATALOG_EXPORT_FAILED " + message);
        assertions++;
    }

    public static void Run()
    {
        Check(Environment.GetEnvironmentVariable("ADS_CATALOG_FIXTURE") == "1", "Disposable fixture required");
        string output = Environment.GetEnvironmentVariable("ADS_CATALOG_OUTPUT");
        bool cross = Environment.GetEnvironmentVariable("ADS_CATALOG_CROSS") == "1";
        var type = typeof(AdsCallerPackageExporter);
        Check((bool)type.GetProperty("HasCrossPromo", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) == cross,
            "Toggle visibility follows installed CrossPromo provider");
        var window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
        string preferences = "UserSettings/AdsCallerPackageExporter.json";
        byte[] previous = File.Exists(preferences) ? File.ReadAllBytes(preferences) : null;
        try
        {
            File.WriteAllText(preferences, "{\"includeSamples\":true,\"includeNetworkSdk\":false}");
            type.GetMethod("LoadProjectPreferences", Instance).Invoke(window, null);
            var field = type.GetField("includeCatalogData", Instance);
            Check((bool)field.GetValue(window), "Existing preferences keep catalog data by default");
            field.SetValue(window, false);
            type.GetMethod("SaveProjectPreferences", Instance).Invoke(window, null);
            field.SetValue(window, true);
            type.GetMethod("LoadProjectPreferences", Instance).Invoke(window, null);
            Check(!(bool)field.GetValue(window), "Catalog toggle persists across reloads");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(window);
            if (previous == null) File.Delete(preferences); else File.WriteAllBytes(preferences, previous);
        }

        string kind = cross ? "CrossPromo" : "Main";
        Check(AdsCallerPackageExporter.GetExportIssuesForValidation(kind, true, false).Length == 0, "Composition ready");
        foreach (bool catalog in cross ? new[] { true, false } : new[] { false })
        {
            string label = catalog ? "with" : "without";
            Directory.CreateDirectory(output);
            AdsCallerPackageExporter.ExportWithCatalogForValidation(kind, Path.Combine(output, label + ".unitypackage"), true, false, catalog);
            AdsCallerPackageExporter.ExportTarballsWithCatalogForValidation(kind, Path.Combine(output, label), true, false, catalog);
            Check(File.Exists(Path.Combine(output, label + ".unitypackage")), label + " installer created");
            Check(Directory.GetFiles(Path.Combine(output, label), "*.tgz").Length >= 2, label + " tarballs created");
        }
        Debug.Log("CATALOG_EXPORT_PASS assertions=" + assertions);
    }
}
