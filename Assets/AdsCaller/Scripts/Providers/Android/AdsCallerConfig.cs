using UnityEngine;
using AdPosition = AdsBannerPosition;
using System;
using System.Collections.Generic;

/// <summary>
/// Data container for all Ads Caller source definitions, logic toggles, and network IDs.
/// </summary>
[CreateAssetMenu(fileName = "AdsCallerConfig", menuName = "Ads Caller/Ads Caller Config")]
public class AdsCallerConfig : ScriptableObject
{
    [Header("Ad Sources")]
    public EnumsJar.AdNetworkSource bannerSource = EnumsJar.AdNetworkSource.AdMob;
    public EnumsJar.AdNetworkSource largeBannerSource = EnumsJar.AdNetworkSource.AdMob;
    public EnumsJar.AdNetworkSource interstitialSource = EnumsJar.AdNetworkSource.MAX;
    public EnumsJar.AdNetworkSource rewardedSource = EnumsJar.AdNetworkSource.MAX;
    public EnumsJar.AdNetworkSource appOpenSource = EnumsJar.AdNetworkSource.AdMob;

    [Header("AdMob IDs")]
    public string AdMobAppId;
    public string AdMobInterstitialId, AdMobInterstitialId_Medium, AdMobInterstitialId_Low;
    public string AdMobRewardedId, AdMobRewardedId_Medium, AdMobRewardedId_Low;
    public string AdMobBannerId, AdMobBannerId_Medium, AdMobBannerId_Low;
    public string AdMobLargeBannerId, AdMobLargeBannerId_Medium, AdMobLargeBannerId_Low;
    public string AdMobAppOpenId, AdMobAppOpenId_Medium, AdMobAppOpenId_Low;

    [Header("MAX IDs")]
    public string MaxSdkKey;
    public string MaxInterstitialId;
    public string MaxRewardedId;
    public string MaxBannerId;
    public string MaxLargeBannerId;
    public string MaxAppOpenId;

    [Header("Rewarded availability feedback")]
    [Tooltip("Show AdNotAvailable for two real-time seconds when a rewarded request cannot be shown.")]
    public bool showAdNotAvailablePopup = false;
    [Tooltip("Optional override. When empty, the shared AdNotAvailable Resources prefab is used.")]
    public GameObject adNotAvailablePopup;

    [Header("General Settings")]
    public bool initializeOnAwake = true;
    public bool initializeOnStart = true;
    public bool isTestLog = false;
    public EnumsJar.AdMobStrategy adMobStrategy = EnumsJar.AdMobStrategy.Default;
    public bool isAdsBypass = false;

    [Header("Banner Settings")]
    public bool canShowBanner = true;
    public bool useAdaptiveBanner = true;
    public AdPosition defaultBannerPosition = AdPosition.Bottom;
    public bool showBannerOnSceneChange = true;
    public float bannerDelay = 2f;

    [Header("Large Banner Settings")]
    public bool canShowLargeBanner = true;
    public AdPosition defaultLargeBannerPosition = AdPosition.Bottom;

    [Header("Ad Strategy")]
    public bool isUsingRewardedAd = true;
    public bool isUsingAppOpenAd = true;
    [Range(0, 2)] public int AppOpenStrategy = 1;
    public float delayBetweenAppopen = 3f;
    public float interstitialCooldown = 5f;
    public float interstitialShowingDelay = 0.5f;

    [Header("Analytics Control")]
    public bool enableFirebase = true;

    [Header("Initialization and privacy")]
    public bool requestConsentOnInitialize = true;
    public bool tagForUnderAgeOfConsent;
    public bool showMediationDebugger;
    [Min(5)] public float initializationTimeoutSeconds = 30;

