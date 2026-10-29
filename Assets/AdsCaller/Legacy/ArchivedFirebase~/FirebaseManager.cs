#if ADSCALLER_FIREBASE
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Firebase;
using Firebase.Extensions;
using Firebase.RemoteConfig;
using Firebase.Analytics;
using System;
using GoogleMobileAds.Api;
using AppsFlyerSDK;

public class FirebaseManager
{
    private static FirebaseManager _Instance;
    public static FirebaseManager Instance
    {
        get
        {
            if (_Instance == null)
                _Instance = new FirebaseManager();
            return _Instance;
        }
    }

    // --- State Variables ---
    private bool _FirebaseOkToUse = false;
    private Dictionary<string, object> defaults;

    // --- Config Variables (Formerly set in Monelytica) ---
    public bool EnableNativeAds = true;
    public bool EnableNativeAdsRevenuePostBack = true;
    public bool DisableSDKOnLowMemory = false;
    public bool LogAdRequests = false;
    public bool LogBannerAdData = false;
    private string AdsJson = "";

    // --- Enums (Localized to remove Monelytica dependency) ---
    public enum LevelType { Classic, Boss, Multiplayer, Challenge, MetaGame, Puzzle, Mode1, Mode2, Mode3 }
    public enum LevelStatus { LevelStart, LevelFailed, LevelComplete, LevelSkip }
    public enum AdFormats { Banner, MedRect, OpenAd, Interestitial, RewardedVideo, RewardedInterestitial, NativeAds }
    public enum AdStatus { AdRequest, AdClick, AdPaid, AdFailedToShow, ShowAdRequested, AdFailedToShowIsNull }
    public enum LevelFailReason { NotApplicable, OutOfTime, OutOfMoves, Collided, OutOfHealth }
    public enum PowerUpNames { PowerUp1, PowerUp2, PowerUp3, PowerUp4, PowerUp5, PowerUp6, PowerUp7, PowerUp8, PowerUp9, PowerUp10 }

    // Replaces Monelytica.Placeholders
    public enum AdPlaceholders { MainMenu, LevelComplete, GameOver, Shop, Pause, Settings, Default }

    // --- Core Logging Logic ---

    private void LogInternal(string msg)
    {
        // Simple Unity Debug Log wrapper
        Debug.Log($"[FirebaseManager] {msg}");
    }

    private int GetUserDay()
    {
        // Simple logic to calculate Day N retention
        // Assuming "InstallDate" is stored in PlayerPrefs as a binary long
        if (!PlayerPrefs.HasKey("InstallDate"))
        {
            PlayerPrefs.SetString("InstallDate", DateTime.Now.ToBinary().ToString());
            PlayerPrefs.Save();
            return 0;
        }

        long temp = Convert.ToInt64(PlayerPrefs.GetString("InstallDate"));
        DateTime startDate = DateTime.FromBinary(temp);
        return (DateTime.Now - startDate).Days;
    }

    // --- Level Progression ---

    public void logLevelProgression(LevelStatus levelStatus, LevelType levelType, int LevelNumber, LevelFailReason levelFailReason)
    {
#if UNITY_EDITOR
        return;
#endif
        try
        {
            LogInternal($"ProgressionEvent:: {levelStatus}:{levelType}:{LevelNumber}:{levelFailReason}");

            // 1. Firebase Log
            if (_FirebaseOkToUse)
            {
                FirebaseAnalytics.LogEvent(levelStatus.ToString(),
                    new Parameter("LevelType", levelType.ToString()),
                    new Parameter("LevelNo", LevelNumber),
                    new Parameter("LevelFailReason", levelFailReason.ToString()),
                    new Parameter("CurrentDay", GetUserDay())
                );
            }

            // 2. AppsFlyer Log
            Dictionary<string, string> afParams = new Dictionary<string, string>();
            afParams.Add("af_level", LevelNumber.ToString());
            afParams.Add("af_score", levelType.ToString()); // Mapping Type to Score or similar
            afParams.Add("af_content_id", levelFailReason.ToString());
            AppsFlyer.sendEvent(levelStatus.ToString(), afParams);

        }
        catch (Exception e) { LogInternal("Exception logging progression: " + e.ToString()); }
    }

