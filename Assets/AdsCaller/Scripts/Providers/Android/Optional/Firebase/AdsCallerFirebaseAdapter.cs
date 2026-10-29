using System;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>Discovers the official Firebase SDK without any compile-time SDK dependency.</summary>
public sealed class AdsCallerFirebaseAdapter : MonoBehaviour
{
    private AdsCallerConfig config;
    private bool firebaseReady;
    private MethodInfo logEvent, logParameters;
    private Type parameterType;

    private static Type FindType(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var type = assembly.GetType(name, false);
            if (type != null) return type;
        }
        return null;
    }

    public static void Install(GameObject owner, AdsCallerConfig config)
    {
        if (!config.enableFirebase || FindType("Firebase.FirebaseApp") == null ||
            FindType("Firebase.Analytics.FirebaseAnalytics") == null) return;
        var adapter = owner.GetComponent<AdsCallerFirebaseAdapter>();
        if (adapter == null) adapter = owner.AddComponent<AdsCallerFirebaseAdapter>();
        adapter.config = config;
    }

    private void OnEnable() { AdsAnalytics.EventLogged += OnEvent; AdsAnalytics.RevenueLogged += OnRevenue; }
    private void OnDisable() { AdsAnalytics.EventLogged -= OnEvent; AdsAnalytics.RevenueLogged -= OnRevenue; }

    // Poll on Unity's main thread; this does not require Firebase.TaskExtension.dll.
    private IEnumerator Start()
    {
        if (config == null || !config.enableFirebase) yield break;
        var app = FindType("Firebase.FirebaseApp");
        var analytics = FindType("Firebase.Analytics.FirebaseAnalytics");
        parameterType = FindType("Firebase.Analytics.Parameter");
        if (app == null || analytics == null || parameterType == null) yield break;
        logEvent = analytics.GetMethod("LogEvent", new[] { typeof(string) });
        logParameters = analytics.GetMethod("LogEvent", new[] { typeof(string), parameterType.MakeArrayType() });
        Task task = null;
        try
        {
            task = app.GetMethod("CheckAndFixDependenciesAsync", Type.EmptyTypes)?.Invoke(null, null) as Task;
        }
        catch (Exception exception) { Logger.Warn("[AdsCaller/Analytics] Firebase initialization failed: " + exception.GetBaseException().Message); }
        if (task == null) yield break;
        while (!task.IsCompleted) yield return null;
        if (task.IsFaulted)
        {
            Logger.Warn("[AdsCaller/Analytics] Firebase initialization failed: " + task.Exception.GetBaseException().Message);
            yield break;
        }
        if (task.IsCanceled) yield break;
        firebaseReady = task.GetType().GetProperty("Result")?.GetValue(task)?.ToString() == "Available";
        if (GSS.AdsCaller.FbAnalytics.Instance != null) GSS.AdsCaller.FbAnalytics.Instance.firebaseInitialized = firebaseReady;
        if (!firebaseReady) Logger.Warn("[AdsCaller/Analytics] Firebase dependencies unavailable.");
    }

    private void OnEvent(string name, AdsAnalyticsDestination destination)
    {
        if (firebaseReady && config != null && config.enableFirebase && (destination & AdsAnalyticsDestination.Firebase) != 0)
            logEvent?.Invoke(null, new object[] { name });
    }

    private void OnRevenue(AdRevenueInfo info)
    {
        if (!firebaseReady || config == null || !config.enableFirebase || logParameters == null ||
            double.IsNaN(info.Revenue) || double.IsInfinity(info.Revenue) || info.Revenue < 0) return;
        var parameters = Array.CreateInstance(parameterType, 6);
        parameters.SetValue(Activator.CreateInstance(parameterType, "ad_platform", info.MediationSource), 0);
        parameters.SetValue(Activator.CreateInstance(parameterType, "ad_source", info.NetworkName), 1);
        parameters.SetValue(Activator.CreateInstance(parameterType, "ad_unit_name", info.AdUnitId), 2);
        parameters.SetValue(Activator.CreateInstance(parameterType, "ad_format", info.AdFormat), 3);
        parameters.SetValue(Activator.CreateInstance(parameterType, "value", info.Revenue), 4);
        parameters.SetValue(Activator.CreateInstance(parameterType, "currency", info.Currency), 5);
        logParameters.Invoke(null, new object[] { "ad_impression", parameters });
    }
}