    [Header("Availability and recovery")]
    public bool canShowInterstitial = true;
    public bool allowInterstitialNetworkFallback = true;
    public bool allowRewardedNetworkFallback = true;
    [Min(1)] public float retryBaseSeconds = 2;
    [Min(1)] public float retryMaximumSeconds = 64;
    [Range(0, 0.5f)] public float retryJitter = 0.2f;
    [Min(5)] public float loadTimeoutSeconds = 45;
    [Min(5)] public float showStartTimeoutSeconds = 20;
    [Min(30)] public float fullscreenWatchdogSeconds = 300;
    [Min(0)] public float rewardCloseGraceSeconds = 0.5f;

    [Header("App open pacing")]
    [Min(0)] public float minimumBackgroundSeconds = 3;
    [Min(0)] public float appOpenInitialDelaySeconds = 15;
    [Min(0)] public float fullscreenResumeSuppressionSeconds = 3;
    [Min(1)] public float appOpenCacheHours = 4;

    [Header("Analytics and testing")]
    public bool enableAppsFlyer = true;
    public bool appsFlyerDebugRevenue;
    public bool useGoogleTestAds;
    public string[] testDeviceIds = Array.Empty<string>();
    public GameObject bypassRewardedPanel;

    public bool IsEnabled(OutAdFormat format)
    {
        switch (format)
        {
            case OutAdFormat.Banner: return canShowBanner;
            case OutAdFormat.LargeBanner: return canShowLargeBanner;
            case OutAdFormat.Interstitial: return canShowInterstitial;
            case OutAdFormat.Rewarded: return isUsingRewardedAd;
            case OutAdFormat.AppOpen: return isUsingAppOpenAd;
            default: return false;
        }
    }

    public EnumsJar.AdNetworkSource Source(OutAdFormat format)
    {
        switch (format)
        {
            case OutAdFormat.Banner: return bannerSource;
            case OutAdFormat.LargeBanner: return largeBannerSource;
            case OutAdFormat.Interstitial: return interstitialSource;
            case OutAdFormat.Rewarded: return rewardedSource;
            default: return appOpenSource;
        }
    }

    public string MaxId(OutAdFormat format)
    {
        switch (format)
        {
            case OutAdFormat.Banner: return MaxBannerId;
            case OutAdFormat.LargeBanner: return MaxLargeBannerId;
            case OutAdFormat.Interstitial: return MaxInterstitialId;
            case OutAdFormat.Rewarded: return MaxRewardedId;
            default: return MaxAppOpenId;
        }
    }

    public string[] GoogleIds(OutAdFormat format)
    {
        if (useGoogleTestAds)
        {
            string suffix = format == OutAdFormat.Interstitial ? "1033173712" :
                format == OutAdFormat.Rewarded ? "5224354917" :
                format == OutAdFormat.AppOpen ? "9257395921" : "6300978111";
            return new[] { "ca-app-pub-3940256099942544/" + suffix };
        }
        string[] ids;
        switch (format)
        {
            case OutAdFormat.Banner: ids = new[] { AdMobBannerId, AdMobBannerId_Medium, AdMobBannerId_Low }; break;
            case OutAdFormat.LargeBanner: ids = new[] { AdMobLargeBannerId, AdMobLargeBannerId_Medium, AdMobLargeBannerId_Low }; break;
            case OutAdFormat.Interstitial: ids = new[] { AdMobInterstitialId, AdMobInterstitialId_Medium, AdMobInterstitialId_Low }; break;
            case OutAdFormat.Rewarded: ids = new[] { AdMobRewardedId, AdMobRewardedId_Medium, AdMobRewardedId_Low }; break;
            default: ids = new[] { AdMobAppOpenId, AdMobAppOpenId_Medium, AdMobAppOpenId_Low }; break;
        }
        var configured = new List<string>();
        for (int i = 0; i < (adMobStrategy == EnumsJar.AdMobStrategy.HighMediumLow ? 3 : 1); i++)
            if (!string.IsNullOrWhiteSpace(ids[i]) && !configured.Contains(ids[i].Trim())) configured.Add(ids[i].Trim());
        return configured.ToArray();
    }

