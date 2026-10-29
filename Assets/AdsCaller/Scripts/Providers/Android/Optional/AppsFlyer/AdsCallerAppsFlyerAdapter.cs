using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>Optional revenue integration without a compile-time AppsFlyer dependency.</summary>
public sealed class AdsCallerAppsFlyerAdapter : MonoBehaviour
{
    private AdsCallerConfig config;
    private Type revenueType;
    private Type mediationType;
    private MethodInfo logRevenue;
    public static void Install(GameObject owner, AdsCallerConfig config)
    {
        if (!config.enableAppsFlyer || FindType("AppsFlyerSDK.AppsFlyerAdRevenue") == null) return;
        var adapter = owner.GetComponent<AdsCallerAppsFlyerAdapter>();
        if (adapter == null) adapter = owner.AddComponent<AdsCallerAppsFlyerAdapter>();
        adapter.config = config;
    }
    private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
    private void OnEnable() { AdsAnalytics.RevenueLogged += OnRevenue; }
    private void OnDisable() { AdsAnalytics.RevenueLogged -= OnRevenue; }
    private void Start()
    {
        if (config == null || !config.enableAppsFlyer) return;
        revenueType = FindType("AppsFlyerSDK.AppsFlyerAdRevenue");
        mediationType = FindType("AppsFlyerSDK.AppsFlyerAdRevenueMediationNetworkType");
        if (revenueType == null || mediationType == null) return;
        logRevenue = revenueType.GetMethods().FirstOrDefault(m => m.Name == "logAdRevenue" && m.GetParameters().Length == 5);
        revenueType.GetMethod("start", Type.EmptyTypes)?.Invoke(null, null);
        revenueType.GetMethod("setIsDebug")?.Invoke(null, new object[] { config.appsFlyerDebugRevenue });
    }
    private void OnRevenue(AdRevenueInfo info)
    {
        if (config == null || !config.enableAppsFlyer || logRevenue == null ||
            double.IsNaN(info.Revenue) || double.IsInfinity(info.Revenue) || info.Revenue < 0) return;
        string network = info.MediationSource == "MAX" ? "ApplovinMax" : "GoogleAdMob";
        var mediation = Enum.Parse(mediationType, "AppsFlyerAdRevenueMediationNetworkType" + network);
        var keys = FindType("AFAdRevenueEvent");
        string unitKey = keys?.GetField("AD_UNIT")?.GetValue(null) as string ?? "ad_unit";
        string formatKey = keys?.GetField("AD_TYPE")?.GetValue(null) as string ?? "ad_type";
        logRevenue.Invoke(null, new object[] { info.NetworkName, mediation, info.Revenue, info.Currency,
            new Dictionary<string, string> { { unitKey, info.AdUnitId }, { formatKey, info.AdFormat } } });
    }
}
