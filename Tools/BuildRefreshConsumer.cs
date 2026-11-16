using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class BuildRefreshConsumer
{
    public static string Import(string folder)
    {
        const string expected = "D:/Sam_Data/Projects_Amazon/AL/com.ama.al.food.stand";
        if (Application.dataPath.Replace('\\', '/') != expected + "/Assets") throw new Exception("Food Stand Editor required");
        if (!Path.GetFullPath(folder).Replace('\\', '/').StartsWith(expected + "/AdsCallerPackages/BuildRefreshPause-", StringComparison.OrdinalIgnoreCase)) throw new Exception("Unexpected stage path");
        UnityEditor.PackageManager.Client.AddAndRemove(Directory.GetFiles(folder, "*.tgz").Select(p => "file:" + p.Replace('\\', '/')).ToArray());
        return "Package import requested";
    }
    public static string Status()
    {
        var assembly = typeof(OutBuild.BuildController).Assembly;
        var type = assembly.GetType("OutBuild.BuildRefreshPause");
        return "buildPauseInstalled=" + (type != null) + " compiling=" + EditorApplication.isCompiling +
            " package=" + UnityEditor.PackageManager.PackageInfo.FindForAssembly(assembly).resolvedPath;
    }
    public static string Refresh()
    {
        AssetDatabase.Refresh();
        return "Refreshed after removing temporary validation sources";
    }
}