    public bool IsNetworkFallbackEnabled(OutAdFormat format) =>
        format == OutAdFormat.Interstitial && allowInterstitialNetworkFallback ||
        format == OutAdFormat.Rewarded && allowRewardedNetworkFallback;

    public bool Uses(OutAdFormat format, EnumsJar.AdNetworkSource network)
    {
        if (!IsEnabled(format)) return false;
        return (Source(format) == network || IsNetworkFallbackEnabled(format)) &&
            (network == EnumsJar.AdNetworkSource.MAX ? !string.IsNullOrWhiteSpace(MaxId(format)) : GoogleIds(format).Length > 0);
    }

    public IEnumerable<string> ValidateConfiguration()
    {
        foreach (OutAdFormat format in Enum.GetValues(typeof(OutAdFormat)))
            if (IsEnabled(format) && !Uses(format, Source(format)))
                yield return format + ": selected network has no configured ad unit.";
        bool max = false, google = false;
        foreach (OutAdFormat format in Enum.GetValues(typeof(OutAdFormat)))
        { max |= Uses(format, EnumsJar.AdNetworkSource.MAX); google |= Uses(format, EnumsJar.AdNetworkSource.AdMob); }
        if (max && string.IsNullOrWhiteSpace(MaxSdkKey)) yield return "MAX SDK key is missing.";
        if (google && !useGoogleTestAds && string.IsNullOrWhiteSpace(AdMobAppId)) yield return "AdMob app ID is missing.";
        if (!requestConsentOnInitialize) yield return "Consent is externally managed: call SetConsentReady after your privacy flow.";
    }

    private void OnValidate()
    {
        bannerDelay = Mathf.Max(0, bannerDelay);
        interstitialCooldown = Mathf.Max(0, interstitialCooldown);
        interstitialShowingDelay = Mathf.Max(0, interstitialShowingDelay);
        delayBetweenAppopen = Mathf.Max(0, delayBetweenAppopen);
        retryBaseSeconds = Mathf.Max(1, retryBaseSeconds);
        retryMaximumSeconds = Mathf.Max(retryBaseSeconds, retryMaximumSeconds);
        retryJitter = Mathf.Clamp(retryJitter, 0, 0.5f);
        initializationTimeoutSeconds = Mathf.Max(5, initializationTimeoutSeconds);
        loadTimeoutSeconds = Mathf.Max(5, loadTimeoutSeconds);
        showStartTimeoutSeconds = Mathf.Max(5, showStartTimeoutSeconds);
        fullscreenWatchdogSeconds = Mathf.Max(30, fullscreenWatchdogSeconds);
        rewardCloseGraceSeconds = Mathf.Clamp(rewardCloseGraceSeconds, 0, 5);
        appOpenCacheHours = Mathf.Clamp(appOpenCacheHours, 1, 4);
        minimumBackgroundSeconds = Mathf.Max(0, minimumBackgroundSeconds);
        appOpenInitialDelaySeconds = Mathf.Max(0, appOpenInitialDelaySeconds);
        fullscreenResumeSuppressionSeconds = Mathf.Max(0, fullscreenResumeSuppressionSeconds);
        AppOpenStrategy = Mathf.Clamp(AppOpenStrategy, 0, 2);
    }


    // Mappings for the AdsCredentialsPopup Wizard
    public string InterstitialAdUnitId { get => MaxInterstitialId; set => MaxInterstitialId = value; }
    public string RewardedAdUnitId { get => MaxRewardedId; set => MaxRewardedId = value; }
    public string BannerAdUnitId { get => MaxBannerId; set => MaxBannerId = value; }
    public string LargeBannerAdUnitId { get => MaxLargeBannerId; set => MaxLargeBannerId = value; }
    public string AppOpenAdUnitId { get => MaxAppOpenId; set => MaxAppOpenId = value; }
}
