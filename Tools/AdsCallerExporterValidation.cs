using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Run only in the disposable copies created by validate_exporter_fix.py.
public static class AdsCallerExporterValidation
{
    private static int assertions;
    private static readonly Type Exporter = typeof(AdsCallerPackageExporter);
    private static readonly BindingFlags StaticFields = BindingFlags.NonPublic | BindingFlags.Static;
    private static bool Main => File.Exists("Assets/AdsCaller/Prefabs/AdsCaller.prefab");
    private static string Kind => Main ? "Main" : "CrossPromo";
    private static string[] Issues(string kind, bool sdk = true) => AdsCallerPackageExporter.GetExportIssuesForValidation(kind, true, sdk);
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("EXPORTER_VALIDATION_FAILED: " + message);
        assertions++;
    }
    private static void WithArrayPath(string field, Action action)
    {
        var paths = (string[])Exporter.GetField(field, StaticFields).GetValue(null);
        string previous = paths[0];
        try { paths[0] = "Assets/ExporterValidation-Missing"; action(); }
        finally { paths[0] = previous; }
    }
    private static void CheckProjectPreferences()
    {
        var composition = Exporter.GetNestedType("PackageComposition", BindingFlags.NonPublic);
        object main = Enum.Parse(composition, "Main");
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        var window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
        try
        {
            Exporter.GetField("outputFolder", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, Path.Combine(projectRoot, "CustomExports"));
            Exporter.GetField("packageVersion", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, "9.8.7");
            Exporter.GetField("mainPackageName", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, "My Main Package");
            Exporter.GetMethod("SaveProjectPreferences", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
        }
        finally { UnityEngine.Object.DestroyImmediate(window); }
        string settingsPath = Path.Combine(projectRoot, "UserSettings/AdsCallerPackageExporter.json");
        Check(File.Exists(settingsPath), "Project-local exporter settings created");
        string json = File.ReadAllText(settingsPath);
        Check(json.Contains("CustomExports") && !json.Contains(projectRoot.Replace("\\", "\\\\")), "In-project output path stored portably");
        window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
        try
        {
            string filename = (string)Exporter.GetMethod("GetPackageFileName", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new[] { main });
            Check(filename == "My Main Package-v9.8.7.unitypackage", "Editable package name and version restored per project");
            string folder = (string)Exporter.GetField("outputFolder", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            Check(Path.GetFullPath(folder) == Path.GetFullPath(Path.Combine(projectRoot, "CustomExports")), "Project-specific output folder restored");
        }
        finally { UnityEngine.Object.DestroyImmediate(window); }
    }

    private static void CheckPreflightInvalidation()
    {
        var window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
        try
        {
            var refresh = Exporter.GetMethod("RefreshPreflight", BindingFlags.Instance | BindingFlags.NonPublic);
            var invalidate = Exporter.GetMethod("InvalidatePreflight", BindingFlags.Instance | BindingFlags.NonPublic);
            var ready = Exporter.GetMethod("ReadyCompositions", BindingFlags.Instance | BindingFlags.NonPublic);
            var issues = Exporter.GetField("exportIssues", BindingFlags.Instance | BindingFlags.NonPublic);
            var tooltip = Exporter.GetMethod("BuildStatusTooltip", BindingFlags.Static | BindingFlags.NonPublic);

            refresh.Invoke(window, null);
            object snapshot = issues.GetValue(window);
            invalidate.Invoke(window, null);
            Check(snapshot != null && ReferenceEquals(snapshot, issues.GetValue(window)), "Invalidation preserves the current preflight snapshot during an IMGUI pass");
            Check(ready.Invoke(window, null) is Array, "Ready compositions safely refresh a dirty preflight snapshot");
            Check(((string)tooltip.Invoke(null, new object[] { "Warning", Array.Empty<string>(), new[] { "Modified Core file: Example.prefab" } })).Contains("Example.prefab"),
                "Warning status tooltip explains the affected Core file");
            Check(((string)tooltip.Invoke(null, new object[] { "Unavailable", new[] { "Missing: Example.asset" }, Array.Empty<string>() })).Contains("Missing: Example.asset"),
                "Unavailable status tooltip explains the blocking issue");
        }
        finally { UnityEngine.Object.DestroyImmediate(window); }
    }

    public static void Run()
    {
        Check(Environment.GetEnvironmentVariable("ADSCALLER_EXPORTER_FIXTURE") == "1", "Disposable fixture authorization");
        Check(Issues(Kind).Length == 0, "Installed provider button enabled: " + string.Join("; ", Issues(Kind)));
        Check(Issues(Main ? "CrossPromo" : "Main").Length != 0, "Absent provider disabled with reasons");
        Check(Issues("Combined").Length != 0, "Combined/All require both providers");
        CheckProjectPreferences();
        CheckPreflightInvalidation();

        int messages = 0;
        Application.LogCallback counter = (message, trace, type) => messages++;
        Application.logMessageReceived += counter;
        try
        {
            for (int i = 0; i < 3; i++) Issues("Combined");
            Check(messages == 0, "Read-only preflight does not flood Console");
        }
        finally { Application.logMessageReceived -= counter; }

        WithArrayPath("CoreAssets", () => Check(Issues(Kind).Any(s => s.Contains("ExporterValidation-Missing")), "Missing required asset blocks export with its path"));
        WithArrayPath(Main ? "NetworkSampleAssets" : "CrossPromoSampleAssets", () =>
        {
            Check(Issues(Kind).Length == 0, "Missing optional samples do not disable export");
            var window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
            try
            {
                Exporter.GetField("includeSamples", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, true);
                var compositionType = Exporter.GetNestedType("PackageComposition", BindingFlags.NonPublic);
                var paths = (string[])Exporter.GetMethod("BuildAssetList", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(window, new[] { Enum.Parse(compositionType, Kind) });
                Check(!paths.Any(p => p.Contains("ExporterValidation-Missing")), "Missing sample omitted from export list");
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        });

        var guids = (Dictionary<string, string>)Exporter.GetField("ExpectedCoreGuids", StaticFields).GetValue(null);
        string key = "Assets/AdsCaller/Prefabs/AdsMediator.prefab", expected = guids[key];
        try
        {
            guids[key] = "00000000000000000000000000000000";
            Check(Issues(Kind).Any(s => s.Contains("GUID mismatch")), "GUID identity remains enforced");
        }
        finally { guids[key] = expected; }

        const string contracts = "Assets/AdsCaller/Scripts/Core/IOutAdsProvider.cs";
        byte[] originalContracts = File.ReadAllBytes(contracts);
        try
        {
            File.WriteAllText(contracts, File.ReadAllText(contracts).Replace("public const int Version = 3;", "public const int Version = 99;"));
            Check(Issues(Kind).Any(s => s.Contains("Core API mismatch")), "Core API compatibility remains enforced");
        }
        finally { File.WriteAllBytes(contracts, originalContracts); }

        const string manifest = "Assets/AdsCaller/CoreRelease.json";
        byte[] originalManifest = File.ReadAllBytes(manifest);
        try
        {
            File.WriteAllText(manifest, "{}");
            Check(Issues(Kind).Any(s => s.Contains("Cannot validate Core")), "Invalid manifest gives an actionable blocker");
        }
        finally { File.WriteAllBytes(manifest, originalManifest); }

        const string androidModule = "Assets/AdsCaller/AndroidNetworkModule.json";
        if (Main && File.Exists(androidModule))
        {
            byte[] originalModule = File.ReadAllBytes(androidModule);
            try
            {
                File.WriteAllText(androidModule, File.ReadAllText(androidModule).Replace("Assets/MaxSdk", "Assets/ExporterValidation-MissingSDK"));
                Check(Issues(Kind).Any(s => s.Contains("MissingSDK")), "Bundled missing SDK blocks Main");
                Check(Issues(Kind, false).Length == 0, "Disabling SDK bundle permits intentionally SDK-free export");
            }
            finally { File.WriteAllBytes(androidModule, originalModule); }
        }
        else WithArrayPath("AmazonNetworkSdkAssets", () =>
        {
            if (Main)
            {
                Check(Issues(Kind).Length != 0, "Bundled missing SDK blocks Main");
                Check(Issues(Kind, false).Length == 0, "SDK-free Main export permitted");
            }
            else Check(Issues(Kind).Length == 0, "Network SDK option does not gate CrossPromo");
        });

        byte[] prefab = File.ReadAllBytes(key);
        string output = Environment.GetEnvironmentVariable("ADSCALLER_EXPORT_OUTPUT");
        try
        {
            File.AppendAllText(key, "\n# Exporter regression: intentional local prefab edit\n");
            Check(Issues(Kind).Length == 0, "Local prefab content change no longer disables the button");
            var window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
            try
            {
                Exporter.GetMethod("RefreshPreflight", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                var warnings = (string[])Exporter.GetField("coreWarnings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                Check(warnings.Any(s => s.Contains(key)), "Changed prefab is shown as a warning");
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
            AdsCallerPackageExporter.ExportForValidation(Kind, output, true, true);
            Check(File.Exists(output) && new FileInfo(output).Length > 0, "Real unitypackage export completed");
            Check(File.ReadAllBytes(manifest).SequenceEqual(originalManifest), "Exporter never silently rewrites release baseline");
            Check(File.ReadAllText(key).Contains("intentional local prefab edit"), "Exporter preserves edited prefab contents");
        }
        finally { File.WriteAllBytes(key, prefab); }
        Debug.Log("EXPORTER_VALIDATION_PASS assertions=" + assertions);
    }

    public static void RunCombined()
    {
        Check(Environment.GetEnvironmentVariable("ADSCALLER_EXPORTER_FIXTURE") == "1", "Disposable fixture authorization");
        foreach (string kind in new[] { "Main", "CrossPromo", "Combined" })
            Check(Issues(kind).Length == 0, kind + " enabled when both providers are installed: " + string.Join("; ", Issues(kind)));
        // Export All uses the same Combined readiness check.
        WithArrayPath("CrossPromoAssets", () =>
        {
            Check(Issues("Main").Length == 0, "Broken CrossPromo does not disable independent Main export");
            Check(Issues("CrossPromo").Length != 0 && Issues("Combined").Length != 0, "Broken provider disables CrossPromo and Combined/All");
        });
        AdsCallerPackageExporter.ExportForValidation("Combined", Environment.GetEnvironmentVariable("ADSCALLER_EXPORT_OUTPUT"), true, true);
        Debug.Log("EXPORTER_COMBINED_PASS assertions=" + assertions);
    }
}