    // --- Ads Data (AdMob) ---

    public void logAdmobData(AdStatus adStatus, AdFormats adFormat, AdPlaceholders placeholderName, string subPlaceholder, AdValue admobData)
    {
#if UNITY_EDITOR
        return;
#endif
        try
        {
            if (!_FirebaseOkToUse) return;

            // 1. Firebase
            var parameters = new List<Parameter>
            {
                new Parameter("Placeholder", placeholderName.ToString()),
                new Parameter("SubPlaceholder", subPlaceholder),
                new Parameter("AdSource", "Admob"),
                new Parameter("AdFormat", adFormat.ToString()),
                new Parameter("CurrentDay", GetUserDay())
            };

            double revenue = 0;
            if (admobData != null) revenue = admobData.Value / 1000000f;

            if (adStatus == AdStatus.AdPaid)
            {
                parameters.Add(new Parameter("Currency", admobData?.CurrencyCode ?? "USD"));
                parameters.Add(new Parameter("value", revenue));
            }

            FirebaseAnalytics.LogEvent(adStatus.ToString(), parameters.ToArray());

            // 2. AppsFlyer
            if (adStatus == AdStatus.AdPaid && admobData != null)
            {
                Dictionary<string, string> afAdParams = new Dictionary<string, string>
                {
                    { "af_adrev_ad_type", adFormat.ToString() },
                    { "af_currency", admobData.CurrencyCode },
                    { "af_revenue", revenue.ToString() }
                };
                AppsFlyer.sendEvent("ad_revenue", afAdParams);
            }
        }
        catch (Exception e) { LogInternal($"Exception logging AdmobData: {e}"); }
    }

    // --- Power Ups ---

    public void logPowerUpUsage(PowerUpNames powerUpNameStandardized, string powerUpNameAsPerGame)
    {
#if UNITY_EDITOR
        return;
#endif
        try
        {
            // 1. Firebase
            if (_FirebaseOkToUse)
            {
                FirebaseAnalytics.LogEvent("PowerUpUsed",
                    new Parameter("StandardPowerUpName", powerUpNameStandardized.ToString()),
                    new Parameter("GamePowerUpName", powerUpNameAsPerGame)
                );
            }

            // 2. AppsFlyer
            Dictionary<string, string> afParams = new Dictionary<string, string>
            {
                { "af_content_type", powerUpNameStandardized.ToString() },
                { "af_content_id", powerUpNameAsPerGame }
            };
            AppsFlyer.sendEvent("af_content_view", afParams);
        }
        catch (Exception e) { LogInternal($"Exception logging PowerUp: {e}"); }
    }

    // --- IAP ---

//    public void logPurchaseData(UnityEngine.Purchasing.Product currentProduct)
//    {
//#if UNITY_EDITOR
//        return;
//#endif
//        try
//        {
//            // 1. Firebase
//            if (_FirebaseOkToUse)
//            {
//                FirebaseAnalytics.LogEvent("InAppPurchased",
//                    new Parameter("Title", currentProduct.metadata.localizedTitle),
//                    new Parameter("Currency", currentProduct.metadata.isoCurrencyCode),
//                    new Parameter("revenue", (float)currentProduct.metadata.localizedPrice),
//                    new Parameter("value", (float)currentProduct.metadata.localizedPrice)
//                );
//            }

//            // 2. AppsFlyer
//            Dictionary<string, string> afParams = new Dictionary<string, string>
//            {
//                { AFInAppEvents.CURRENCY, currentProduct.metadata.isoCurrencyCode },
//                { AFInAppEvents.REVENUE, currentProduct.metadata.localizedPrice.ToString() },
//                { AFInAppEvents.CONTENT_ID, currentProduct.definition.id }
//            };
//            AppsFlyer.sendEvent(AFInAppEvents.PURCHASE, afParams);
//        }
//        catch (Exception e) { LogInternal($"Exception logging Purchase: {e}"); }
//    }

