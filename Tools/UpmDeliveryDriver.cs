using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

[InitializeOnLoad]
public static class UpmDeliveryDriver
{
    static double deadline;
    static UpmDeliveryDriver()
    {
        if (Environment.GetEnvironmentVariable("ADS_DELIVERY_IMPORT") == "1")
        { deadline = EditorApplication.timeSinceStartup + 420; EditorApplication.update += Poll; }
    }
    static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
    public static void Diagnose()
    {
        Debug.Log("DELIVERY_DIAGNOSE_PASS updating=" + EditorApplication.isUpdating + " compiling=" + EditorApplication.isCompiling + " " + string.Join(",", PackageInfo.GetAllRegisteredPackages().Where(p => p.name.StartsWith("com.adscaller")).Select(p => p.name + ":" + p.source + ":" + p.resolvedPath)));
        var installer = Find("AdsCallerPackageInstallation.PackageInstaller");
        Debug.Log("DELIVERY_TICK_TYPE " + installer + " playing=" + EditorApplication.isPlayingOrWillChangePlaymode + " time=" + EditorApplication.timeSinceStartup + " next=" + installer?.GetField("nextCheck", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null));
        installer?.GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        Debug.Log("DELIVERY_TICK_FINISHED state=" + File.Exists("Library/AdsCallerInstaller/state.json"));
    }
    public static void Export()
    {
        var type = Find("AdsCallerPackageExporter");
        string kind = Environment.GetEnvironmentVariable("ADS_COMPOSITION");
        type.GetMethod("ExportForValidation").Invoke(null, new object[] { kind, Environment.GetEnvironmentVariable("ADS_OUTPUT"), Environment.GetEnvironmentVariable("ADS_SAMPLES") != "0", Environment.GetEnvironmentVariable("ADS_SDKS") != "0" });
        Debug.Log("DELIVERY_EXPORT_PASS");
    }
    public static void Import()
    {
        SessionState.SetString("AdsCaller.DeliveryTest.ImportToken", Environment.GetEnvironmentVariable("ADS_DELIVERY_TOKEN"));
        SessionState.SetInt("AdsCaller.DeliveryTest.ReceiptBaseline", Directory.Exists("AdsCallerMigrationBackups") ? Directory.GetDirectories("AdsCallerMigrationBackups").Length : 0);
        Debug.Log("DELIVERY_IMPORT_REQUEST " + Path.GetFileName(Environment.GetEnvironmentVariable("ADS_PACKAGE")));
        AssetDatabase.ImportPackage(Environment.GetEnvironmentVariable("ADS_PACKAGE"), false);
    }
    static void Poll()
    {
        string token = Environment.GetEnvironmentVariable("ADS_DELIVERY_TOKEN");
        if (string.IsNullOrEmpty(token) || SessionState.GetString("AdsCaller.DeliveryTest.ImportToken", "") != token) return;
        if (EditorApplication.timeSinceStartup > deadline) { Debug.LogError("DELIVERY_IMPORT_TIMEOUT"); EditorApplication.Exit(2); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        const string state = "Library/AdsCallerInstaller/state.json";
        if (File.Exists(state) && File.ReadAllText(state).Contains("\"failed\"")) { Debug.LogError(File.ReadAllText(state)); EditorApplication.Exit(3); return; }
        if (Directory.Exists("Assets/AdsCallerInstaller") && Directory.GetFiles("Assets/AdsCallerInstaller", "*.adscaller.bytes").Length != 0) return;
        if (!Directory.Exists("AdsCallerMigrationBackups") || Directory.GetDirectories("AdsCallerMigrationBackups").Length <= SessionState.GetInt("AdsCaller.DeliveryTest.ReceiptBaseline", 0)) return;
        var packages = PackageInfo.GetAllRegisteredPackages().Where(p => p.name.StartsWith("com.adscaller.family.")).ToArray();
        if (!packages.Any(p => p.name == "com.adscaller.family.core")) return;
        foreach (var package in packages)
        {
            if (package.source != PackageSource.Embedded) throw new Exception("Not embedded: " + package.name);
            if (!File.ReadAllText(package.resolvedPath + "/package.json").Contains("Sameer Khan")) throw new Exception("Incorrect author: " + package.name);
        }
        if (Environment.GetEnvironmentVariable("ADS_IMPORT_REPEAT") == "1" && !SessionState.GetBool("AdsCaller.DeliveryTest.Repeat/" + token, false))
        {
            SessionState.SetBool("AdsCaller.DeliveryTest.Repeat/" + token, true);
            Import();
            Debug.Log("DELIVERY_REPEAT_IMPORT_STARTED");
            return;
        }
        Debug.Log("DELIVERY_IMPORT_PASS packages=" + packages.Length);
        EditorApplication.Exit(0);
    }
}
