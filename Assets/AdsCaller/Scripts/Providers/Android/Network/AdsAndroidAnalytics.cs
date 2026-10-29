using System;
using System.Reflection;
using UnityEngine;

/// <summary>SDK-free bridge. Optional assemblies are never dependencies of the Android provider.</summary>
public sealed class AdsAndroidAnalytics : MonoBehaviour
{
    public static void Install(GameObject owner, AdsCallerConfig config)
    {
        if (config.enableFirebase) InstallAdapter("AdsCallerFirebaseAdapter, AdsCaller.Firebase", owner, config);
        if (config.enableAppsFlyer) InstallAdapter("AdsCallerAppsFlyerAdapter, AdsCaller.AppsFlyer", owner, config);
    }
    private static void InstallAdapter(string name, GameObject owner, AdsCallerConfig config)
    {
        var type = Type.GetType(name);
        if (type == null) { Debug.LogWarning("[Ads Caller] Optional analytics adapter is unavailable: " + name); return; }
        type.GetMethod("Install", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, new object[] { owner, config });
    }
}
