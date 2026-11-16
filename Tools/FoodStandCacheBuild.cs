using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Compile in memory in the actual Food Stand Editor; never imported into Assets.
public static class FoodStandCacheBuild
{
    const string Expected = "D:/Sam_Data/Projects_Amazon/AL/com.ama.al.food.stand";
    static void Guard()
    {
        if (!Application.dataPath.Replace('\\', '/').Equals(Expected + "/Assets", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Food Stand Editor required");
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Exit Play Mode first");
    }
    public static string Import(string variant)
    {
        Guard();
        if (variant != "baseline" && variant != "threaded" && variant != "threaded-final" && variant != "threaded-final-160519") throw new Exception("Unknown variant");
        string folder = Expected + "/AdsCallerPackages/CacheThreading-20261110/" + variant;
        UnityEditor.PackageManager.Client.AddAndRemove(Directory.GetFiles(folder, "*.tgz").Select(p => "file:" + p.Replace('\\', '/')).ToArray());
        return "Import requested: " + variant;
    }
    public static string Status()
    {
        Guard();
        var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(CatalogLoader).Assembly);
        return "compiling=" + EditorApplication.isCompiling + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path + " dirty=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty + " package=" + info.resolvedPath;
    }
    public static string StartBuild(string output, string receipt)
    {
        Guard();
        if (EditorApplication.isCompiling) throw new Exception("Compilation pending");
        EditorApplication.delayCall += () => Build(output, receipt);
        return "Food Stand validation build scheduled";
    }
    static void Build(string output, string receipt)
    {
        var target = NamedBuildTarget.Android;
        string id = PlayerSettings.GetApplicationIdentifier(target);
        bool keystore = PlayerSettings.Android.useCustomKeystore, bundle = EditorUserBuildSettings.buildAppBundle;
        int code = PlayerSettings.Android.bundleVersionCode;
        var http = PlayerSettings.insecureHttpOption;
        byte[] settings = File.ReadAllBytes("ProjectSettings/ProjectSettings.asset");
        try
        {
            PlayerSettings.SetApplicationIdentifier(target, "com.adscaller.foodstand.cachevalidation");
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.bundleVersionCode = 10;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.Android, locationPathName = output, options = BuildOptions.Development
            });
            File.WriteAllText(receipt, report.summary.result + "\nErrors=" + report.summary.totalErrors + "\nWarnings=" + report.summary.totalWarnings + "\nBytes=" + report.summary.totalSize + "\nDuration=" + report.summary.totalTime);
        }
        catch (Exception e) { File.WriteAllText(receipt, "FAILED\n" + e); Debug.LogException(e); }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(target, id);
            PlayerSettings.Android.useCustomKeystore = keystore;
            PlayerSettings.Android.bundleVersionCode = code;
            PlayerSettings.insecureHttpOption = http;
            EditorUserBuildSettings.buildAppBundle = bundle;
            File.WriteAllBytes("ProjectSettings/ProjectSettings.asset", settings);
        }
    }
}
