//using AppsFlyerSDK;
//using GoogleMobileAds.Api;
//using GoogleMobileAds.Common;

//using GoogleMobileAds.Mediation.IronSource.Api;
//using GoogleMobileAds.Mediation.LiftoffMonetize.Api;
//using GoogleMobileAds.Mediation.Pangle.Api;
//using GoogleMobileAds.Mediation.UnityAds.Api;
//using GoogleMobileAds.Mediation.DTExchange.Api;
//using GoogleMobileAds.Mediation.AppLovin.Api;
//// Install Google Ad Mob Mediations from Google's Developer site to use these namespaces.

//using GoogleMobileAds.Ump.Api;
//using System;
//using System.Collections;
//using System.Collections.Generic;
//using UnityEngine;
//using UnityEngine.SceneManagement;

//public class AdsManager_AdMobWaterfall : MonoBehaviour
//{
//    public static AdsManager_AdMobWaterfall instance;

//    [Header("Enter Admob Ad Unit ID's Here")]
//    [SerializeField]
//    private string AdmobBanner1ID = "ca-app-pub-3940256099942544/6300978111";
//    [SerializeField]
//    private string AdmobBanner2ID = "ca-app-pub-3940256099942544/6300978111";
//    [SerializeField]
//    private string AdmobBanner3ID = "ca-app-pub-3940256099942544/6300978111";
//    [SerializeField]
//    private string AdmobMREC1ID = "ca-app-pub-3940256099942544/6300978111";
//    [SerializeField]
//    private string AdmobMREC2ID = "ca-app-pub-3940256099942544/6300978111";
//    [SerializeField]
//    private string AdmobMREC3ID = "ca-app-pub-3940256099942544/6300978111";
//    [SerializeField]
//    private string Interstitial1ID = "ca-app-pub-3940256099942544/1033173712";
//    [SerializeField]
//    private string Interstitial2ID = "ca-app-pub-3940256099942544/1033173712";
//    [SerializeField]
//    private string Interstitial3ID = "ca-app-pub-3940256099942544/1033173712";
//    [SerializeField]
//    private string Rewarded1ID = "ca-app-pub-3940256099942544/5224354917";
//    [SerializeField]
//    private string Rewarded2ID = "ca-app-pub-3940256099942544/5224354917";
//    [SerializeField]
//    private string Rewarded3ID = "ca-app-pub-3940256099942544/5224354917";
//    [SerializeField]
//    private string AppOpen1ID = "ca-app-pub-3940256099942544/3419835294";
//    [SerializeField]
//    private string AppOpen2ID = "ca-app-pub-3940256099942544/3419835294";
//    [SerializeField]
//    private string AppOpen3ID = "ca-app-pub-3940256099942544/3419835294";


//    [SerializeField]
//    private AdPosition BannerAdPosition;

//    [SerializeField]
//    private bool isBannerLoadOnStart = false;

//    // App open ads can be preloaded for up to 4 hours.
//    private readonly TimeSpan TIMEOUT = TimeSpan.FromHours(4);

//    private DateTime _expireTime1;
//    private DateTime _expireTime2;
//    private DateTime _expireTime3;

//    private AppOpenAd AppOpen1;
//    private AppOpenAd AppOpen2;
//    private AppOpenAd AppOpen3;


//    private BannerView AdmobBanner1View;
//    private BannerView AdmobBanner2View;
//    private BannerView AdmobBanner3View;

//    private BannerView AdmobMREC1View;
//    private BannerView AdmobMREC2View;
//    private BannerView AdmobMREC3View;

//    private InterstitialAd Interstitial1;
//    private InterstitialAd Interstitial2;
//    private InterstitialAd Interstitial3;

//    private RewardedAd Rewarded1;
//    private RewardedAd Rewarded2;
//    private RewardedAd Rewarded3;

//    private bool isInitialized = false;
//    private bool isInitializing = false;

//    private bool isAdmobBanner1Loaded = false;
//    private bool isAdmobBanner1Loading = false;

//    private bool isAdmobBanner2Loading = false;
//    private bool isAdmobBanner2Loaded = false;

//    private bool isAdmobBanner3Loading = false;
//    private bool isAdmobBanner3Loaded = false;

//    private bool isAdmobMREC1Loading = false;
//    private bool isAdmobMREC1Loaded = false;
//    private bool isAdmobMREC2Loading = false;
//    private bool isAdmobMREC2Loaded = false;
//    private bool isAdmobMREC3Loading = false;
//    private bool isAdmobMREC3Loaded = false;

//    private bool isShowingBanner = false;

//    private bool isInterstitial1Loading = false;
//    private bool isInterstitial2Loading = false;
//    private bool isInterstitial3Loading = false;

//    private bool isRewarded1Loading = false;
//    private bool isRewarded2Loading = false;
//    private bool isRewarded3Loading = false;

//    private bool isAppOpenAd1Loading = false;
//    private bool isAppOpenAd2Loading = false;
//    private bool isAppOpenAd3Loading = false;

//    private bool isShowingAppOpenAd1;
//    private bool isShowingAppOpenAd2;
//    private bool isShowingAppOpenAd3;

//    private bool isShowingAd = false;

//    public static event Action onInterstitialShowing;
//    public static event Action onInterstitialShown;
//    public bool IsShowingAd
//    {
//        get
//        {
//            return isShowingAd;
//        }
//        set
//        {
//            isShowingAd = value;
//            if (isShowingAd)
//                onInterstitialShowing?.Invoke();
//            else
//                onInterstitialShown?.Invoke();
//        }
//    }

//    [HideInInspector]
//    public bool canShowAppOpen = false;

//    private ConsentForm _consentForm;

//    private bool isConsentLoaded = false;
//    private bool isConsentLoading = false;
//    private bool ShowConsentOnLoad = false;

//    private bool isBannerAutoRefreshActive = false;
//    private bool isMRECAutoRefreshActive = false;

//    private float bannerRetryDelay = 5f;
//    private bool bannerActiveStatus = false;

//    private int admobInitializationAttempt = 0;

//    private bool canShowInterstitial = true; // initially true

//    private float lastAdTime = -999f;
//    public int interstitialCooldown = -1; // seconds

//    private bool isMRECInitialRetryActive = true; // track initial retry
//    private float mrecRetryDelay = 5f;           // initial retry delay in seconds
//    private bool isShowingMREC = false;

//    private void Awake()
//    {
//        if (instance == null)
//        {
//            instance = this;
//            DontDestroyOnLoad(instance);
//        }
//        else
//        {
//            Destroy(gameObject);
//            return;
//        }
//    }

//    // Start is called before the first frame update
//    void Start()
//    {
//        try
//        {
//            InitializeGoogleMobileAds();
//        }
//        catch (Exception ex)
//        {
//            // Debug.LogError("Error Comes on Admob Initializing : " + ex.Message.ToString());
//        }

//        try
//        {
//            // This is used to launch the loaded ad when we open the app.
//            AppStateEventNotifier.AppStateChanged += OnAppStateChanged;
//        }
//        catch (Exception ex)
//        {
//            //Debug.LogError("The Issue On Subscribing to AppStateChange is: " + ex.Message.ToString());
//        }

//        PlayerPrefs.SetInt("UserEnteredGameplay", PlayerPrefs.GetInt("UserEnteredGameplay", 0) + 1);
//        PlayerPrefs.Save();
//    }
//    private void InitializeGoogleMobileAds()
//    {
//        MobileAds.SetiOSAppPauseOnBackground(true);
//        MobileAds.RaiseAdEventsOnUnityMainThread = true;

//        isInitialized = false;
//        isInitializing = true;
//        admobInitializationAttempt++;

//        Debug.Log("Admob Initializing");

//        UnityAds.SetConsentMetaData("gdpr.consent", true);
//        UnityAds.SetConsentMetaData("privacy.consent", true);
//        IronSource.SetMetaData("do_not_sell", "true");
//        LiftoffMonetize.SetCCPAStatus(true);
//        Pangle.SetGDPRConsent(0);
//        Pangle.SetPAConsent(0);
//        DTExchange.SetGDPRConsent(true);
//        DTExchange.SetGDPRConsentString("myGDPRConsentString");
//        DTExchange.SetCCPAString("myCCPAConsentString");
//        AppLovin.SetHasUserConsent(true);
//        AppLovin.SetDoNotSell(true);

//        // Debug.LogError("Initializing Admob 2");
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\n Google Mobile Ads Initializing.";
//        MobileAds.Initialize((InitializationStatus initstatus) =>
//        {
//            if (initstatus == null)
//            {
//                OnAdmobInitializationFailed();
//                return;
//            }

