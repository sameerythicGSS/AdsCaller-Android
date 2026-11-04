using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Batch entry point that honors the project's saved tarball export options.</summary>
public static class AdsCallerTarballReleaseExport
{
    [Serializable] private sealed class Preferences
    {
        public bool includeSamples = true;
        public bool includeNetworkSdk = true;
        public bool includeCatalogData = true;
    }
    public static void Run()
    {
        try
        {
            string output = Environment.GetEnvironmentVariable("ADSCALLER_RELEASE_OUTPUT");
            string kind = Environment.GetEnvironmentVariable("ADSCALLER_RELEASE_COMPOSITION");
            if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(kind)) throw new InvalidOperationException("Set release output and composition.");
            var prefs = new Preferences();
            JsonUtility.FromJsonOverwrite(File.ReadAllText("UserSettings/AdsCallerPackageExporter.json"), prefs);
            var issues = AdsCallerPackageExporter.GetExportIssuesForValidation(kind, prefs.includeSamples, prefs.includeNetworkSdk);
            if (issues.Length != 0) throw new InvalidOperationException(string.Join("\n", issues));
            AdsCallerPackageExporter.ExportTarballsWithCatalogForValidation(kind, output,
                prefs.includeSamples, prefs.includeNetworkSdk, prefs.includeCatalogData);
            Debug.Log("ADSCALLER_RELEASE_EXPORT_PASS " + output);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }
}
