using AppsFlyerSDK;
using GoogleMobileAds.Api;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AdsManager : MonoBehaviour
{
    public static AdsManager instance;

    [SerializeField] private string MaxSdkKey = "ENTER_MAX_SDK_KEY_HERE";
    [SerializeField] private string InterstitialAdUnitId = "ENTER_ANDROID_INTERSTITIAL_AD_UNIT_ID_HERE";
    [SerializeField] private string RewardedAdUnitId = "ENTER_ANDROID_REWARD_AD_UNIT_ID_HERE";
    [SerializeField] private string bannerAdUnit;
    [SerializeField] private string AppOpen3ID;

    private int interstitialRetryAttempt;
    private int rewardedRetryAttempt;

    [SerializeField] private bool isAdaptiveBanner = true;
    [SerializeField] AdPosition BannerPos = AdPosition.Top;
    public bool isTestLog = false;


    private BannerView AdView;
    private AppOpenAd AppOpen3;

    private bool isShowingBanner = false;
    private bool isBannerAutoRefreshActive = false;
    private float bannerRetryDelay = 5f;

    private bool isInterstitialLoading = false;
    private bool isRewardedLoading = false;
    private bool isAppOpenAd3Loading = false;
    private bool isFirstAdShown = false;


    private bool isShowingAppOpenAd3;
    private DateTime _expireTime3;
    private readonly TimeSpan TIMEOUT = TimeSpan.FromHours(4);

    private Action rewardCallback;

    public static bool userEnteredGameplay = false;
    private bool bannerActiveStatus = false;

    public bool isAdOrSpecialFlowActive = false;

    private float lastAppOpenCheckTime = 0f;
    private const float AppOpenCooldown = 5f; // seconds

    public float interstitialCooldown = 5f; // cooldown in seconds
    private float lastInterstitialTime = -Mathf.Infinity;

    private bool isMaxInitialized = false;
    private bool isMaxInitializing = false;
    private bool isInitialized = false;
    private bool isInitializing = false;
    private int admobInitializationAttempt = 0;

    public static event Action onInterstitialShowing;
    public static event Action onInterstitialShown;

    public float interstitialShowingDelay = 0.5f;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    private void Start()
    {
        StartCoroutine(StartInitializingAds());
        PlayerPrefs.SetInt("UserEnteredGameplay", PlayerPrefs.GetInt("UserEnteredGameplay", 0) + 1);
        Application.targetFrameRate = 60;
    }
    IEnumerator StartInitializingAds()
    {
        yield return new WaitForSeconds(0f);
        InitializeAds();
        InitializeGoogleMobileAds();
    }
    private void InitializeAds()
    {
        MaxSdkCallbacks.OnSdkInitializedEvent += sdkConfiguration =>
        {
            isMaxInitialized = true;
            isMaxInitializing = false;

            PrintLog("MAX SDK Initialized");

            InitializeInterstitialAds();
            InitializeRewardedAds();
        };

        isMaxInitializing = true;
        MaxSdk.SetSdkKey(MaxSdkKey);
        MaxSdk.InitializeSdk();
    }
    public void RetryInitializationMax()
    {
        if (isMaxInitialized || isMaxInitializing)
        {
            return;
        }

        isMaxInitializing = true;
        MaxSdk.SetSdkKey(MaxSdkKey);
        MaxSdk.InitializeSdk();
    }
    private void InitializeGoogleMobileAds()
    {
        MobileAds.SetiOSAppPauseOnBackground(true);
        MobileAds.RaiseAdEventsOnUnityMainThread = true;

        isInitialized = false;
        isInitializing = true;
        admobInitializationAttempt++;

        Debug.Log("Admob Initializing");

        MobileAds.Initialize((InitializationStatus initstatus) =>
        {
            if (initstatus == null)
            {
                OnAdmobInitializationFailed();
                return;
            }
            OnAdmobInitializationComplete();
        });
    }
    private void OnAdmobInitializationComplete()
    {
        isInitialized = true;
        isInitializing = false;
        LoadAd();

        if (GSS.AdsCaller.FbAnalytics.AppOpenStrategy != 2)
            CheckAndRequestAppOpen3();
        else
            Invoke("CheckAndRequestAppOpen3", 15f);
    }
    private void OnAdmobInitializationFailed()
    {
        isInitialized = false;
        isInitializing = false;
    }
    public void CheckAdmobInitializationStatus()
    {
        if ((isInitialized || isInitializing) && admobInitializationAttempt < 4)
            return;

        InitializeGoogleMobileAds();
    }

    #region Interstitial Ad Methods
    private void InitializeInterstitialAds()
    {
        // Attach callbacks
        MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += OnInterstitialLoadedEvent;
        MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += OnInterstitialFailedEvent;
        MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += InterstitialFailedToDisplayEvent;
        MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += OnInterstitialDismissedEvent;
        MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += OnInterstitialRevenuePaidEvent;

        // Load the first interstitial
        Invoke("LoadInterstitial", 3f);
    }

    private void LoadInterstitial()
    {
        PrintLog("Loading...");

        if (MaxSdk.IsInterstitialReady(InterstitialAdUnitId) || isInterstitialLoading)
        {
            return;
        }

        isInterstitialLoading = true;
        MaxSdk.LoadInterstitial(InterstitialAdUnitId);
    }

    private void OnInterstitialLoadedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        // Interstitial ad is ready to be shown. MaxSdk.IsInterstitialReady(interstitialAdUnitId) will now return 'true'
        PrintLog("Loaded");
        PrintLog("Interstitial loaded");
        isInterstitialLoading = false;
        // Reset retry attempt
        interstitialRetryAttempt = 0;
    }

    private void OnInterstitialFailedEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
    {
        isInterstitialLoading = false;
        // Interstitial ad failed to load. We recommend retrying with exponentially higher delays up to a maximum delay (in this case 64 seconds).
        interstitialRetryAttempt++;
        double retryDelay = Math.Pow(2, Math.Min(6, interstitialRetryAttempt));

        PrintLog("Load failed: " + errorInfo.Code + "\nRetrying in " + retryDelay + "s...");
        PrintLog("Interstitial failed to load with error code: " + errorInfo.Code);

        Invoke("LoadInterstitial", (float)retryDelay);
    }

    private void InterstitialFailedToDisplayEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
    {
        onInterstitialShown?.Invoke();
        isAdOrSpecialFlowActive = false;
        isInterstitialLoading = false;
        // Interstitial ad failed to display. We recommend loading the next ad
        PrintLog("Interstitial failed to display with error code: " + errorInfo.Code);
        LoadInterstitial();
    }

    private void OnInterstitialDismissedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        onInterstitialShown?.Invoke();
        isAdOrSpecialFlowActive = false; // Unblock AppOpen
        PrintLog("Interstitial dismissed");
        LoadInterstitial();
    }

    private void OnInterstitialRevenuePaidEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        // Interstitial ad revenue paid. Use this callback to track user revenue.
        PrintLog("Interstitial revenue paid");

        // Ad revenue
        double revenue = adInfo.Revenue;

        // Miscellaneous data
        string countryCode = MaxSdk.GetSdkConfiguration().CountryCode; // "US" for the United States, etc - Note: Do not confuse this with currency code which is "USD"!
        string networkName = adInfo.NetworkName; // Display name of the network that showed the ad (e.g. "AdColony")
        string adUnitIdentifier = adInfo.AdUnitIdentifier; // The MAX Ad Unit ID
        string placement = adInfo.Placement; // The placement this ad's postbacks are tied to

        TrackAdRevenue(adInfo);
    }

    #endregion

    #region Rewarded Ad Methods
    private void InitializeRewardedAds()
    {
        // Attach callbacks
        MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += OnRewardedAdLoadedEvent;
        MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += OnRewardedAdFailedEvent;
        MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += OnRewardedAdFailedToDisplayEvent;
        MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent += OnRewardedAdDisplayedEvent;
        MaxSdkCallbacks.Rewarded.OnAdClickedEvent += OnRewardedAdClickedEvent;
        MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += OnRewardedAdDismissedEvent;
        MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += OnRewardedAdReceivedRewardEvent;
        MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += OnRewardedAdRevenuePaidEvent;

        // Load the first RewardedAd
        Invoke("LoadRewardedAd", 5f);
    }
    private void LoadRewardedAd()
    {
        if (MaxSdk.IsRewardedAdReady(RewardedAdUnitId) || isRewardedLoading)
        {
            return;
        }

        isRewardedLoading = true;
        PrintLog("Loading...");
        MaxSdk.LoadRewardedAd(RewardedAdUnitId);
    }

    private void OnRewardedAdLoadedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        // Rewarded ad is ready to be shown. MaxSdk.IsRewardedAdReady(rewardedAdUnitId) will now return 'true'
        PrintLog("Loaded");
        PrintLog("Rewarded ad loaded");

        isRewardedLoading = false;
        // Reset retry attempt
        rewardedRetryAttempt = 0;
    }

    private void OnRewardedAdFailedEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
    {
        isRewardedLoading = false;
        // Rewarded ad failed to load. We recommend retrying with exponentially higher delays up to a maximum delay (in this case 64 seconds).
        rewardedRetryAttempt++;
        double retryDelay = Math.Pow(2, Math.Min(6, rewardedRetryAttempt));

        PrintLog("Load failed: " + errorInfo.Code + "\nRetrying in " + retryDelay + "s...");
        PrintLog("Rewarded ad failed to load with error code: " + errorInfo.Code);

        Invoke("LoadRewardedAd", (float)retryDelay);
    }

    private void OnRewardedAdFailedToDisplayEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
    {
        isAdOrSpecialFlowActive = false; // Unblock AppOpen
        isRewardedLoading = false;

        // Clear the reward callback since this ad won't give the reward
        rewardCallback = null;

        PrintLog("Rewarded ad failed to display with error code: " + errorInfo.Code);
        LoadRewardedAd();
    }

    private void OnRewardedAdDisplayedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        isRewardedLoading = false;
        PrintLog("Rewarded ad displayed");
    }

    private void OnRewardedAdClickedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        PrintLog("Rewarded ad clicked");
    }

    private void OnRewardedAdDismissedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        isAdOrSpecialFlowActive = false; // Unblock AppOpen
        // Rewarded ad is hidden. Pre-load the next ad
        PrintLog("Rewarded ad dismissed");
        LoadRewardedAd();
    }

    private void OnRewardedAdReceivedRewardEvent(string adUnitId, MaxSdk.Reward reward, MaxSdkBase.AdInfo adInfo)
    {
        // Rewarded ad was displayed and user should receive the reward
        PrintLog("Rewarded ad received reward");
        try
        {
            rewardCallback?.Invoke();   // Give reward
        }
        catch (Exception ex)
        {
            Debug.LogError(ex.Message);
        }
        rewardCallback = null; // Prevent double reward
    }

    private void OnRewardedAdRevenuePaidEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        // Rewarded ad revenue paid. Use this callback to track user revenue.
        PrintLog("Rewarded ad revenue paid");

        // Ad revenue
        double revenue = adInfo.Revenue;

        // Miscellaneous data
        string countryCode = MaxSdk.GetSdkConfiguration().CountryCode; // "US" for the United States, etc - Note: Do not confuse this with currency code which is "USD"!
        string networkName = adInfo.NetworkName; // Display name of the network that showed the ad (e.g. "AdColony")
        string adUnitIdentifier = adInfo.AdUnitIdentifier; // The MAX Ad Unit ID
        string placement = adInfo.Placement; // The placement this ad's postbacks are tied to

        TrackAdRevenue(adInfo);
    }

    #endregion

    #region Banner Ad Methods
    private void CreateBannerView()
    {
        // If we already have a banner, destroy the old one.
        if (AdView != null)
        {
            DestroyAd();
        }

        AdSize adSize;
        if (isAdaptiveBanner)
        {
            adSize = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
        }
        else
        {
            adSize = AdSize.Banner;
        }

        AdView = new BannerView(bannerAdUnit, adSize, BannerPos);

        // Listen to events the banner may raise.
        ListenToAdEvents();
    }
    private void LoadAd()
    {
        if (AdView == null)
        {
            CreateBannerView();
        }

        // Create our request used to load the ad.
        var adRequest = new AdRequest();

        // Send the request to load the ad.
        // Debug.Log("Loading banner ad.");
        AdView.LoadAd(adRequest);
    }
    private void AdPaidEvent(AdValue adValue)
    {
        Debug.LogError($"Admob On Ad Revenue : {(adValue.Value / 1000000f)} , AdValue : {adValue.Value}, Currency Code : {adValue.CurrencyCode}");

        double revenue = adValue.Value / 1000000.0;
        Dictionary<string, string> additionalParams = new Dictionary<string, string>();
        additionalParams.Add(AFAdRevenueEvent.AD_TYPE, "Banner");
        AppsFlyerAdRevenue.logAdRevenue("Admob",
                                          AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeGoogleAdMob,
                                          revenue,
                                          adValue.CurrencyCode, additionalParams);
    }
    private void DestroyAd()
    {
        if (AdView != null)
        {
            AdView.Destroy();
            AdView = null;
        }
    }
    private void ListenToAdEvents()
    {
        // Raised when an ad is loaded into the banner view.
        AdView.OnBannerAdLoaded += () =>
        {
            isBannerAutoRefreshActive = true;
            bannerRetryDelay = 5f;

            if (!isShowingBanner)
                HideBannerAd();
        };
        // Raised when an ad fails to load into the banner view.
        AdView.OnBannerAdLoadFailed += (LoadAdError error) =>
        {
            Debug.LogError("Ad Failed");
            if (!isBannerAutoRefreshActive)
            {
                Invoke(nameof(LoadAd), bannerRetryDelay);
                bannerRetryDelay = Mathf.Min(bannerRetryDelay * 2, 30f);
            }
        };
        // Raised when the ad is estimated to have earned money.
        AdView.OnAdPaid += (AdValue adValue) =>
        {
            AdPaidEvent(adValue);
        };

        AdView.OnAdClicked += () =>
        {
            isAdOrSpecialFlowActive = true;
        };

        AdView.OnAdFullScreenContentOpened += () =>
        {
            //Disable Show AppOPen
            isAdOrSpecialFlowActive= true;
        };
        // Raised when the ad closed full screen content.
        AdView.OnAdFullScreenContentClosed += () =>
        {
            //Enable Show AppOpen
            Invoke(nameof(ClearisAdOrSpecialFlowActive), 1f);
        };
    }

    void ClearisAdOrSpecialFlowActive()
    {
        isAdOrSpecialFlowActive = false;
    }

    #endregion

    #region AppOpen Methods
    private void LoadAppOpen3()
    {
        if (AppOpen3 != null)
        {
            AppOpen3.Destroy();
            AppOpen3 = null;
        }

        PrintLog("Loading AppOpen");
        isAppOpenAd3Loading = true;
        var adRequest = new AdRequest();
        AppOpenAd.Load(AppOpen3ID, adRequest, (AppOpenAd ad, LoadAdError error) =>
        {
            if (error != null)
            {
                OnAppOpen3FailedToLoad();
                return;
            }

            if (ad == null)
            {
                OnAppOpen3ReturnedEmpty();
                return;
            }

            AppOpen3 = ad;

            _expireTime3 = DateTime.Now + TIMEOUT;

            OnAppOpen3Loaded();

            ad.OnAdPaid += (AdValue adValue) =>
            {
                double revenue = adValue.Value / 1000000.0;
                Dictionary<string, string> additionalParams = new Dictionary<string, string>();
                additionalParams.Add(AFAdRevenueEvent.AD_TYPE, "AppOpen");
                AppsFlyerAdRevenue.logAdRevenue("Admob",
                                                  AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeGoogleAdMob,
                                                  revenue,
                                                  adValue.CurrencyCode, additionalParams);
            };
            // Raised when an impression is recorded for an ad.
            ad.OnAdImpressionRecorded += () =>
            { };
            ad.OnAdClicked += () =>
            { };

            // Raised when an ad opened full screen content.
            AppOpen3.OnAdFullScreenContentOpened += () =>
            {
                OnAppOpen3Shown();
            };
            // Raised when the ad closed full screen content.
            AppOpen3.OnAdFullScreenContentClosed += () =>
            {
                OnAppOpen3Closed();
            };
            // Raised when the ad failed to open full screen content.
            AppOpen3.OnAdFullScreenContentFailed += (AdError error) =>
            {
                OnAppOpen3FailedToOpen();
            };
        });
    }
    private void OnAppOpen3Loaded()
    {
        PrintLog("Loaded AppOpen");
        isAppOpenAd3Loading = false;
        if (PlayerPrefs.GetInt("UserEnteredGameplay", 0) > 1 && (GSS.AdsCaller.FbAnalytics.AppOpenStrategy == -1 || GSS.AdsCaller.FbAnalytics.AppOpenStrategy == 0))
        {
            if (!isFirstAdShown && !userEnteredGameplay)
            {
                isFirstAdShown = true;
                ShowAppOpenAd();
            }
        }
        else if (GSS.AdsCaller.FbAnalytics.AppOpenStrategy == 1)
        {
            if (!isFirstAdShown && !userEnteredGameplay)
            {
                isFirstAdShown = true;
                ShowAppOpenAd();
            }
        }
        else if (GSS.AdsCaller.FbAnalytics.AppOpenStrategy == 2)
        {
            return;
        }
    }
    private void OnAppOpen3ReturnedEmpty()
    {
        isAppOpenAd3Loading = false;
    }
    private void OnAppOpen3FailedToLoad()
    {
        isAppOpenAd3Loading = false;
    }
    private void OnAppOpen3FailedToOpen()
    {
        isShowingAppOpenAd3 = false;
        CheckAndRequestAppOpen3();
        // Restore banner only if it was showing before AppOpen
        if (bannerActiveStatus)
        {
            ShowBannerAd();
        }
    }
    private void OnAppOpen3Closed()
    {
        isShowingAppOpenAd3 = false;
        CheckAndRequestAppOpen3();
        // Restore banner only if it was showing before AppOpen
        if (bannerActiveStatus)
        {
            ShowBannerAd();
        }
    }
    private void OnAppOpen3Shown()
    {

    }
    private bool IsAppOpen3Available
    {
        get
        {
            if (!isShowingAppOpenAd3 && AppOpen3 != null && AppOpen3.CanShowAd() && DateTime.Now < _expireTime3)
            {
                return true;
            }
            return false;
        }
    }
    private void CheckAndRequestAppOpen3()
    {
        if (IsAppOpen3Available)
        {
            //AppOpen1 is Loaded
            return;
        }
        else if (isAppOpenAd3Loading)
        {
            //AppOpenAd1 Loading
            return;
        }
        LoadAppOpen3();
    }

    #endregion

    #region PublicMethods
    private bool CanShowAppOpen
    {
        get
        {
            // Block if another ad or special flow is active
            if (isAdOrSpecialFlowActive)
                return false;

            // Block if AppOpen not loaded or expired
            if (AppOpen3 == null || !AppOpen3.CanShowAd() || DateTime.Now >= _expireTime3)
                return false;

            return true;
        }
    }
    public void ShowBannerAd()
    {
        if (PlayerPrefs.GetInt("RemoveAds", 0) == 1)
            return;

        isShowingBanner = true;
        if (AdView != null)
        {
            AdView.Show();
        }
    }
    public void HideBannerAd()
    {
        isShowingBanner = false;
        if (AdView != null)
        {
            AdView.Hide();
        }
    }
    public void ShowAppOpenAd()
    {
        if (PlayerPrefs.GetInt("RemoveAds") == 1)
        {
            return;
        }
        PrintLog("Showing AppOpen 0");
        if (!isShowingAppOpenAd3 && AppOpen3 != null && AppOpen3.CanShowAd() && DateTime.Now < _expireTime3)
        {
            PrintLog("Showing AppOpen 1");
            bannerActiveStatus = isShowingBanner;
            HideBannerAd();
            isShowingAppOpenAd3 = true;
            AppOpen3.Show();
        }
        else
        {
            Invoke("CheckAndRequestAppOpen3", 2f);
        }
    }
    public void ShowInterstitial()
    {
        if (PlayerPrefs.GetInt("RemoveAds", 0) == 1)
            return;

        if (Time.time - lastInterstitialTime < interstitialCooldown)
        {
            PrintLog("Interstitial on cooldown");
            return;
        }
        StartCoroutine(showInterstitial());
    }

    public void ResetInterstitialCooldown()
    {
        lastInterstitialTime = Time.time; // Update last shown time
    }

    IEnumerator showInterstitial()
    {
        if (MaxSdk.IsInterstitialReady(InterstitialAdUnitId))
        {
            onInterstitialShowing?.Invoke();
            yield return new WaitForSecondsRealtime(interstitialShowingDelay);
            isAdOrSpecialFlowActive = true;  // Block AppOpen
            PrintLog("Showing");
            lastInterstitialTime = Time.time; // Update last shown time
            MaxSdk.ShowInterstitial(InterstitialAdUnitId);
        }
        else
        {
            PrintLog("Ad not ready");
            LoadInterstitial();
        }
        onInterstitialShown?.Invoke();
    }
    public void ShowRewardedAd(Action onReward)
    {

        if (MaxSdk.IsRewardedAdReady(RewardedAdUnitId))
        {
            isAdOrSpecialFlowActive = true;  // Block AppOpen
            rewardCallback = onReward;
            PrintLog("Showing");
            MaxSdk.ShowRewardedAd(RewardedAdUnitId);
        }
        else
        {
            PrintLog("Ad not ready");
            LoadRewardedAd();
        }
    }
    private void OnApplicationPause(bool isPaused)
    {
        if (!isPaused)
        {
            if (Time.time - lastAppOpenCheckTime < AppOpenCooldown)
                return;

            lastAppOpenCheckTime = Time.time;

            if (CanShowAppOpen)
                ShowAppOpenAd();
            else
                CheckAndRequestAppOpen3();
        }
    }

    #endregion
    private void TrackAdRevenue(MaxSdkBase.AdInfo impressionData)
    {
        double revenue = impressionData.Revenue;

        if (!string.Equals(impressionData.NetworkName, "AdMob", StringComparison.OrdinalIgnoreCase))
        {
            AdsAnalytics.LogRevenue(new AdRevenueInfo(impressionData.NetworkName,
                "AppLovin", impressionData.AdUnitIdentifier, impressionData.AdFormat, revenue));
        }

        Dictionary<string, string> additionalParams = new Dictionary<string, string>();
        additionalParams.Add(AFAdRevenueEvent.AD_UNIT, impressionData.AdUnitIdentifier);
        additionalParams.Add(AFAdRevenueEvent.AD_TYPE, impressionData.AdFormat);
        AppsFlyerAdRevenue.logAdRevenue(impressionData.NetworkName,
                                AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeApplovinMax,
                                impressionData.Revenue,
                                "USD",
                                additionalParams);
    }
    private void PrintLog(string Log)
    {
        if (isTestLog)
        {
            Debug.Log(Log);
        }
    }
    public bool AreAdsRemoved()
    {
        return PlayerPrefs.GetInt("RemoveAds", 0) == 1;
    }
}