//            // If you use mediation, you can check the status of each adapter.
//            var adapterStatusMap = initstatus.getAdapterStatusMap();
//            if (adapterStatusMap != null)
//            {
//                foreach (var item in adapterStatusMap)
//                {
//                    Debug.Log(string.Format("Adapter {0} is {1}",
//                        item.Key,
//                        item.Value.InitializationState));
//                }
//            }
//            else
//            {
//                Debug.LogError("Adapter is NULL");
//            }

//            OnAdmobInitializationComplete();
//        });
//    }

//    private void OnDestroy()
//    {
//        // Always unlisten to events when complete.
//        AppStateEventNotifier.AppStateChanged -= OnAppStateChanged;
//    }
//    private void OnAdmobInitializationComplete()
//    {
//        //Debug.LogError("ADMOB Initialization Complete");

//        isInitialized = true;
//        canShowAppOpen = true;
//        isInitializing = false;

//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nGoogle Mobile Ads initialization complete.";
//        if (isBannerLoadOnStart)
//        {
//            Invoke("LoadBanner1", 2f);
//        }
//        Invoke("CheckAndRequestInterstitial1", 6f);
//        Invoke("CheckAndRequestRewardedAd1", 9f);

//        Invoke(nameof(LoadMREC1), 10f);

//        if (FbAnalytics.AppOpenStrategy != 2)
//            CheckAndRequestAppOpen3();
//        else
//            Invoke(nameof(CheckAndRequestAppOpen1), 10f);

//    }
//    private void OnAdmobInitializationFailed()
//    {
//        // Debug.LogError("ADMOB Initialization FAILED");
//        isInitialized = false;
//        isInitializing = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nGoogle Mobile Ads initialization failed.";
//    }
//    public void CheckAdmobInitializationStatus()
//    {
//        if ((isInitialized || isInitializing) && admobInitializationAttempt < 4)
//            return;

//        InitializeGoogleMobileAds();
//    }

//    #region AdmobOnly

//    #region AdmobBanner1
//    public void CreateBanner1View()
//    {
//        // If we already have a banner, destroy the old one.
//        if (AdmobBanner1View != null)
//        {
//            AdmobBanner1View.Destroy();
//            AdmobBanner1View = null;
//        }

//        float dpWidth = Screen.width / (Screen.dpi / 160f);
//        AdSize adaptiveSize =
//            AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth((int)dpWidth);

//        // Create a 320x50 banner at top of the screen.
//        AdmobBanner1View = new BannerView(AdmobBanner1ID, adaptiveSize, BannerAdPosition);

//        AdmobBanner1View.OnBannerAdLoaded += () =>
//        { OnBanner1Loaded(); };
//        AdmobBanner1View.OnBannerAdLoadFailed += (LoadAdError error) =>
//        { OnBanner1FailedToLoad(); };
//        #region Irrelevant Callbacks
//        // Raised when the ad is estimated to have earned money.
//        AdmobBanner1View.OnAdPaid += (AdValue adValue) =>
//        {
//            onBannerPaidEvent(adValue);
//        };
//        // Raised when an impression is recorded for an ad.
//        AdmobBanner1View.OnAdImpressionRecorded += () =>
//        { };
//        // Raised when a click is recorded for an ad.
//        AdmobBanner1View.OnAdClicked += () =>
//        { };
//        // Raised when an ad opened full screen content.
//        AdmobBanner1View.OnAdFullScreenContentOpened += () =>
//        {
//            canShowAppOpen = false;
//        };
//        // Raised when the ad closed full screen content.
//        AdmobBanner1View.OnAdFullScreenContentClosed += () =>
//        {
//            SetAppOpenStatus(true);
//        };
//        #endregion
//    }
//    private void OnBanner1Loaded()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nBanner Loaded";
//        isAdmobBanner1Loaded = true;
//        isAdmobBanner1Loading = false;
//        ///// Once banner loaded successfully, auto-refresh will now take over.
//        isBannerAutoRefreshActive = true;
//        bannerRetryDelay = 5f;
//        if (!isShowingBanner)
//        {
//            HideAdmobBanner();
//        }
//    }
//    private void OnBanner1FailedToLoad()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nBanner Failed To Load";
//        isAdmobBanner1Loaded = false;
//        isAdmobBanner1Loading = false;
//        if (!isBannerAutoRefreshActive)
//        {
//            //Invoke(nameof(LoadBanner1), bannerRetryDelay);
//            //bannerRetryDelay = Mathf.Min(bannerRetryDelay * 2, 30f); // exponential backoff up to 30s
//            LoadBanner2();
//            if (AdmobBanner1View != null)
//            {
//                AdmobBanner1View.Destroy();
//                AdmobBanner1View = null;
//            }
//        }
//    }
//    private void LoadBanner1()
//    {
//        // Create an instance of a banner view first.
//        if (AdmobBanner1View == null)
//        {
//            CreateBanner1View();
//        }
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();
//        // Send the request to load the ad.
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading banner ad.";
//        isAdmobBanner1Loading = true;
//        isAdmobBanner1Loaded = false;
//        AdmobBanner1View.LoadAd(adRequest);
//    }
//    #endregion

//    #region AdmobBanner2
//    public void CreateBanner2View()
//    {
//        // If we already have a banner, destroy the old one.
//        if (AdmobBanner2View != null)
//        {
//            AdmobBanner2View.Destroy();
//            AdmobBanner2View = null;
//        }

//        float dpWidth = Screen.width / (Screen.dpi / 160f);
//        AdSize adaptiveSize =
//            AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth((int)dpWidth);

//        // Create a 320x50 banner at top of the screen.
//        AdmobBanner2View = new BannerView(AdmobBanner2ID, adaptiveSize, BannerAdPosition);

//        AdmobBanner2View.OnBannerAdLoaded += () =>
//        { OnBanner2Loaded(); };
//        AdmobBanner2View.OnBannerAdLoadFailed += (LoadAdError error) =>
//        { OnBanner2FailedToLoad(); };
//        #region Irrelevant Callbacks
//        // Raised when the ad is estimated to have earned money.
//        AdmobBanner2View.OnAdPaid += (AdValue adValue) =>
//        {
//            onBannerPaidEvent(adValue);
//        };
//        // Raised when an impression is recorded for an ad.
//        AdmobBanner2View.OnAdImpressionRecorded += () =>
//        { };
//        // Raised when a click is recorded for an ad.
//        AdmobBanner2View.OnAdClicked += () =>
//        { };
//        // Raised when an ad opened full screen content.
//        AdmobBanner2View.OnAdFullScreenContentOpened += () =>
//        {
//            canShowAppOpen = false;
//        };
//        // Raised when the ad closed full screen content.
//        AdmobBanner2View.OnAdFullScreenContentClosed += () =>
//        {
//            SetAppOpenStatus(true);
//        };
//        #endregion
//    }
//    private void OnBanner2Loaded()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nBanner Loaded";
//        isAdmobBanner2Loaded = true;
//        isAdmobBanner2Loading = false;
//        ///// Once banner loaded successfully, auto-refresh will now take over.
//        isBannerAutoRefreshActive = true;
//        bannerRetryDelay = 5f;
//        if (!isShowingBanner)
//        {
//            HideAdmobBanner();
//        }
//    }
//    private void OnBanner2FailedToLoad()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nBanner Failed To Load";
//        isAdmobBanner2Loaded = false;
//        isAdmobBanner2Loading = false;
//        if (!isBannerAutoRefreshActive)
//        {
//            //Invoke(nameof(LoadBanner2), bannerRetryDelay);
//            //bannerRetryDelay = Mathf.Min(bannerRetryDelay * 2, 30f); // exponential backoff up to 30s
//            LoadBanner3();
//            if (AdmobBanner2View != null)
//            {
//                AdmobBanner2View.Destroy();
//                AdmobBanner2View = null;
//            }
//        }
//    }
//    private void LoadBanner2()
//    {
//        // Create an instance of a banner view first.
//        if (AdmobBanner2View == null)
//        {
//            CreateBanner2View();
//        }
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();
//        // Send the request to load the ad.
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading banner ad.";
//        isAdmobBanner2Loading = true;
//        isAdmobBanner2Loaded = false;
//        AdmobBanner2View.LoadAd(adRequest);
//    }
//    #endregion

//    #region AdmobBanner3
//    public void CreateBanner3View()
//    {
//        // If we already have a banner, destroy the old one.
//        if (AdmobBanner3View != null)
//        {
//            AdmobBanner3View.Destroy();
//            AdmobBanner3View = null;
//        }

//        float dpWidth = Screen.width / (Screen.dpi / 160f);
//        AdSize adaptiveSize =
//            AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth((int)dpWidth);

//        // Create a 320x50 banner at top of the screen.
//        AdmobBanner3View = new BannerView(AdmobBanner3ID, adaptiveSize, BannerAdPosition);