    // --- Initialization ---

    public void InitializeFirebase()
    {
        LogInternal("Initializing Firebase...");

#if UNITY_EDITOR
        _FirebaseOkToUse = true; // Fake it in editor
        return;
#else
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWith(task =>
        {
            var dependencyStatus = task.Result;
            if (dependencyStatus == Firebase.DependencyStatus.Available)
            {
                // Initialize Analytics
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                
                // Initialize Remote Config
                defaults = new Dictionary<string, object>
                {
                    { "AdsConfig", "" },
                    { "LTVjson", "" } 
                };
                
                FirebaseRemoteConfig.DefaultInstance.SetDefaultsAsync(defaults).ContinueWithOnMainThread(t =>
                {
                    _FirebaseOkToUse = true;
                    LogInternal("Firebase Ready.");
                    FetchRemoteConfig();
                });
            }
            else
            {
                LogInternal($"Could not resolve Firebase dependencies: {dependencyStatus}");
            }
        });
#endif
    }

    private void FetchRemoteConfig()
    {
        FirebaseRemoteConfig.DefaultInstance.FetchAsync(TimeSpan.FromHours(12)).ContinueWithOnMainThread(task =>
        {
            FirebaseRemoteConfig.DefaultInstance.ActivateAsync().ContinueWithOnMainThread(activateTask =>
            {
                ApplyRemoteSettings();
            });
        });
    }

    private void ApplyRemoteSettings()
    {
        // Example of applying remote values directly to this manager
        // Replacing the complex Monelytica getters with direct RemoteConfig calls

        try
        {
            AdsJson = FirebaseRemoteConfig.DefaultInstance.GetValue("AdsConfig").StringValue;
            EnableNativeAds = FirebaseRemoteConfig.DefaultInstance.GetValue("EnableNativeAds").BooleanValue;
            DisableSDKOnLowMemory = FirebaseRemoteConfig.DefaultInstance.GetValue("DisableSDKOnLowMemory").BooleanValue;

            LogInternal("Remote Config Fetched & Applied.");
        }
        catch (Exception e)
        {
            LogInternal("Error applying remote settings: " + e.Message);
        }
    }

    // --- Generic Event Loggers ---

    public void LogEvent(string eventName)
    {
        if (_FirebaseOkToUse) FirebaseAnalytics.LogEvent(eventName);
        AppsFlyer.sendEvent(eventName, new Dictionary<string, string>());
    }

    public void LogEventWithStringValueParameter(string eventName, string parameterName, string parameterValue)
    {
        if (_FirebaseOkToUse) FirebaseAnalytics.LogEvent(eventName, parameterName, parameterValue);

        Dictionary<string, string> afParams = new Dictionary<string, string>();
        afParams.Add(parameterName, parameterValue);
        AppsFlyer.sendEvent(eventName, afParams);
    }

    // --- Utility Getters ---

    public bool isFirebaseOkToUse() { return _FirebaseOkToUse; }

    public string GetRemoteValueString(string key, string defaultValue)
    {
        if (!_FirebaseOkToUse) return defaultValue;
        return FirebaseRemoteConfig.DefaultInstance.GetValue(key).StringValue;
    }

    public bool GetRemoteValueBool(string key, bool defaultValue)
    {
        if (!_FirebaseOkToUse) return defaultValue;
        return FirebaseRemoteConfig.DefaultInstance.GetValue(key).BooleanValue;
    }

    public long GetRemoteLong(string key, long defaultValue)
    {
        if (!_FirebaseOkToUse) return defaultValue;
        return FirebaseRemoteConfig.DefaultInstance.GetValue(key).LongValue;
    }
}
#endif
