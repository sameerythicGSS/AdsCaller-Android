using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

// Invoked only in disposable exporter fixtures by validate_tarball_export.py.
public static class AdsCallerTarballValidation
{
    private static int assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("TARBALL_VALIDATION_FAILED " + message);
        assertions++;
    }

    public static void Run()
    {
        Check(Environment.GetEnvironmentVariable("ADS_TARBALL_FIXTURE") == "1", "Disposable fixture required");
        string output = Environment.GetEnvironmentVariable("ADS_TARBALL_OUTPUT");
        string kind = Environment.GetEnvironmentVariable("ADS_TARBALL_COMPOSITION");
        Directory.CreateDirectory(output);
        var type = typeof(AdsCallerPackageExporter);
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var format = type.GetNestedType("ExportFormat", BindingFlags.NonPublic);
        var composition = type.GetNestedType("PackageComposition", BindingFlags.NonPublic);
        var window = ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
        string prefs = "UserSettings/AdsCallerPackageExporter.json";
        byte[] previous = File.Exists(prefs) ? File.ReadAllBytes(prefs) : null;
        try
        {
            // Old preference files lack the new field; they must retain the installer format.
            File.WriteAllText(prefs, "{\"packageVersion\":\"9.8.7\",\"includeSamples\":true,\"includeNetworkSdk\":true}");
            type.GetMethod("LoadProjectPreferences", flags).Invoke(window, null);
            Check(type.GetField("exportFormat", flags).GetValue(window).ToString() == "UnityPackage", "Legacy preferences default to installer");
            type.GetField("exportFormat", flags).SetValue(window, Enum.Parse(format, "Tarballs"));
            type.GetMethod("SaveProjectPreferences", flags).Invoke(window, null);
            type.GetField("exportFormat", flags).SetValue(window, Enum.Parse(format, "UnityPackage"));
            type.GetMethod("LoadProjectPreferences", flags).Invoke(window, null);
            Check(type.GetField("exportFormat", flags).GetValue(window).ToString() == "Tarballs", "Format persists");
            string filename = (string)type.GetMethod("GetPackageFileName", flags).Invoke(window, new[] { Enum.Parse(composition, kind) });
            Check(filename.EndsWith("-v9.8.7-UPM"), "Tarball folder preview");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(window);
            if (previous == null) File.Delete(prefs); else File.WriteAllBytes(prefs, previous);
        }
        string[] issues = AdsCallerPackageExporter.GetExportIssuesForValidation(kind, true, true);
        Check(issues.Length == 0, "Composition is ready: " + string.Join("; ", issues));
        AdsCallerPackageExporter.ExportTarballsForValidation(kind, Path.Combine(output, "full"), true, true);
        Check(Directory.GetFiles(Path.Combine(output, "full"), "*.tgz").Length >= 2, "Module tarballs exported");
        Check(File.Exists(Path.Combine(output, "full/README.md")), "Install instructions exported");
        AdsCallerPackageExporter.ExportTarballsForValidation(kind, Path.Combine(output, "minimal"), false, false);
        Check(Directory.GetFiles(Path.Combine(output, "minimal"), "*sdk*.tgz").Length == 0, "SDK exclusion honored");
        // Replacement preserves the complete previous output and user additions.
        File.WriteAllText(Path.Combine(output, "minimal/keep.txt"), "previous output");
        AdsCallerPackageExporter.ExportTarballsForValidation(kind, Path.Combine(output, "minimal"), false, false);
        var backup = Directory.GetDirectories(output, "minimal.previous-*");
        Check(backup.Any(p => File.ReadAllText(Path.Combine(p, "keep.txt")) == "previous output"), "Previous output preserved");
        AdsCallerPackageExporter.ExportForValidation(kind, Path.Combine(output, "installer.unitypackage"), true, true);
        Check(new FileInfo(Path.Combine(output, "installer.unitypackage")).Length > 0, "Installer format still exports");

        // Exercise paths beyond the TAR name field, including multibyte names.
        var tar = typeof(AdsCallerUpmExport).GetMethod("Tar", BindingFlags.Static | BindingFlags.NonPublic);
        using (var file = File.Create(Path.Combine(output, "long-paths.tar.gz")))
        using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
        {
            tar.Invoke(null, new object[] { gzip, "package/" + new string('a', 170) + "/test.txt", Encoding.UTF8.GetBytes("long") });
            tar.Invoke(null, new object[] { gzip, "package/日本語.txt", Encoding.UTF8.GetBytes("unicode") });
            gzip.Write(new byte[1024], 0, 1024);
        }
        Debug.Log("TARBALL_VALIDATION_PASS assertions=" + assertions);
    }
}