//        AdmobBanner3View.OnBannerAdLoaded += () =>
//        { OnBanner3Loaded(); };
//        AdmobBanner3View.OnBannerAdLoadFailed += (LoadAdError error) =>
//        { OnBanner3FailedToLoad(); };
//        #region Irrelevant Callbacks
//        // Raised when the ad is estimated to have earned money.
//        AdmobBanner3View.OnAdPaid += (AdValue adValue) =>
//        {
//            onBannerPaidEvent(adValue);
//        };
//        // Raised when an impression is recorded for an ad.
//        AdmobBanner3View.OnAdImpressionRecorded += () =>
//        { };
//        // Raised when a click is recorded for an ad.
//        AdmobBanner3View.OnAdClicked += () =>
//        { };
//        // Raised when an ad opened full screen content.
//        AdmobBanner3View.OnAdFullScreenContentOpened += () =>
//        {
//            canShowAppOpen = false;
//        };
//        // Raised when the ad closed full screen content.
//        AdmobBanner3View.OnAdFullScreenContentClosed += () =>
//        {
//            SetAppOpenStatus(true);
//        };
//        #endregion
//    }
//    private void OnBanner3Loaded()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nBanner Loaded";
//        isAdmobBanner3Loaded = true;
//        isAdmobBanner3Loading = false;
//        ///// Once banner loaded successfully, auto-refresh will now take over.
//        isBannerAutoRefreshActive = true;
//        bannerRetryDelay = 5f;
//        if (!isShowingBanner)
//        {
//            HideAdmobBanner();
//        }
//    }
//    private void OnBanner3FailedToLoad()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nBanner Failed To Load";
//        isAdmobBanner3Loaded = false;
//        isAdmobBanner3Loading = false;
//        if (!isBannerAutoRefreshActive)
//        {
//            Invoke(nameof(LoadBanner3), bannerRetryDelay);
//            bannerRetryDelay = Mathf.Min(bannerRetryDelay * 2, 30f); // exponential backoff up to 30s
//        }
//    }
//    private void LoadBanner3()
//    {
//        // Create an instance of a banner view first.
//        if (AdmobBanner3View == null)
//        {
//            CreateBanner3View();
//        }
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();
//        // Send the request to load the ad.
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading banner ad.";
//        isAdmobBanner3Loading = true;
//        isAdmobBanner3Loaded = false;
//        AdmobBanner3View.LoadAd(adRequest);
//    }
//    #endregion

//    #region AdmobInterstitial1

//    private void CheckAndRequestInterstitial1()
//    {
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nChecking Interstitial 1";
//        if (Interstitial1 != null && Interstitial1.CanShowAd())
//        {
//            //Interstitial Is Loaded
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial1 is already loaded";
//            return;
//        }
//        else if (isInterstitial1Loading)
//        {
//            //Interstitial Is Loading
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial1 is already loading";
//            return;
//        }
//        LoadAdmobInterstitial1();
//    }
//    private void LoadAdmobInterstitial1()
//    {
//        // Clean up the old ad before loading a new one.
//        if (Interstitial1 != null)
//        {
//            Interstitial1.Destroy();
//            Interstitial1 = null;
//        }

//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading interstitial 1 ad.";

