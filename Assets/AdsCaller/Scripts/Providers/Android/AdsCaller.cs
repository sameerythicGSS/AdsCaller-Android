using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdsCallerAndroid;
using AdPosition = AdsBannerPosition;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Android provider. Saved policy lives in AdsCallerConfig; this component owns runtime state only.</summary>
public class AdsCaller : MonoBehaviour, IOutAdsProvider, IAppOpenAdsProvider, IAdsAvailabilityProvider, IResultOutAdsProvider, IPositionedOutAdsProvider, IManagedFullscreenProvider, IRewardedUnavailableFeedback
{
    public static AdsCaller Instance { get; private set; }
    public AdsCallerConfig config;
    public static readonly string RemoveAdsKey = "RemoveAds";
    public static bool _pauseAppOpen, userEnteredGameplay;
    public bool InitSucceded => IsInitialized;
    public bool IsInitialized => networks.Exists(n => n.Initialized);
    public bool IsBannerAdShowing { get; private set; }
    public event Action<AdAvailability> AvailabilityChanged;
    public delegate void BypassRewardDelegate(Action onComplete);
    public BypassRewardDelegate OnBypassedRewardGranted = callback => AdsShowSession.InvokeSafely(callback);

    private sealed class LoadState { public bool Loading; public float Started, Next; public int Attempts; public string Error; }
    private const int MaxInitializationAttempts = 3;
    private static readonly OutAdFormat[] Formats = (OutAdFormat[])Enum.GetValues(typeof(OutAdFormat));
    private readonly Dictionary<AdsNetworkAdapter, int> initializationAttempts = new();
    private readonly Dictionary<AdsNetworkAdapter, float> initializationRetryAt = new();
    private readonly List<AdsNetworkAdapter> networks = new List<AdsNetworkAdapter>();
    private readonly Dictionary<AdsNetworkAdapter, LoadState[]> loads = new Dictionary<AdsNetworkAdapter, LoadState[]>();
    private readonly ConcurrentQueue<Action> callbacks = new ConcurrentQueue<Action>();
    private readonly Dictionary<AdsNetworkAdapter, float> initializationStarted = new Dictionary<AdsNetworkAdapter, float>();
    private readonly Dictionary<AdsNetworkAdapter, string> initializationErrors = new Dictionary<AdsNetworkAdapter, string>();
    private readonly bool[] bannerWanted = new bool[2];
    private readonly AdPosition[] positions = new AdPosition[2];
    private AdsCallerConfig settings;
    private AdsShowSession pending;
    private AdsNetworkAdapter showingNetwork;
    private int requestId, initialScene;
    private bool nativeIssued, closing, destroyed, consentReady, consentRequested, initializeRequested, wasRemoved, hadBackground, lastBusy;
    private float requestedAt, shownAt, lastFullscreen = float.NegativeInfinity, lastAppOpen = float.NegativeInfinity;
    private float backgroundAt, startupAt, bannerDue;
    private bool firstOpenHandled, consentResultReceived;
    private NetworkReachability lastReachability;
    private IAdsConsentController consent;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        transform.SetParent(null); DontDestroyOnLoad(gameObject);
        if (config == null) config = Resources.Load<AdsCallerConfig>("AdsCallerConfig");
        if (config == null) { Logger.Error("[AdsCaller/Android] Assign AdsCallerConfig; provider remains unavailable."); return; }
        settings = Instantiate(config);
        startupAt = Time.realtimeSinceStartup; initialScene = SceneManager.GetActiveScene().buildIndex;
        positions[0] = settings.defaultBannerPosition; positions[1] = settings.defaultLargeBannerPosition;
        consent = AdsAndroidSdk.CreateConsent(settings, Dispatch, SetConsentReady);
        AddNetwork(AdsAndroidSdk.CreateNetwork("MAX", settings, Dispatch));
        AddNetwork(AdsAndroidSdk.CreateNetwork("AdMob", settings, Dispatch));
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (settings.initializeOnAwake) InitializeAds();
    }
    private void OnEnable()
    {
        if (Instance != this) return;
        AdsProviderRegistry.Register(AdsProviderKind.Online, this);
        AdsRuntimeGate.Changed += GateChanged;
        if (settings != null && initializeRequested) InitializeNetworks();
    }
    private void Start()
    {
        if (Instance != this || settings == null) return;
        int launches = PlayerPrefs.GetInt("UserEnteredGameplay", 0);
        PlayerPrefs.SetInt("UserEnteredGameplay", launches < int.MaxValue ? launches + 1 : launches);
        PlayerPrefs.Save();
        if (settings.initializeOnStart) InitializeAds();
        bannerWanted[0] = settings.canShowBanner; bannerDue = Time.realtimeSinceStartup + settings.bannerDelay;
        AdsAndroidAnalytics.Install(gameObject, settings);
    }
    private void OnDisable()
    {
        if (Instance != this) return;
        AdsProviderRegistry.Unregister(AdsProviderKind.Online, this);
        AdsRuntimeGate.Changed -= GateChanged;
        if (pending != null)
        {
            if (nativeIssued && !closing) showingNetwork?.QuarantineAfterTimeout(pending.Format);
            Finish(AdShowResult.Disabled, "Provider disabled");
        }
        else ApplyBanners();
    }
    private void OnDestroy()
    {
        if (Instance != this) return;
        destroyed = true;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        consent?.Dispose();
        AdsProviderRegistry.Unregister(AdsProviderKind.Online, this);
        AdsRuntimeGate.Changed -= GateChanged;
        var session = pending;
        pending = null;
        showingNetwork = null;
        session?.Complete(AdShowResult.Disabled, "Provider destroyed");
        foreach (var n in networks) n.Dispose();
        if (settings != null) Destroy(settings);
        Instance = null;
    }
    private void AddNetwork(AdsNetworkAdapter n)
    {
        if (n == null) return;
        networks.Add(n);
        var slots = new LoadState[5]; for (int i = 0; i < 5; i++) slots[i] = new LoadState(); loads[n] = slots;
        n.Ready += () => { initializationErrors.Remove(n); initializationStarted.Remove(n); initializationRetryAt.Remove(n); LoadEnabled(n); ApplyBanners(); NotifyAvailability(); if (n.Source == EnumsJar.AdNetworkSource.MAX && settings.showMediationDebugger) ShowDebugMediationManager(); };
        n.Event += (f, stage, request, reason) => HandleEvent(n, f, stage, request, reason);
    }
    private void Dispatch(Action callback) { if (!destroyed) callbacks.Enqueue(callback); }
    public void InitializeAds()
    {
        if (settings == null) return;
        initializeRequested = true;
        if (settings.isAdsBypass) { NotifyAvailability(); return; }
        if (consentReady) { InitializeNetworks(); return; }
        if (consentRequested) return;
        consentRequested = true;
        if (settings.requestConsentOnInitialize) consent.Request();
        else Logger.Note("[AdsCaller/Android] Waiting for external consent flow to call SetConsentReady.");
    }
    /// <summary>Permission to request ads is distinct from personalized-ad consent.</summary>
    public void SetConsentReady(bool canRequestAds)
    {
        consentResultReceived = true;
        consentReady = canRequestAds; consentRequested = canRequestAds;
        if (canRequestAds && initializeRequested) InitializeNetworks(); else GateChanged();
        NotifyAvailability();
    }
    public bool PrivacyOptionsRequired => consent != null && consent.PrivacyOptionsRequired;
    public void ShowPrivacyOptions() { consent?.ShowPrivacyOptions(); }
    private bool Allowed => settings != null && consentReady && AdsRuntimeGate.NetworkAdsAllowed && isActiveAndEnabled;
    private bool FormatAllowed(OutAdFormat format) => Allowed && (format == OutAdFormat.Rewarded || !AreAdsRemoved());
    private void InitializeNetworks()
    {
        if (!Allowed) return;
        foreach (var n in networks)
        {
            if (n.Initialized || initializationStarted.ContainsKey(n) ||
                !Array.Exists(Formats, format => settings.Uses(format, n.Source))) continue;
            if (n.Source == EnumsJar.AdNetworkSource.MAX && string.IsNullOrWhiteSpace(settings.MaxSdkKey))
            {
                initializationErrors[n] = "MAX SDK key missing";
                continue;
            }
            initializationAttempts.TryGetValue(n, out int attempts);
            if (attempts >= MaxInitializationAttempts ||
                initializationRetryAt.TryGetValue(n, out float retryAt) && Time.realtimeSinceStartup < retryAt) continue;

            initializationAttempts[n] = attempts + 1;
            initializationStarted[n] = Time.realtimeSinceStartup;
            try { n.Initialize(); }
            catch (Exception e) { InitializationFailed(n, e.Message); }
        }
    }
    private void InitializationFailed(AdsNetworkAdapter network, string reason)
    {
        initializationStarted.Remove(network);
        initializationErrors[network] = reason;
        initializationRetryAt[network] = Time.realtimeSinceStartup + RetryDelay(initializationAttempts[network]);
        Logger.Warn($"[AdsCaller/Android] {network.Source} initialization: {reason} (attempt {initializationAttempts[network]}/{MaxInitializationAttempts}).");
        NotifyAvailability();
    }
    private float RetryDelay(int attempts)
    {
        float delay = settings.retryBaseSeconds * Mathf.Pow(2, attempts - 1);
        return Mathf.Min(settings.retryMaximumSeconds, delay * UnityEngine.Random.Range(1 - settings.retryJitter, 1 + settings.retryJitter));
    }
    private void GateChanged()
    {
        if (pending != null && !nativeIssued && !FormatAllowed(pending.Format)) Finish(AdShowResult.Disabled, "Consent/runtime gate changed before show");
        foreach (var n in networks) foreach (OutAdFormat f in Formats)
            if (!FormatAllowed(f) && (pending == null || n != showingNetwork || f != pending.Format))
            {
                n.Invalidate(f);
                // MAX has no cancellation/token API for native fullscreen loads.
                if (n.Source != EnumsJar.AdNetworkSource.MAX || (int)f < 2) loads[n][(int)f].Loading = false;
            }
        if (Allowed && initializeRequested) { InitializeNetworks(); foreach (var n in networks) LoadEnabled(n); }
        ApplyBanners(); NotifyAvailability();
    }
    private void LoadEnabled(AdsNetworkAdapter n) { foreach (OutAdFormat f in Formats) EnsureLoad(n, f); }
    private void EnsureLoad(AdsNetworkAdapter n, OutAdFormat f)
    {
        if (!FormatAllowed(f) || !n.Initialized || !settings.Uses(f, n.Source) || n.CanShow(f) || n.IsLoadBlocked(f)) return;
        if (pending != null && showingNetwork == n && pending.Format == f) return;
        var s = loads[n][(int)f]; if (s.Loading || Time.realtimeSinceStartup < s.Next) return;
        s.Loading = true; s.Started = Time.realtimeSinceStartup;
        LogLifecycle(AdsLifecycleStage.Loading, f, n.Source.ToString());
        try { n.Load(f); } catch (Exception e) { FailedLoad(n, f, e.Message); }
    }
    private void FailedLoad(AdsNetworkAdapter n, OutAdFormat f, string reason)
    {
        var s = loads[n][(int)f]; s.Loading = false; s.Error = reason; s.Attempts = Math.Min(s.Attempts + 1, 16);
        s.Next = Time.realtimeSinceStartup + RetryDelay(s.Attempts);
        Logger.Warn($"[AdsCaller/Android] {n.Source}/{f}: {reason}; retry scheduled.");
        LogLifecycle(AdsLifecycleStage.LoadFailed, f, reason); NotifyAvailability();
    }
    public void LoadInterstitial() { foreach (var n in networks) EnsureLoad(n, OutAdFormat.Interstitial); }
    public void LoadRewardedAd() { foreach (var n in networks) EnsureLoad(n, OutAdFormat.Rewarded); }
    public void LoadAppOpenAd() { foreach (var n in networks) EnsureLoad(n, OutAdFormat.AppOpen); }
    private void Update()
    {
        while (callbacks.TryDequeue(out var callback)) AdsShowSession.InvokeSafely(callback);
        if (settings == null) return;
        float now = Time.realtimeSinceStartup;
        if (wasRemoved != AreAdsRemoved()) { wasRemoved = AreAdsRemoved(); GateChanged(); }
        bool reachable = Application.internetReachability != NetworkReachability.NotReachable;
        if (lastReachability != Application.internetReachability)
        {
            lastReachability = Application.internetReachability;
            if (reachable)
            {
                foreach (var slots in loads.Values) foreach (var slot in slots) slot.Next = now;
                foreach (var network in networks)
                {
                    if (network.Initialized || initializationStarted.ContainsKey(network)) continue;
                    initializationAttempts[network] = 0;
                    initializationRetryAt[network] = now;
                }
            }
        }
        bool retryInitialization = false;
        foreach (var network in networks)
        {
            if (initializationStarted.TryGetValue(network, out float started) && now - started >= settings.initializationTimeoutSeconds)
                InitializationFailed(network, "SDK initialization callback timed out");
            if (!network.Initialized && initializationRetryAt.TryGetValue(network, out float retryAt) &&
                now >= retryAt && initializationAttempts[network] < MaxInitializationAttempts) retryInitialization = true;

            foreach (var format in Formats)
            {
                var slot = loads[network][(int)format];
                if (slot.Loading && now - slot.Started >= settings.loadTimeoutSeconds)
                {
                    if (network.CanShow(format))
                    {
                        HandleEvent(network, format, NetworkEvent.Loaded, 0, null);
                        continue;
                    }
                    if (network.Source == EnumsJar.AdNetworkSource.AdMob) network.Invalidate(format);
                    FailedLoad(network, format, "SDK load callback timed out");
                }
                if (reachable) EnsureLoad(network, format);
            }
        }
        if (reachable && initializeRequested && retryInitialization) InitializeNetworks();
        if (pending != null && nativeIssued && !closing && !pending.IsCompleted)
        {
            float timeout = pending.DidOpen ? settings.fullscreenWatchdogSeconds : settings.showStartTimeoutSeconds;
            if (now - (pending.DidOpen ? shownAt : requestedAt) > timeout)
            {
                string reason = pending.DidOpen
                    ? "Native fullscreen did not report closing before the watchdog expired"
                    : "Native fullscreen did not report opening before the show timeout expired";
                Logger.Warn("[AdsCaller/Android] " + reason + "; invalidating the request and releasing its fullscreen lease.");
                showingNetwork?.QuarantineAfterTimeout(pending.Format);
                Finish(AdShowResult.TimedOut, reason);
            }
        }
        bool busy = AdsFullscreenCoordinator.IsBusy;
        if (busy != lastBusy || bannerDue > 0 && now >= bannerDue) { lastBusy = busy; ApplyBanners(); }
        if (!firstOpenHandled && now - startupAt >= settings.appOpenInitialDelaySeconds && IsAppOpenAvailable) TryInitialAppOpen();
    }
    public AdAvailability GetAvailability(OutAdFormat f)
    {
        if (settings == null) return new AdAvailability(f, AdAvailabilityState.ProviderUnavailable, "Config missing");
        if (!settings.IsEnabled(f) || (f != OutAdFormat.Rewarded && AreAdsRemoved()) || !AdsRuntimeGate.NetworkAdsAllowed || !isActiveAndEnabled)
            return new AdAvailability(f, AdAvailabilityState.Disabled, "Format, entitlement or runtime gate disabled");
        if (settings.isAdsBypass) return new AdAvailability(f, AdAvailabilityState.Ready, "Explicit test bypass");
        if (!networks.Exists(n => settings.Uses(f, n.Source)))
#if UNITY_EDITOR
            return new AdAvailability(f, AdAvailabilityState.NotReady, "Online SDK adapters run in player builds; enable explicit test bypass for an Editor preview");
#else
            return new AdAvailability(f, AdAvailabilityState.ProviderUnavailable, "Required Online SDK is absent, or no network ad unit is configured");
#endif
        if (!consentReady)
            return new AdAvailability(f, consentResultReceived ? AdAvailabilityState.NotReady : AdAvailabilityState.Initializing,
                consentResultReceived ? "Consent flow did not allow ad requests" : "Waiting for consent");
        if (ReadyNetwork(f) != null) return new AdAvailability(f, AdAvailabilityState.Ready);
        string reasons = null;
        bool loading = false, initializing = false;
        foreach (var n in networks)
        {
            if (!settings.Uses(f, n.Source)) continue;
            var slot = loads[n][(int)f];
            string detail = slot.Error;
            if (!n.Initialized)
            {
                if (!initializationErrors.TryGetValue(n, out detail))
                {
                    initializing = true;
                    detail = initializeRequested ? "Waiting for SDK initialization" : "Initialization has not been requested";
                }
            }
            else if (n.IsLoadBlocked(f)) detail = "Waiting for a previous fullscreen request to settle";
            else if (slot.Loading)
            {
                loading = true;
                detail = detail == null ? "Loading" : "Retrying after " + detail;
            }
            if (!string.IsNullOrEmpty(detail))
                reasons = (reasons == null ? "" : reasons + " | ") + n.Source + ": " + detail;
        }
        if (settings.IsNetworkFallbackEnabled(f))
        {
            var alternate = settings.Source(f) == EnumsJar.AdNetworkSource.MAX ? EnumsJar.AdNetworkSource.AdMob : EnumsJar.AdNetworkSource.MAX;
            string fallbackProblem = !settings.Uses(f, alternate) ? "ad unit ID is missing" :
                !networks.Exists(network => network.Source == alternate) ? "SDK adapter is unavailable" : null;
            if (fallbackProblem != null)
                reasons = (reasons == null ? "" : reasons + " | ") + alternate + " fallback: " + fallbackProblem;
        }
        return new AdAvailability(f, loading ? AdAvailabilityState.Loading :
            initializing ? AdAvailabilityState.Initializing : AdAvailabilityState.NotReady,
            reasons ?? "No configured network has a cached ad");
    }
    private AdsNetworkAdapter ReadyNetwork(OutAdFormat f)
    {
        var primary = networks.Find(n => n.Source == settings.Source(f));
        if (primary != null && settings.Uses(f, primary.Source) && primary.CanShow(f)) return primary;
        return networks.Find(n => settings.Uses(f, n.Source) && n.CanShow(f));
    }
    private void NotifyAvailability() { foreach (OutAdFormat f in Formats) AdsShowSession.InvokeSafely(() => AvailabilityChanged?.Invoke(GetAvailability(f))); }
    public void ShowInterstitial() => ShowInterstitial(null);
    public void ShowInterstitial(Action<AdShowOutcome> onResult) => Begin(OutAdFormat.Interstitial, null, onResult);
    public void ShowRewardedAd(Action onSuccess, Action onFail = null)
    { ShowRewardedAd(onSuccess, outcome => { if (outcome.Result != AdShowResult.Completed) onFail?.Invoke(); }); }
    public void ShowRewardedAd(Action onSuccess, Action<AdShowOutcome> onResult) => Begin(OutAdFormat.Rewarded, onSuccess, AdNotAvailablePopup.WithFeedback(onResult, ShowRewardedUnavailablePopup));
    public void ShowRewardedUnavailablePopup() => AdNotAvailablePopup.Show(settings != null && settings.showAdNotAvailablePopup, settings != null ? settings.adNotAvailablePopup : null);
    public bool IsAppOpenAvailable => GetAvailability(OutAdFormat.AppOpen).CanShow;
    public void ShowAppOpen() => ShowAppOpen(null);
    public void ShowAppOpen(Action<AdShowOutcome> onResult)
    {
        if (AdsMediator.TryGetInstance(out var mediator) && mediator._pauseAppOpen)
        {
            AdsShowSession.InvokeSafely(() => onResult?.Invoke(new AdShowOutcome(AdShowResult.Disabled, OutAdFormat.AppOpen, AdsProviderKind.Online, "AppOpen is paused by AdsMediator")));
            return;
        }
        Begin(OutAdFormat.AppOpen, null, onResult);
    }
    private void Begin(OutAdFormat f, Action reward, Action<AdShowOutcome> result)
    {
        var a = GetAvailability(f); AdShowResult rejected = AdShowResult.NotReady; string reason = a.Reason;
        if (pending != null || AdsFullscreenCoordinator.IsBusy) { rejected = AdShowResult.Busy; reason = "Fullscreen already reserved"; }
        else if (f != OutAdFormat.Rewarded && AreAdsRemoved()) rejected = AdShowResult.Removed;
        else if (a.State == AdAvailabilityState.Disabled) rejected = AdShowResult.Disabled;
        else if (settings != null && f == OutAdFormat.Interstitial && Time.realtimeSinceStartup - lastFullscreen < settings.interstitialCooldown)
        { rejected = AdShowResult.Capped; reason = "Interstitial cooldown"; }
        else if (a.CanShow)
        {
            if (!AdsShowSession.TryBegin(f, AdsProviderKind.Online, reward, result, out var session)) return;
            pending = session; requestId++; requestedAt = Time.realtimeSinceStartup; closing = nativeIssued = false;
            showingNetwork = ReadyNetwork(f); ApplyBanners(); StartCoroutine(ShowPending(session)); return;
        }
        AdsShowSession.InvokeSafely(() => result?.Invoke(new AdShowOutcome(rejected, f, AdsProviderKind.Online, reason)));
    }
    private IEnumerator ShowPending(AdsShowSession session)
    {
        if (session.Format == OutAdFormat.Interstitial) yield return new WaitForSecondsRealtime(settings.interstitialShowingDelay);
        if (pending != session || session.IsCompleted) yield break;
        if ((!Allowed && !settings.isAdsBypass) || (session.Format != OutAdFormat.Rewarded && AreAdsRemoved())) { Finish(AdShowResult.Disabled, "Eligibility changed before show"); yield break; }
        if (settings.isAdsBypass)
        {
            if (session.Format == OutAdFormat.Rewarded)
            {
                var prefab = settings.bypassRewardedPanel;
                if (prefab == null) prefab = Resources.Load<GameObject>("AdsCallerResources/BypassedRewardedPanel");
                if (prefab != null)
                {
                    var obj = Instantiate(prefab); var panel = obj.GetComponent<BypassedRewardedPanel>();
                    if (panel == null) { Destroy(obj); Finish(AdShowResult.Failed, "Bypass component missing"); yield break; }
                    panel.onRewardGranted = () => { if (pending == session) { session.EarnReward(); Finish(AdShowResult.Completed); } };
                    panel.onCancelled = () => { if (pending == session) Finish(AdShowResult.Closed, "Bypass closed without reward"); };
                    yield break;
                }
                session.EarnReward();
            }
            Finish(AdShowResult.Closed, "Explicit test bypass"); yield break;
        }
        showingNetwork = ReadyNetwork(session.Format);
        if (showingNetwork == null) { Finish(AdShowResult.NotReady, GetAvailability(session.Format).Reason); yield break; }
        nativeIssued = true; requestedAt = Time.realtimeSinceStartup;
        try { showingNetwork.Show(session.Format, requestId); } catch (Exception e) { Finish(AdShowResult.Failed, e.Message); }
    }
    private void HandleEvent(AdsNetworkAdapter n, OutAdFormat f, NetworkEvent stage, int request, string reason)
    {
        if (settings.isTestLog) Logger.Note($"[AdsCaller/Android] {n.Source}/{f}: {stage}; {reason}");
        if (stage == NetworkEvent.Loaded)
        {
            var s = loads[n][(int)f]; s.Loading = false; s.Attempts = 0; s.Error = null;
            LogLifecycle(AdsLifecycleStage.Loaded, f, n.Source.ToString());
            if (!FormatAllowed(f)) n.Invalidate(f);
            ApplyBanners(); NotifyAvailability(); return;
        }
        if (stage == NetworkEvent.LoadFailed)
        {
            if (loads[n][(int)f].Loading || !n.CanShow(f)) FailedLoad(n, f, reason);
            return;
        }
        if (pending == null || showingNetwork != n || pending.Format != f || request != requestId) return;
        switch (stage)
        {
            case NetworkEvent.Opened: pending.Open(); shownAt = Time.realtimeSinceStartup; LogLifecycle(AdsLifecycleStage.ShowStarted, f); break;
            case NetworkEvent.Reward: pending.EarnReward(); LogLifecycle(AdsLifecycleStage.RewardEarned, f); break;
            case NetworkEvent.Closed: if (!closing) { closing = true; StartCoroutine(FinishAfterClose(pending)); } break;
            case NetworkEvent.ShowFailed: Finish(AdShowResult.Failed, reason); break;
        }
    }
    private IEnumerator FinishAfterClose(AdsShowSession session)
    {
        if (session.Format == OutAdFormat.Rewarded) yield return new WaitForSecondsRealtime(settings.rewardCloseGraceSeconds);
        if (pending == session) Finish(AdShowResult.Closed, "Native fullscreen closed");
    }
    private void Finish(AdShowResult result, string reason = null)
    {
        var session = pending; if (session == null) return; var n = showingNetwork;
        pending = null; showingNetwork = null; nativeIssued = closing = false;
        if (n != null && (result == AdShowResult.Failed || result == AdShowResult.TimedOut))
            loads[n][(int)session.Format].Error = reason;
        lastFullscreen = Time.realtimeSinceStartup; if (session.Format == OutAdFormat.AppOpen) lastAppOpen = lastFullscreen;
        try { n?.Invalidate(session.Format); }
        catch (Exception exception) { Logger.Warn("[AdsCaller/Android] Ad cleanup failed: " + exception.Message); }
        session.Complete(result, reason);
        LogLifecycle(result == AdShowResult.Failed || result == AdShowResult.TimedOut ? AdsLifecycleStage.ShowFailed : AdsLifecycleStage.Closed, session.Format, reason);
        if (n != null) EnsureLoad(n, session.Format); ApplyBanners(); NotifyAvailability();
    }
    public void ShowBanner() { if (settings != null) ShowBanner(positions[0]); }
    public void ShowBanner(AdPosition position) { positions[0] = position; bannerWanted[0] = true; bannerDue = 0; ApplyBanners(); }
    public void ShowBanner<T>(T position) where T : struct, Enum => ShowBanner((AdPosition)Convert.ToInt32(position));
    public void HideBanner() { bannerWanted[0] = false; bannerDue = 0; ApplyBanners(); }
    public void ShowLargeBanner() { if (settings != null) ShowLargeBanner(positions[1]); }
    public void ShowLargeBanner(AdPosition position) { positions[1] = position; bannerWanted[1] = true; ApplyBanners(); }
    public void ShowLargeBanner<T>(T position) where T : struct, Enum => ShowLargeBanner((AdPosition)Convert.ToInt32(position));
    public void HideLargeBanner() { bannerWanted[1] = false; ApplyBanners(); }
    public void ShowBanner(EnumsJar_Salon.AdPosition position) => ShowBanner(ToGooglePosition(position));
    public void ShowLargeBanner(EnumsJar_Salon.AdPosition position) => ShowLargeBanner(ToGooglePosition(position));
    private static AdPosition ToGooglePosition(EnumsJar_Salon.AdPosition p)
    {
        switch (p)
        {
            case EnumsJar_Salon.AdPosition.TopLeft: return AdPosition.TopLeft;
            case EnumsJar_Salon.AdPosition.TopCenter: return AdPosition.Top;
            case EnumsJar_Salon.AdPosition.TopRight: return AdPosition.TopRight;
            case EnumsJar_Salon.AdPosition.BottomLeft: return AdPosition.BottomLeft;
            case EnumsJar_Salon.AdPosition.BottomRight: return AdPosition.BottomRight;
            case EnumsJar_Salon.AdPosition.MiddleCenter: return AdPosition.Center;
            default: return AdPosition.Bottom;
        }
    }
    private void ApplyBanners()
    {
        if (settings == null) return; IsBannerAdShowing = false;
        bool delayDone = Time.realtimeSinceStartup >= bannerDue; if (delayDone) bannerDue = 0;
        for (int i = 0; i < 2; i++)
        {
            var f = (OutAdFormat)i;
            bool visible = FormatAllowed(f) && !settings.isAdsBypass && settings.IsEnabled(f) && bannerWanted[i] && !AdsFullscreenCoordinator.IsBusy && (i != 0 || delayDone);
            foreach (var n in networks)
            {
                bool show = visible && n.Source == settings.Source(f); n.SetBanner(f, show, positions[i]);
                if (i == 0) IsBannerAdShowing |= show && n.CanShow(f);
            }
        }
    }
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    { if (settings != null && settings.showBannerOnSceneChange) { bannerWanted[0] = true; bannerDue = Time.realtimeSinceStartup + settings.bannerDelay; ApplyBanners(); } }
    private bool AutomaticAppOpenAllowed()
    {
        if (!AdsMediator.TryGetInstance(out var mediator)) return true;
        return !mediator._pauseAppOpen && mediator.adsMode != EnumsJar_Salon.AdsMode.None &&
            (mediator.useAdvancedRouting ? mediator.appOpenProvider == AdsProviderKind.Online : mediator.adsMode == EnumsJar_Salon.AdsMode.Online);
    }

    private void TryInitialAppOpen()
    {
        if (!AutomaticAppOpenAllowed() || firstOpenHandled || userEnteredGameplay || settings.AppOpenStrategy == 2) return;
        if (settings.AppOpenStrategy == 0 && PlayerPrefs.GetInt("UserEnteredGameplay", 0) <= 1) return;
        if (_pauseAppOpen || AdsFullscreenCoordinator.IsBusy || !FormatAllowed(OutAdFormat.AppOpen)) return;
        firstOpenHandled = true; ShowAppOpen();
    }
    private void OnApplicationPause(bool paused) { Dispatch(() => HandleAppState(paused)); }
    private void HandleAppState(bool paused)
    {
        if (settings == null) return; float now = Time.realtimeSinceStartup;
        if (paused) { hadBackground = true; backgroundAt = now; return; }
        bool eligible = hadBackground && now - backgroundAt >= settings.minimumBackgroundSeconds; hadBackground = false;
        if (!AutomaticAppOpenAllowed() || !eligible || _pauseAppOpen || AdsFullscreenCoordinator.IsBusy || now - lastFullscreen < settings.fullscreenResumeSuppressionSeconds || now - lastAppOpen < settings.delayBetweenAppopen) return;
        if (IsAppOpenAvailable) ShowAppOpen(); else LoadAppOpenAd();
    }
    public void ShowDebugMediationManager() { AdsAndroidSdk.ShowMaxDebugger(); }
    [ContextMenu("Log Ads Diagnostics")]
    public void LogDiagnostics()
    {
        Logger.Note($"[AdsCaller/Android] core={AdsCoreApi.Version}, consentReady={consentReady}, runtimeGate={AdsRuntimeGate.NetworkAdsAllowed}, fullscreen={AdsFullscreenCoordinator.ActiveDescription}");
        foreach (OutAdFormat f in Formats) { var a = GetAvailability(f); Logger.Note($"{f}: {a.State}; {a.Reason}"); }
    }
    private static void LogLifecycle(AdsLifecycleStage stage, OutAdFormat f, string reason = null)
    { AdsShowSession.InvokeSafely(() => AdsAnalytics.LogLifecycle(new AdsLifecycleInfo(stage, f, AdsProviderKind.Online, reason))); }
    public static bool SceneChanged() => Instance != null && SceneManager.GetActiveScene().buildIndex != Instance.initialScene;
    public static bool AreAdsRemoved() => AdsMediator.IsAdsRemoved();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; _pauseAppOpen = userEnteredGameplay = false; }
}