//        isInterstitial1Loading = true;
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        InterstitialAd.Load(Interstitial1ID, adRequest, (InterstitialAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 1 ad failed to load an ad with error : " + error;
//                OnInterstitial1FailedToLoad();
//                return;
//            }
//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nUnexpected error: Interstitial 1 load event fired with null ad and null error.";
//                OnInterstitial1ReturnedEmpty();
//                return;
//            }

//            // The operation completed successfully.
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 1 ad loaded with response : " + ad.GetResponseInfo();
//            Interstitial1 = ad;
//            OnInterstitial1Loaded();


//            // Register to ad events to extend functionality.
//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onInterstitialPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            {

//            };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            {

//            };
//            //// Raised when an ad opened full screen content.
//            ad.OnAdFullScreenContentOpened += () =>
//            {
//                canShowAppOpen = false;
//                OnInterstitial1Shown();
//            };
//            // Raised when the ad closed full screen content.
//            ad.OnAdFullScreenContentClosed += () =>
//            {
//                OnInterstitial1Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            ad.OnAdFullScreenContentFailed += (AdError error) =>
//            { OnInterstitial1FailedToShow(); };
//        });


//    }

//    private void OnInterstitial1Loaded()
//    {
//        isInterstitial1Loading = false;
//    }
//    private void OnInterstitial1FailedToLoad()
//    {
//        isInterstitial1Loading = false;
//        CheckAndRequestInterstitial2();
//    }
//    private void OnInterstitial1ReturnedEmpty()
//    {
//        isInterstitial1Loading = false;
//        CheckAndRequestInterstitial2();
//    }

//    private void OnInterstitial1Shown()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 1 Showed";
//    }

//    private void OnInterstitial1FailedToShow()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 1 Failed To Show";
//        CheckAndRequestInterstitial1();
//        SetAppOpenStatus(true);
//    }
//    private void OnInterstitial1Closed()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 1 Closed";
//        CheckAndRequestInterstitial1();
//        SetAppOpenStatus(true);
//    }

//    #endregion

//    #region AdmobInterstitial2
//    private void CheckAndRequestInterstitial2()
//    {
//        if (Interstitial2 != null && Interstitial2.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2 Already Loaded";
//            //Interstitial Is Loaded
//            return;
//        }
//        else if (isInterstitial2Loading)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2 Already Loading";
//            //Interstitial Is Loading
//            return;
//        }
//        LoadAdmobInterstitial2();
//    }
//    private void LoadAdmobInterstitial2()
//    {
//        // Clean up the old ad before loading a new one.
//        if (Interstitial2 != null)
//        {
//            Interstitial2.Destroy();
//            Interstitial2 = null;
//        }


//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading interstitial 2 ad.";

//        isInterstitial2Loading = true;

//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        InterstitialAd.Load(Interstitial2ID, adRequest, (InterstitialAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2ad failed to load an ad with error : " + error;
//                OnInterstitial2FailedToLoad();
//                return;
//            }
//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nUnexpected error: Interstitial 2 load event fired with null ad and null error.";
//                OnInterstitial2ReturnedEmpty();
//                return;
//            }

//            // The operation completed successfully.
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2 ad loaded with response : " + ad.GetResponseInfo();
//            Interstitial2 = ad;
//            OnInterstitial2Loaded();

//            // Register to ad events to extend functionality.
//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onInterstitialPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            {

//            };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            {

//            };

//            //// Raised when an ad opened full screen content.
//            ad.OnAdFullScreenContentOpened += () =>
//            {
//                canShowAppOpen = false;
//                OnInterstitial2Shown();
//            };
//            // Raised when the ad closed full screen content.
//            ad.OnAdFullScreenContentClosed += () =>
//            { OnInterstitial2Closed(); };
//            // Raised when the ad failed to open full screen content.
//            ad.OnAdFullScreenContentFailed += (AdError error) =>
//            { OnInterstitial2FailedToShow(); };
//        });
//    }

//    private void OnInterstitial2Loaded()
//    {
//        isInterstitial2Loading = false;
//    }
//    private void OnInterstitial2FailedToLoad()
//    {
//        isInterstitial2Loading = false;
//        CheckAndRequestInterstitial3();
//    }
//    private void OnInterstitial2ReturnedEmpty()
//    {
//        isInterstitial2Loading = false;
//        CheckAndRequestInterstitial3();
//    }

//    private void OnInterstitial2Shown()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2 Showed";
//    }

//    private void OnInterstitial2FailedToShow()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2 Failed To Show";
//        CheckAndRequestInterstitial1();
//        SetAppOpenStatus(true);
//    }
//    private void OnInterstitial2Closed()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 2 Closed";
//        CheckAndRequestInterstitial1();
//        SetAppOpenStatus(true);
//    }

//    #endregion

//    #region AdmobInterstitial3

//    private void CheckAndRequestInterstitial3()
//    {
//        if (Interstitial3 != null && Interstitial3.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 Already Loaded";
//            //Interstitial Is Loaded
//            return;
//        }
//        else if (isInterstitial3Loading)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 Already Loading";
//            //Interstitial Is Loading
//            return;
//        }
//        LoadAdmobInterstitial3();
//    }
//    private void LoadAdmobInterstitial3()
//    {
//        // Clean up the old ad before loading a new one.
//        if (Interstitial3 != null)
//        {
//            Interstitial3.Destroy();
//            Interstitial3 = null;
//        }


//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading interstitial 3 ad.";

//        isInterstitial3Loading = true;
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        InterstitialAd.Load(Interstitial3ID, adRequest, (InterstitialAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 ad failed to load an ad with error : " + error;
//                OnInterstitial3FailedToLoad();
//                return;
//            }
//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nUnexpected error: Interstitial 3 load event fired with null ad and null error.";
//                OnInterstitial3ReturnedEmpty();
//                return;
//            }

//            // The operation completed successfully.
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 ad loaded with response : " + ad.GetResponseInfo();
//            Interstitial3 = ad;
//            OnInterstitial3Loaded();

//            // Register to ad events to extend functionality.
//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onInterstitialPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            {

//            };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            {

//            };

//            //// Raised when an ad opened full screen content.
//            ad.OnAdFullScreenContentOpened += () =>
//            {
//                canShowAppOpen = false;
//                OnInterstitial3Shown();
//            };
//            // Raised when the ad closed full screen content.
//            ad.OnAdFullScreenContentClosed += () =>
//            { OnInterstitial3Closed(); };
//            // Raised when the ad failed to open full screen content.
//            ad.OnAdFullScreenContentFailed += (AdError error) =>
//            { OnInterstitial3FailedToShow(); };
//        });
//    }

//    private void OnInterstitial3Loaded()
//    {
//        isInterstitial3Loading = false;
//    }
//    private void OnInterstitial3FailedToLoad()
//    {
//        isInterstitial3Loading = false;
//    }
//    private void OnInterstitial3ReturnedEmpty()
//    {
//        isInterstitial3Loading = false;
//    }

//    private void OnInterstitial3Shown()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 Showed";
//    }

//    private void OnInterstitial3FailedToShow()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 Failed To Show";
//        CheckAndRequestInterstitial1();
//        SetAppOpenStatus(true);
//    }
//    private void OnInterstitial3Closed()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial 3 Closed";
//        CheckAndRequestInterstitial1();
//        SetAppOpenStatus(true);
//    }

//    #endregion

//    #region AdmobRewarded1
//    private void CheckAndRequestRewardedAd1()
//    {
//        if (Rewarded1 != null && Rewarded1.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\n Rewarded1 is Already Loaded";
//            //Rewarded Ad Is Loaded
//            return;
//        }
//        else if (isRewarded1Loading)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\n Rewarded1 is Already Loading";
//            //Rewarded Ad Is Loading
//            return;
//        }
//        LoadRewarded1();
//    }
//    private void LoadRewarded1()
//    {
//        // Clean up the old ad before loading a new one.
//        if (Rewarded1 != null)
//        {
//            Rewarded1.Destroy();
//            Rewarded1 = null;
//        }


//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading rewarded ad 1." ;
//        isRewarded1Loading = true;

//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();
//        // Send the request to load the ad.
//        RewardedAd.Load(Rewarded1ID, adRequest, (RewardedAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 1 failed to load an ad with error : " + error;
//                OnRewarded1FailedToLoad();
//                return;
//            }
//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nUnexpected error: Rewarded 1 load event fired with null ad and null error."; 
//                OnRewarded1ReturnedEmpty();
//                return;
//            }

//            // The operation completed successfully.
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 1 loaded";
//            Rewarded1 = ad;
//            OnRewarded1Loaded();



//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onRewardedPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            { };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            { };
//            // Raised when the ad opened full screen content.
//            ad.OnAdFullScreenContentOpened += () =>
//            {
//                canShowAppOpen = false;
//                // //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 1 full screen content opened.";
//                OnRewarded1Shown();
//            };
//            // Raised when the ad closed full screen content.
//            ad.OnAdFullScreenContentClosed += () =>
//            {
//                // //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 1 full screen content closed.";
//                OnRewarded1Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            ad.OnAdFullScreenContentFailed += (AdError error) =>
//            {
//                ////////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 1 failed to open full screen content with error : "
//                //  + error;
//                OnRewarded1FailedToOpen();
//            };

//        });
//    }

//    private void OnRewarded1Loaded()
//    {

//        isRewarded1Loading = false;
//    }

//    private void OnRewarded1ReturnedEmpty()
//    {
//        isRewarded1Loading = false;
//        CheckAndRequestRewardedAd2();
//    }

//    private void OnRewarded1FailedToLoad()
//    {
//        isRewarded1Loading = false;
//        CheckAndRequestRewardedAd2();
//    }


//    private void OnRewarded1Shown()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 1 Shown";
//    }

//    private void OnRewarded1FailedToOpen()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 1 Failed To Show";
//        CheckAndRequestRewardedAd1();
//        SetAppOpenStatus(true);
//    }
//    private void OnRewarded1Closed()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 1 Closed";
//        CheckAndRequestRewardedAd1();
//        SetAppOpenStatus(true);
//    }

//    #endregion

//    #region AdmobRewarded2
//    private void CheckAndRequestRewardedAd2()
//    {
//        if (Rewarded2 != null && Rewarded2.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 2 Already Loaded";
//            //Rewarded Ad Is Loaded
//            return;
//        }
//        else if (isRewarded2Loading)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 2 Already Loading";
//            //Rewarded Ad Is Loading
//            return;
//        }
//        LoadRewarded2();
//    }
//    private void LoadRewarded2()
//    {
//        // Clean up the old ad before loading a new one.
//        if (Rewarded2 != null)
//        {
//            Rewarded2.Destroy();
//            Rewarded2 = null;
//        }


//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading Rewarded Ad 2";
//        isRewarded2Loading = true;
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        RewardedAd.Load(Rewarded2ID, adRequest, (RewardedAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 2 failed to load an ad with error : " + error;
//                OnRewarded2FailedToLoad();
//                return;
//            }
//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nUnexpected error: Rewarded 2 load event fired with null ad and null error.";
//                OnRewarded2ReturnedEmpty();
//                return;
//            }

//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 2 loaded";
//            Rewarded2 = ad;
//            OnRewarded2Loaded();



//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onRewardedPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            { };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            { };
//            // Raised when the ad opened full screen content.
//            ad.OnAdFullScreenContentOpened += () =>
//            {
//                canShowAppOpen = false;
//                ////////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 2 full screen content opened.";
//                OnRewarded2Shown();
//            };
//            // Raised when the ad closed full screen content.
//            ad.OnAdFullScreenContentClosed += () =>
//            {
//                ////////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 2 full screen content closed.";
//                OnRewarded2Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            ad.OnAdFullScreenContentFailed += (AdError error) =>
//            {
//                ////////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 2 failed to open full screen content with error : "+ error;
//                OnRewarded2FailedToOpen();
//            };

//        });
//    }

//    private void OnRewarded2Loaded()
//    {
//        isRewarded2Loading = false;
//    }

//    private void OnRewarded2ReturnedEmpty()
//    {
//        isRewarded2Loading = false;
//        CheckAndRequestRewardedAd3();
//    }

//    private void OnRewarded2FailedToLoad()
//    {
//        isRewarded2Loading = false;
//        CheckAndRequestRewardedAd3();
//    }


//    private void OnRewarded2Shown()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 2 Shown";
//    }

//    private void OnRewarded2FailedToOpen()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 2 Failed To Show";
//        CheckAndRequestRewardedAd1();
//        SetAppOpenStatus(true);
//    }
//    private void OnRewarded2Closed()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 2 Closed";
//        CheckAndRequestRewardedAd1();
//        SetAppOpenStatus(true);
//    }

//    #endregion

//    #region AdmobRewarded3

//    private void CheckAndRequestRewardedAd3()
//    {
//        if (Rewarded3 != null && Rewarded3.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 3 Already Loaded";
//            //Rewarded Ad Is Loaded
//            return;
//        }
//        else if (isRewarded3Loading)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded Ad 3 Already Loading";
//            //Rewarded Ad Is Loading
//            return;
//        }
//        LoadRewarded3();
//    }
//    private void LoadRewarded3()
//    {
//        // Clean up the old ad before loading a new one.
//        if (Rewarded3 != null)
//        {
//            Rewarded3.Destroy();
//            Rewarded3 = null;
//        }

//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading Rewarded Ad 3";
//        isRewarded3Loading = true;
//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        RewardedAd.Load(Rewarded3ID, adRequest, (RewardedAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 3 failed to load an ad with error : " + error;
//                OnRewarded3FailedToLoad();
//                return;
//            }
//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nUnexpected error: Rewarded 3 load event fired with null ad and null error.";
//                OnRewarded3ReturnedEmpty();
//                return;
//            }

//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 3 loaded.";
//            Rewarded3 = ad;
//            OnRewarded3Loaded();



//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onRewardedPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            { };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            { };
//            // Raised when the ad opened full screen content.
//            ad.OnAdFullScreenContentOpened += () =>
//            {
//                canShowAppOpen = false;
//                // //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 3 full screen content opened.";
//                OnRewarded3Shown();
//            };
//            // Raised when the ad closed full screen content.
//            ad.OnAdFullScreenContentClosed += () =>
//            {
//                ////////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad 3 full screen content closed.";
//                OnRewarded3Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            ad.OnAdFullScreenContentFailed += (AdError error) =>
//            {
//                // Debug.LogError("Rewarded ad failed to open full screen content with error : "
//                // + error);
//                OnRewarded3FailedToOpen();
//            };

//        });
//    }

//    private void OnRewarded3Loaded()
//    {
//        isRewarded3Loading = false;
//    }

//    private void OnRewarded3ReturnedEmpty()
//    {
//        isRewarded3Loading = false;
//    }

//    private void OnRewarded3FailedToLoad()
//    {
//        isRewarded3Loading = false;
//    }


//    private void OnRewarded3Shown()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 3 Shown";
//    }

//    private void OnRewarded3FailedToOpen()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 3 Failed To Show";
//        CheckAndRequestRewardedAd1();
//        SetAppOpenStatus(true);
//    }
//    private void OnRewarded3Closed()
//    {
//        IsShowingAd = false;
//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 3 Closed";
//        CheckAndRequestRewardedAd1();
//        SetAppOpenStatus(true);
//    }

//    #endregion

//    #region AppOpen1
//    private void LoadAppOpen1()
//    {
//        // Clean up the old ad before loading a new one.
//        if (AppOpen1 != null)
//        {
//            AppOpen1.Destroy();
//            AppOpen1 = null;
//        }

//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading app open ad 1";
//        isAppOpenAd1Loading = true;

//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        AppOpenAd.Load(AppOpen1ID, adRequest, (AppOpenAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 1 failed to load an ad with error : "
//                //  + error;
//                OnAppOpen1FailedToLoad();
//                return;
//            }

//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 1 returned null : ";
//                OnAppOpen1ReturnedEmpty();
//                return;
//            }

//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 1 loaded";
//            AppOpen1 = ad;
//            OnAppOpen1Loaded();

//            // App open ads can be preloaded for up to 4 hours.
//            _expireTime1 = DateTime.Now + TIMEOUT;

//            //// Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onAppOpenPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            { };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            { };

//            // Raised when an ad opened full screen content.
//            AppOpen1.OnAdFullScreenContentOpened += () =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 1 shown";
//                //AppOpenAdOpened
//                OnAppOpen1Shown();
//            };
//            // Raised when the ad closed full screen content.
//            AppOpen1.OnAdFullScreenContentClosed += () =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 1 closed";
//                //AppOpenAdClosed
//                OnAppOpen1Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            AppOpen1.OnAdFullScreenContentFailed += (AdError error) =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 1 failed to show";
//                //Failed To Open
//                OnAppOpen1FailedToOpen();
//            };

//        });
//    }

//    private void OnAppOpen1Loaded()
//    {
//        isAppOpenAd1Loading = false;
//    }

//    private void OnAppOpen1ReturnedEmpty()
//    {
//        isAppOpenAd1Loading = false;
//        CheckAndRequestAppOpen2();
//    }

//    private void OnAppOpen1FailedToLoad()
//    {
//        isAppOpenAd1Loading = false;
//        CheckAndRequestAppOpen2();
//    }

//    private void OnAppOpen1FailedToOpen()
//    {
//        isShowingAppOpenAd1 = false;
//        CheckAndRequestAppOpen1();
//        if (bannerActiveStatus)
//        {
//            ShowBanner();
//        }
//        SetAppOpenStatus(true);
//    }

//    private void OnAppOpen1Closed()
//    {
//        isShowingAppOpenAd1 = false;
//        CheckAndRequestAppOpen1();
//        if (bannerActiveStatus)
//        {
//            ShowBanner();
//        }
//        SetAppOpenStatus(true);
//    }

//    private void OnAppOpen1Shown()
//    {

//    }

//    private bool IsAppOpen1Available
//    {
//        get
//        {
//            if (!isShowingAppOpenAd1 && AppOpen1 != null && AppOpen1.CanShowAd() && DateTime.Now < _expireTime1)
//            {
//                return true;
//            }
//            return false;
//        }
//    }

//    private void CheckAndRequestAppOpen1()
//    {
//        if (isInitialized && IsAppOpen1Available)
//        {
//            //AppOpen1 is Loaded
//            return;
//        }
//        else if (isAppOpenAd1Loading)
//        {
//            //AppOpenAd1 Loading
//            return;
//        }
//        LoadAppOpen1();
//    }


//    #endregion

//    #region AppOpen2
//    private void LoadAppOpen2()
//    {
//        // Clean up the old ad before loading a new one.
//        if (AppOpen2 != null)
//        {
//            AppOpen2.Destroy();
//            AppOpen2 = null;
//        }

//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading app open ad 2";
//        isAppOpenAd2Loading = true;

//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        AppOpenAd.Load(AppOpen2ID, adRequest, (AppOpenAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 2 failed to load an ad with error : "
//                //   + error;
//                OnAppOpen2FailedToLoad();
//                return;
//            }

//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp Open Ad 2 returned null";
//                OnAppOpen2ReturnedEmpty();
//                return;
//            }

//            // The operation completed successfully.
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp Open Ad 2 Loaded";
//            AppOpen2 = ad;
//            OnAppOpen2Loaded();

//            // App open ads can be preloaded for up to 4 hours.
//            _expireTime2 = DateTime.Now + TIMEOUT;

//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onAppOpenPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            { };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            { };

//            // Raised when an ad opened full screen content.
//            AppOpen2.OnAdFullScreenContentOpened += () =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp Open Ad 2 Shown";
//                //AppOpenAdOpened
//                OnAppOpen2Shown();
//            };
//            // Raised when the ad closed full screen content.
//            AppOpen2.OnAdFullScreenContentClosed += () =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp Open Ad 2 Closed";
//                //AppOpenAdClosed
//                OnAppOpen2Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            AppOpen2.OnAdFullScreenContentFailed += (AdError error) =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp Open Ad 2 Failed To Show";
//                //Failed To Open
//                OnAppOpen2FailedToOpen();
//            };

//        });
//    }

//    private void OnAppOpen2Loaded()
//    {
//        isAppOpenAd2Loading = false;
//    }

//    private void OnAppOpen2ReturnedEmpty()
//    {
//        isAppOpenAd2Loading = false;
//        CheckAndRequestAppOpen3();
//    }

//    private void OnAppOpen2FailedToLoad()
//    {
//        isAppOpenAd2Loading = false;
//        CheckAndRequestAppOpen3();
//    }

//    private void OnAppOpen2FailedToOpen()
//    {
//        isShowingAppOpenAd2 = false;
//        CheckAndRequestAppOpen1();
//        if (bannerActiveStatus)
//        {
//            ShowBanner();
//        }
//        SetAppOpenStatus(true);
//    }

//    private void OnAppOpen2Closed()
//    {
//        isShowingAppOpenAd2 = false;
//        CheckAndRequestAppOpen1();
//        if (bannerActiveStatus)
//        {
//            ShowBanner();
//        }
//        SetAppOpenStatus(true);
//    }

//    private void OnAppOpen2Shown()
//    {

//    }

//    private bool IsAppOpen2Available
//    {
//        get
//        {
//            if (!isShowingAppOpenAd2 && AppOpen2 != null && AppOpen2.CanShowAd() && DateTime.Now < _expireTime2)
//            {
//                return true;
//            }
//            return false;
//        }
//    }

//    private void CheckAndRequestAppOpen2()
//    {
//        if (isInitialized && IsAppOpen2Available)
//        {
//            //AppOpen1 is Loaded
//            return;
//        }
//        else if (isAppOpenAd2Loading)
//        {
//            //AppOpenAd1 Loading
//            return;
//        }
//        LoadAppOpen2();
//    }


//    #endregion

//    #region AppOpen3
//    private void LoadAppOpen3()
//    {
//        // Clean up the old ad before loading a new one.
//        if (AppOpen3 != null)
//        {
//            AppOpen3.Destroy();
//            AppOpen3 = null;
//        }

//        //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nLoading app open ad 3";
//        isAppOpenAd3Loading = true;

//        // Create our request used to load the ad.
//        var adRequest = new AdRequest();

//        // Send the request to load the ad.
//        AppOpenAd.Load(AppOpen3ID, adRequest, (AppOpenAd ad, LoadAdError error) =>
//        {
//            // If the operation failed with a reason.
//            if (error != null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 3 failed to load an ad with error : "
//                //+ error;
//                OnAppOpen3FailedToLoad();
//                return;
//            }

//            // If the operation failed for unknown reasons.
//            // This is an unexpected error, please report this bug if it happens.
//            if (ad == null)
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 3 returned null";
//                OnAppOpen3ReturnedEmpty();
//                return;
//            }

//            // The operation completed successfully.
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 3 Loaded";
//            AppOpen3 = ad;


//            // App open ads can be preloaded for up to 4 hours.
//            _expireTime3 = DateTime.Now + TIMEOUT;


//            OnAppOpen3Loaded();


//            // Raised when the ad is estimated to have earned money.
//            ad.OnAdPaid += (AdValue adValue) =>
//            {
//                onAppOpenPaidEvent(adValue);
//            };
//            // Raised when an impression is recorded for an ad.
//            ad.OnAdImpressionRecorded += () =>
//            { };
//            // Raised when a click is recorded for an ad.
//            ad.OnAdClicked += () =>
//            { };

//            // Raised when an ad opened full screen content.
//            AppOpen3.OnAdFullScreenContentOpened += () =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 3 Shown";
//                //AppOpenAdOpened
//                OnAppOpen3Shown();
//            };
//            // Raised when the ad closed full screen content.
//            AppOpen3.OnAdFullScreenContentClosed += () =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 3 Closed";
//                //AppOpenAdClosed
//                OnAppOpen3Closed();
//            };
//            // Raised when the ad failed to open full screen content.
//            AppOpen3.OnAdFullScreenContentFailed += (AdError error) =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nApp open ad 3 Failed To Show";
//                //Failed To Open
//                OnAppOpen3FailedToOpen();
//            };

//        });
//    }

//    private void OnAppOpen3Loaded()
//    {
//        isAppOpenAd3Loading = false;

//        //if (PlayerPrefs.GetInt("UserEnteredGameplay", 0) > 1 && FbAnalytics.AppOpenStrategy == -1 || FbAnalytics.AppOpenStrategy == 0)
//        //{
//        //    if (SceneManager.GetActiveScene().buildIndex == 0)
//        //    {
//        //        ShowAppOpenAd();
//        //    }
//        //}
//        //else if (FbAnalytics.AppOpenStrategy == 1)
//        //{
//        //    if (SceneManager.GetActiveScene().buildIndex == 0)
//        //    {
//        //        ShowAppOpenAd();
//        //    }
//        //}
//        //else if (FbAnalytics.AppOpenStrategy == 2)
//        //{
//        //    return;
//        //}

//        if (SceneManager.GetActiveScene().buildIndex == 0)
//        {
//            ShowAppOpen();
//        }
//    }

//    private void OnAppOpen3ReturnedEmpty()
//    {
//        isAppOpenAd3Loading = false;
//    }

//    private void OnAppOpen3FailedToLoad()
//    {
//        isAppOpenAd3Loading = false;
//    }

//    private void OnAppOpen3FailedToOpen()
//    {
//        isShowingAppOpenAd3 = false;
//        CheckAndRequestAppOpen1();
//        if (bannerActiveStatus)
//        {
//            ShowBanner();
//        }
//        SetAppOpenStatus(true);
//    }

//    private void OnAppOpen3Closed()
//    {
//        isShowingAppOpenAd3 = false;
//        CheckAndRequestAppOpen1();
//        if (bannerActiveStatus)
//        {
//            ShowBanner();
//        }
//        SetAppOpenStatus(true);
//    }

//    private void OnAppOpen3Shown()
//    {

//    }


//    private bool IsAppOpen3Available
//    {
//        get
//        {
//            if (!isShowingAppOpenAd3 && AppOpen3 != null && AppOpen3.CanShowAd() && DateTime.Now < _expireTime3)
//            {
//                return true;
//            }
//            return false;
//        }
//    }

//    private void CheckAndRequestAppOpen3()
//    {
//        if (isInitialized && IsAppOpen3Available)
//        {
//            //AppOpen1 is Loaded
//            return;
//        }
//        else if (isAppOpenAd3Loading)
//        {
//            //AppOpenAd1 Loading
//            return;
//        }
//        LoadAppOpen3();
//    }


//    #endregion

//    #region Admob MREC 1
//    public void CreateMREC1View()
//    {
//        if (AdmobMREC1View != null)
//        {
//            AdmobMREC1View.Destroy();
//            AdmobMREC1View = null;
//        }

//        AdmobMREC1View = new BannerView(AdmobMREC1ID, AdSize.MediumRectangle, AdPosition.Bottom);

//        AdmobMREC1View.OnBannerAdLoaded += () => { OnMREC1Loaded(); };
//        AdmobMREC1View.OnBannerAdLoadFailed += (LoadAdError error) => { OnMREC1FailedToLoad(); };

//        #region Irrelevant Callbacks
//        AdmobMREC1View.OnAdPaid += (AdValue adValue) => { onBannerPaidEvent(adValue); };
//        AdmobMREC1View.OnAdImpressionRecorded += () => { };
//        AdmobMREC1View.OnAdClicked += () => { };
//        AdmobMREC1View.OnAdFullScreenContentOpened += () => { canShowAppOpen = false; };
//        AdmobMREC1View.OnAdFullScreenContentClosed += () => { SetAppOpenStatus(true); };
//        #endregion
//    }

//    private void OnMREC1Loaded()
//    {
//        isAdmobMREC1Loaded = true;
//        isAdmobMREC1Loading = false;
//        isMRECAutoRefreshActive = true;
//        mrecRetryDelay = 5f;

//        if (!isShowingMREC)
//            HideLargeBanner();
//    }

//    private void OnMREC1FailedToLoad()
//    {
//        isAdmobMREC1Loaded = false;
//        isAdmobMREC1Loading = false;

//        if (!isMRECAutoRefreshActive)
//        {
//            if (AdmobMREC1View != null)
//            {
//                AdmobMREC1View.Destroy();
//                AdmobMREC1View = null;
//            }
//            LoadMREC2();
//        }
//    }

//    private void LoadMREC1()
//    {
//        if (AdmobMREC1View == null)
//            CreateMREC1View();

//        var adRequest = new AdRequest();
//        isAdmobMREC1Loading = true;
//        isAdmobMREC1Loaded = false;

//        AdmobMREC1View.LoadAd(adRequest);
//    }
//    #endregion

//    #region Admob MREC 2
//    public void CreateMREC2View()
//    {
//        if (AdmobMREC2View != null)
//        {
//            AdmobMREC2View.Destroy();
//            AdmobMREC2View = null;
//        }

//        AdmobMREC2View = new BannerView(AdmobMREC2ID, AdSize.MediumRectangle, AdPosition.Bottom);

//        AdmobMREC2View.OnBannerAdLoaded += () => { OnMREC2Loaded(); };
//        AdmobMREC2View.OnBannerAdLoadFailed += (LoadAdError error) => { OnMREC2FailedToLoad(); };

//        #region Irrelevant Callbacks
//        AdmobMREC2View.OnAdPaid += (AdValue adValue) => { onBannerPaidEvent(adValue); };
//        AdmobMREC2View.OnAdImpressionRecorded += () => { };
//        AdmobMREC2View.OnAdClicked += () => { };
//        AdmobMREC2View.OnAdFullScreenContentOpened += () => { canShowAppOpen = false; };
//        AdmobMREC2View.OnAdFullScreenContentClosed += () => { SetAppOpenStatus(true); };
//        #endregion
//    }
//    private void OnMREC2Loaded()
//    {
//        isAdmobMREC2Loaded = true;
//        isAdmobMREC2Loading = false;
//        isMRECAutoRefreshActive = true;
//        mrecRetryDelay = 5f;

//        if (!isShowingMREC)
//            HideLargeBanner();
//    }
//    private void OnMREC2FailedToLoad()
//    {
//        isAdmobMREC2Loaded = false;
//        isAdmobMREC2Loading = false;

//        if (!isMRECAutoRefreshActive)
//        {
//            if (AdmobMREC2View != null)
//            {
//                AdmobMREC2View.Destroy();
//                AdmobMREC2View = null;
//            }
//            LoadMREC3();
//        }
//    }
//    private void LoadMREC2()
//    {
//        if (AdmobMREC2View == null)
//            CreateMREC2View();

//        var adRequest = new AdRequest();
//        isAdmobMREC2Loading = true;
//        isAdmobMREC2Loaded = false;

//        AdmobMREC2View.LoadAd(adRequest);
//    }
//    #endregion

//    #region Admob MREC 3
//    public void CreateMREC3View()
//    {
//        if (AdmobMREC3View != null)
//        {
//            AdmobMREC3View.Destroy();
//            AdmobMREC3View = null;
//        }

//        AdmobMREC3View = new BannerView(AdmobMREC3ID, AdSize.MediumRectangle, AdPosition.Bottom);

//        AdmobMREC3View.OnBannerAdLoaded += () => { OnMREC3Loaded(); };
//        AdmobMREC3View.OnBannerAdLoadFailed += (LoadAdError error) => { OnMREC3FailedToLoad(); };

//        #region Irrelevant Callbacks
//        AdmobMREC3View.OnAdPaid += (AdValue adValue) => { onBannerPaidEvent(adValue); };
//        AdmobMREC3View.OnAdImpressionRecorded += () => { };
//        AdmobMREC3View.OnAdClicked += () => { };
//        AdmobMREC3View.OnAdFullScreenContentOpened += () => { canShowAppOpen = false; };
//        AdmobMREC3View.OnAdFullScreenContentClosed += () => { SetAppOpenStatus(true); };
//        #endregion
//    }
//    private void OnMREC3Loaded()
//    {
//        isAdmobMREC3Loaded = true;
//        isAdmobMREC3Loading = false;
//        isMRECAutoRefreshActive = true;
//        mrecRetryDelay = 5f;

//        if (!isShowingMREC)
//            HideLargeBanner();
//    }
//    private void OnMREC3FailedToLoad()
//    {
//        isAdmobMREC3Loaded = false;
//        isAdmobMREC3Loading = false;

//        // Final retry with exponential backoff
//        Invoke(nameof(LoadMREC3), mrecRetryDelay);
//        mrecRetryDelay = Mathf.Min(mrecRetryDelay * 2, 30f);
//    }
//    private void LoadMREC3()
//    {
//        if (AdmobMREC3View == null)
//            CreateMREC3View();

//        var adRequest = new AdRequest();
//        isAdmobMREC3Loading = true;
//        isAdmobMREC3Loaded = false;

//        AdmobMREC3View.LoadAd(adRequest);
//    }
//    #endregion

//    #endregion

//    private IEnumerator setAppOpenStatus(bool status)
//    {
//        yield return new WaitForSeconds(1f);
//        canShowAppOpen = status;
//    }

//    public void SetAppOpenStatus(bool status)
//    {
//        StartCoroutine(setAppOpenStatus(status));
//    }

//    #region PublicMethods

//    private void OnAppStateChanged(AppState state)
//    {
//        //// If the app is Foregrounded and the ad is available, show it.
//        //// OnAppStateChanged is not guaranteed to execute on the Unity UI thread.
//        //MobileAdsEventExecutor.ExecuteInUpdate(() =>
//        //{
//        //    if (state == AppState.Foreground)
//        //    {
//        //        ShowAppOpenAd();
//        //    }
//        //});
//        //Debug.LogError("App State changed to : " + state);
//    }

//    void OnApplicationPause(bool isPaused)
//    {
//        // Debug.LogError("App State changed to Foreground: " + !isPaused);
//        if (!isPaused && canShowAppOpen)
//        {
//            // Application is resumed (entered the foreground)
//            //The application has gained focus (entered the foreground)
//            // Debug.LogError("Requesting To Show App Open");
//            ShowAppOpen();
//        }
//    }
//    private void ShowAdmobRewarded()
//    {
//        if (isInitialized && Rewarded1 != null && Rewarded1.CanShowAd())
//        {
//            Rewarded1.Show((Reward reward) =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 1 Reward Granted";
//                //Debug.Log(String.Format("Rewarded ad granted a reward")); //,reward.Amount,reward.Type));
//            });
//        }
//        else if (isInitialized && Rewarded2 != null && Rewarded2.CanShowAd())
//        {
//            Rewarded2.Show((Reward reward) =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 2 Reward Granted";
//                //Debug.Log(String.Format("Rewarded ad granted a reward")); //,reward.Amount,reward.Type));
//            });
//        }
//        else if (isInitialized && Rewarded3 != null && Rewarded3.CanShowAd())
//        {
//            Rewarded3.Show((Reward reward) =>
//            {
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 3 Reward Granted";
//                //Debug.Log(String.Format("Rewarded ad granted a reward")); //,reward.Amount,reward.Type));
//            });
//        }
//        else
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded ad is not ready yet";
//            //Debug.LogError("Rewarded ad is not ready yet.");
//            CheckAndRequestRewardedAd1();
//        }
//    }

//    private void ShowAdmobInterstitial()
//    {
//        if (isInitialized && Interstitial1 != null && Interstitial1.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing Interstitial 1";
//            Interstitial1.Show();
//        }
//        else if (isInitialized && Interstitial2 != null && Interstitial2.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing Interstitial 2";
//            Interstitial2.Show();
//        }
//        else if (isInitialized && Interstitial3 != null && Interstitial3.CanShowAd())
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing Interstitial 3";
//            Interstitial3.Show();
//        }
//        else
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nInterstitial Ads Not Ready Yet";
//            CheckAndRequestInterstitial1();
//        }
//    }

//    private void ShowAdmobBanner1()
//    {
//        isShowingBanner = true;
//        if (isInitialized && AdmobBanner1View != null)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing banner view.";
//            AdmobBanner1View.Show();
//        }
//        else if (isInitialized && AdmobBanner2View != null)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing banner view.";
//            AdmobBanner2View.Show();
//        }
//        else if (isInitialized && AdmobBanner3View != null)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing banner view.";
//            AdmobBanner3View.Show();
//        }
//    }
//    private void HideAdmobBanner()
//    {
//        isShowingBanner = false;
//        if (isInitialized && AdmobBanner1View != null)
//        {
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nHiding banner view.";
//            AdmobBanner1View.Hide();
//        }
//        if (isInitialized && AdmobBanner2View != null)
//        {
//            AdmobBanner2View.Hide();
//        }
//        if (isInitialized && AdmobBanner3View != null)
//        {
//            AdmobBanner3View.Hide();
//        }
//    }

//    private void ShowAppOpen()
//    {
//        if (PlayerPrefs.GetInt("RemoveAds") == 1)
//        {
//            return;
//        }

//        // App open ads can be preloaded for up to 4 hours.
//        if (!isShowingAppOpenAd1 && AppOpen1 != null && AppOpen1.CanShowAd() && DateTime.Now < _expireTime1)
//        {
//            canShowAppOpen = false;
//            bannerActiveStatus = isShowingBanner;
//            hideallBanners();
//            isShowingAppOpenAd1 = true;
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing AppOpen 1";
//            AppOpen1.Show();
//        }
//        else if (!isShowingAppOpenAd2 && AppOpen2 != null && AppOpen2.CanShowAd() && DateTime.Now < _expireTime2)
//        {
//            canShowAppOpen = false;
//            bannerActiveStatus = isShowingBanner;
//            hideallBanners();
//            isShowingAppOpenAd2 = true;
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing AppOpen 2";
//            AppOpen2.Show();
//        }
//        else if (!isShowingAppOpenAd3 && AppOpen3 != null && AppOpen3.CanShowAd() && DateTime.Now < _expireTime3)
//        {
//            canShowAppOpen = false;
//            bannerActiveStatus = isShowingBanner;
//            hideallBanners();
//            isShowingAppOpenAd3 = true;
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nShowing AppOpen 3";
//            AppOpen3.Show();
//        }
//        else
//        {
//            Invoke("CheckAndRequestAppOpen1", 2f);
//            //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nAppOpen Not Ready Yet";
//        }
//    }

//    private bool isAdmobInterstitialLoaded()
//    {
//        if (isInitialized && Interstitial1 != null && Interstitial1.CanShowAd())
//        {
//            return true;
//        }
//        else if (isInitialized && Interstitial2 != null && Interstitial2.CanShowAd())
//        {
//            return true;
//        }
//        else if (isInitialized && Interstitial3 != null && Interstitial3.CanShowAd())
//        {
//            return true;
//        }
//        else
//        {
//            return false;
//        }
//    }

//    private bool isAdmobRewardedLoaded()
//    {
//        if (isInitialized && Rewarded1 != null && Rewarded1.CanShowAd())
//        {
//            return true;
//        }
//        else if (isInitialized && Rewarded2 != null && Rewarded2.CanShowAd())
//        {
//            return true;
//        }
//        else if (isInitialized && Rewarded3 != null && Rewarded3.CanShowAd())
//        {
//            return true;
//        }
//        else
//        {
//            return false;
//        }
//    }

//    public bool isRewardedAvailable()
//    {
//        if (isAdmobRewardedLoaded())
//        {
//            return true;
//        }
//        else
//        {
//            return false;
//        }
//    }

//    public void ShowInterstitial()
//    {
//        // Debug.LogError("Showing Ad");
//        if (PlayerPrefs.GetInt("RemoveAds") == 1)
//        {
//            return;
//        }

//        if (isAdmobInterstitialLoaded())
//        {
//            if (TryShowInterstitialAd())
//                StartCoroutine(ShowInterstitialCoroutine());
//        }
//        else
//        {
//            CheckAndRequestInterstitial1();
//        }
//    }

//    private bool TryShowInterstitialAd()
//    {
//        if (interstitialCooldown == -1)
//            return true;

//        float currentTime = Time.time;

//        if (currentTime - lastAdTime >= interstitialCooldown)
//        {
//            lastAdTime = currentTime;
//            canShowInterstitial = true;
//        }
//        else
//        {
//            canShowInterstitial = false;
//        }

//        return canShowInterstitial;
//    }

//    public bool CanShowInterstitialAd()
//    {
//        if (interstitialCooldown == -1)
//            return true;

//        float currentTime = Time.time;

//        if (currentTime - lastAdTime >= interstitialCooldown)
//        {
//            return true;
//        }
//        else
//        {
//            return false;
//        }
//    }
//    IEnumerator ShowInterstitialCoroutine()
//    {
//        Debug.LogError("Showing INTERSAFA");
//        canShowAppOpen = false;
//        IsShowingAd = true;
//        yield return new WaitForSecondsRealtime(0.5f);

//        //Admob1 and Admob2 and Admob3 is priority
//        if (isInitialized && Interstitial1 != null && Interstitial1.CanShowAd())
//        {
//            Interstitial1.Show();
//        }
//        else if (isInitialized && Interstitial2 != null && Interstitial2.CanShowAd())
//        {
//            Interstitial2.Show();
//        }
//        else if (isInitialized && Interstitial3 != null && Interstitial3.CanShowAd())
//        {
//            Interstitial3.Show();
//        }


//        if (!isAdmobInterstitialLoaded())
//        {
//            Invoke("CheckAndRequestInterstitial1", 1f);
//        }
//    }
//    public void ShowRewardedAd(Action onRewarded, Action onFail)
//    {
//        if (isAdmobRewardedLoaded())
//        {
//            StartCoroutine(showRewarded(onRewarded));
//        }
//        else
//        {
//            CheckAndRequestRewardedAd1();
//        }
//    }
//    IEnumerator showRewarded(Action onRewarded)
//    {
//        canShowAppOpen = false;
//        // isShowingAd = true;
//        yield return null;

//        if (isInitialized && Rewarded1 != null && Rewarded1.CanShowAd())
//        {
//            Rewarded1.Show((Reward reward) =>
//            {
//                // isShowingAd = false;
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 1 Reward Granted";
//                onRewarded?.Invoke();
//            });
//        }
//        else if (isInitialized && Rewarded2 != null && Rewarded2.CanShowAd())
//        {
//            Rewarded2.Show((Reward reward) =>
//            {
//                // isShowingAd = false;
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 1 Reward Granted";
//                onRewarded?.Invoke();
//            });
//        }
//        else if (isInitialized && Rewarded3 != null && Rewarded3.CanShowAd())
//        {
//            Rewarded3.Show((Reward reward) =>
//            {
//                // isShowingAd = false;
//                //////FindObjectOfType<TextArea>().GetComponent<Text>().text += "\nRewarded 1 Reward Granted";
//                onRewarded?.Invoke();
//            });
//        }

//        if (!isAdmobRewardedLoaded())
//        {
//            Invoke("CheckAndRequestRewardedAd1", 3);
//        }
//    }
//    public void HideBanner()
//    {
//        isShowingBanner = false;
//        HideAdmobBanner();
//    }
//    private void hideallBanners()
//    {
//        HideAdmobBanner();
//        HideLargeBanner();
//    }
//    public void ShowBanner()
//    {
//        if (PlayerPrefs.GetInt("RemoveAds") == 1)
//        {
//            return;
//        }

//        isShowingBanner = true;

//        if (isInitialized && AdmobBanner1View != null)
//        {
//            ShowAdmobBanner1();
//            return;
//        }
//        else
//        {
//            Debug.LogError("Not Showing Banner, Reason: " + AdmobBanner1View == null ? "AdmobBanner1View is null" : "Not Initialized");
//        }
//    }
//    public void ShowLargeBanner()
//    {
//        if (PlayerPrefs.GetInt("RemoveAds") == 1)
//        {
//            return;
//        }
//        isShowingMREC = true;
//        if (AdmobMREC1View != null)
//        {
//            AdmobMREC1View.Show();
//        }
//        else if (AdmobMREC2View != null)
//        {
//            AdmobMREC2View.Show();
//        }
//        else if (AdmobMREC3View != null)
//        {
//            AdmobMREC3View.Show();
//        }
//    }
//    public void HideLargeBanner()
//    {
//        isShowingMREC = false;
//        if (AdmobMREC1View != null)
//        {
//            AdmobMREC1View.Hide();
//        }
//        if (AdmobMREC2View != null)
//        {
//            AdmobMREC2View.Hide();
//        }
//        if (AdmobMREC3View != null)
//        {
//            AdmobMREC3View.Hide();
//        }
//    }
//    public void DestroyMREC()
//    {
//        print("Destroying MREC");
//        // Destroy MREC1 if exists
//        if (AdmobMREC1View != null)
//        {
//            AdmobMREC1View.Destroy();
//            AdmobMREC1View = null;
//        }

//        // Destroy MREC2 if exists
//        if (AdmobMREC2View != null)
//        {
//            AdmobMREC2View.Destroy();
//            AdmobMREC2View = null;
//        }

//        // Destroy MREC3 if exists
//        if (AdmobMREC3View != null)
//        {
//            AdmobMREC3View.Destroy();
//            AdmobMREC3View = null;
//        }

//        // Reset all MREC flags
//        isAdmobMREC1Loaded = false;
//        isAdmobMREC1Loading = false;

//        isAdmobMREC2Loaded = false;
//        isAdmobMREC2Loading = false;

//        isAdmobMREC3Loaded = false;
//        isAdmobMREC3Loading = false;

//        isShowingMREC = false;
//        isMRECAutoRefreshActive = false;

//        // Reset retry delay
//        mrecRetryDelay = 5f;

//        // Start loading from MREC1
//        LoadMREC1();
//    }

//    #endregion

//    private void onBannerPaidEvent(AdValue adValue)
//    {
//        Debug.LogError($"Admob On Ad Revenue : {(adValue.Value / 1000000f)} , AdValue : {adValue.Value}, Currency Code : {adValue.CurrencyCode}");

//        Dictionary<string, string> additionalParams = new Dictionary<string, string>();
//        additionalParams.Add(AFAdRevenueEvent.AD_TYPE, "Banner");
//        double revenue = adValue.Value / 1000000.0;

//        AppsFlyerAdRevenue.logAdRevenue("Admob",
//        AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeGoogleAdMob,
//        revenue,
//        adValue.CurrencyCode, additionalParams);

//    }
//    private void onInterstitialPaidEvent(AdValue adValue)
//    {
//        Debug.LogError($"Admob On Ad Revenue : {(adValue.Value / 1000000f)} , AdValue : {adValue.Value}, Currency Code : {adValue.CurrencyCode}");

//        Dictionary<string, string> additionalParams = new Dictionary<string, string>();
//        additionalParams.Add(AFAdRevenueEvent.AD_TYPE, "Interstitial");
//        double revenue = adValue.Value / 1000000.0;

//        AppsFlyerAdRevenue.logAdRevenue("Admob",
//        AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeGoogleAdMob,
//        revenue,
//        adValue.CurrencyCode, additionalParams);
//    }
//    private void onRewardedPaidEvent(AdValue adValue)
//    {
//        Debug.LogError($"Admob On Ad Revenue : {(adValue.Value / 1000000f)} , AdValue : {adValue.Value}, Currency Code : {adValue.CurrencyCode}");

//        Dictionary<string, string> additionalParams = new Dictionary<string, string>();
//        additionalParams.Add(AFAdRevenueEvent.AD_TYPE, "Rewarded");
//        double revenue = adValue.Value / 1000000.0;

//        AppsFlyerAdRevenue.logAdRevenue("Admob",
//        AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeGoogleAdMob,
//        revenue,
//        adValue.CurrencyCode, additionalParams);
//    }
//    private void onAppOpenPaidEvent(AdValue adValue)
//    {
//        Debug.LogError($"Admob On Ad Revenue : {(adValue.Value / 1000000f)} , AdValue : {adValue.Value}, Currency Code : {adValue.CurrencyCode}");

//        Dictionary<string, string> additionalParams = new Dictionary<string, string>();
//        additionalParams.Add(AFAdRevenueEvent.AD_TYPE, "AppOpen");
//        double revenue = adValue.Value / 1000000.0;

//        AppsFlyerAdRevenue.logAdRevenue("Admob",
//        AppsFlyerAdRevenueMediationNetworkType.AppsFlyerAdRevenueMediationNetworkTypeGoogleAdMob,
//        revenue,
//        adValue.CurrencyCode, additionalParams);
//    }


//}




