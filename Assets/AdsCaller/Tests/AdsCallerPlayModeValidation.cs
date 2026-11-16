#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AdsCallerAndroid;
using AdPosition = AdsBannerPosition;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class AdsCallerPlayModeValidation : MonoBehaviour
{
    private static readonly List<string> Passed = new List<string>();
    private const string RunKey = "AdsCaller.Validation.PlayMode";
    private bool hadLaunchCount;
    private int originalLaunchCount;
    private void RestoreLaunchCount()
    {
        if (hadLaunchCount) PlayerPrefs.SetInt("UserEnteredGameplay", originalLaunchCount);
        else PlayerPrefs.DeleteKey("UserEnteredGameplay");
        PlayerPrefs.Save();
    }
    public static void RunPlayMode()
    {
        SessionState.SetBool(RunKey, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (SessionState.GetBool(RunKey, false)) new GameObject("AdsCallerValidation").AddComponent<AdsCallerPlayModeValidation>();
    }
    private sealed class FakeNetwork : AdsNetworkAdapter
    {
        public int Initializes, Shows, LoadCalls, Request;
        public bool ReadyAd, OpenOnShow = true, BannerVisible;
        public OutAdFormat LastFormat;
        public override EnumsJar.AdNetworkSource Source => EnumsJar.AdNetworkSource.AdMob;
        public FakeNetwork(AdsCallerConfig config) : base(config, a => a()) { }
        public override void Initialize() { if (Initialized) return; Initializes++; SetReady(); }
        public override bool CanShow(OutAdFormat f) => Initialized && ReadyAd;
        public override void Load(OutAdFormat f) { LoadCalls++; }
        public void Loaded(OutAdFormat f) { ReadyAd = true; Emit(f, NetworkEvent.Loaded); }
        public override void Show(OutAdFormat f, int request) { Shows++; Request = request; LastFormat = f; if (OpenOnShow) Emit(f, NetworkEvent.Opened, request); }
        public void Signal(NetworkEvent stage, int? request = null) { Emit(LastFormat, stage, request ?? Request); }
        public override void SetBanner(OutAdFormat f, bool visible, AdPosition position) { if (f == OutAdFormat.Banner) BannerVisible = visible; }
        public override void Invalidate(OutAdFormat f) { ReadyAd = false; }
        public override void Dispose() { disposed = true; }
    }
    private static object Get(object obj, string field) => obj.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(obj);
    private static void Set(object obj, string field, object value) => obj.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(obj, value);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); Passed.Add(message); }
    private IEnumerator Start()
    {
        hadLaunchCount = PlayerPrefs.HasKey("UserEnteredGameplay"); originalLaunchCount = PlayerPrefs.GetInt("UserEnteredGameplay", 0);
        var test = Tests();
        while (true)
        {
            object next;
            try { if (!test.MoveNext()) break; next = test.Current; }
            catch (Exception e) { RestoreLaunchCount(); Debug.LogException(e); SessionState.SetBool(RunKey, false); EditorApplication.Exit(1); yield break; }
            yield return next;
        }
        System.IO.Directory.CreateDirectory("Validation/Migration");
        System.IO.File.WriteAllLines("Validation/Migration/playmode-assertions.txt", Passed);
        Debug.Log("ADS_PLAYMODE_PASS " + Passed.Count);
        RestoreLaunchCount();
        SessionState.SetBool(RunKey, false); EditorApplication.Exit(0);
    }
    private IEnumerator Tests()
    {
        var config = ScriptableObject.CreateInstance<AdsCallerConfig>();
        config.initializeOnAwake = config.initializeOnStart = false;
        config.requestConsentOnInitialize = false;
        config.enableFirebase = config.enableAppsFlyer = false;
        config.canShowLargeBanner = config.isUsingAppOpenAd = false;
        config.interstitialSource = config.rewardedSource = EnumsJar.AdNetworkSource.AdMob;
        config.AdMobInterstitialId = "inter"; config.AdMobRewardedId = "reward"; config.AdMobBannerId = "banner";
        config.interstitialCooldown = 0; config.interstitialShowingDelay = 0.02f; config.rewardCloseGraceSeconds = 0;
        AdsMediator ghost = AdsMediator.Instance;
        var mediatorGo = new GameObject("Mediator"); var mediator = mediatorGo.AddComponent<AdsMediator>();
        yield return null;
        Check(AdsMediator.Instance == mediator && ghost == null, "configured mediator replaces an early no-ad ghost");
        mediator.removeAdsPlayerPrefKey = "AdsCaller.PlayValidation." + Guid.NewGuid().ToString("N");
        var go = new GameObject("Network"); go.SetActive(false); var caller = go.AddComponent<AdsCaller>(); caller.config = config; go.SetActive(true);
        var networks = (List<AdsNetworkAdapter>)Get(caller, "networks"); foreach (var n in networks) n.Dispose(); networks.Clear();
        var fake = new FakeNetwork(config);
        typeof(AdsCaller).GetMethod("AddNetwork", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(caller, new object[] { fake });
        yield return null;
        Check(PlayerPrefs.GetInt("UserEnteredGameplay", 0) == (originalLaunchCount < int.MaxValue ? originalLaunchCount + 1 : originalLaunchCount), "returning-user app-open policy records one launch");
        caller.InitializeAds(); Check(fake.Initializes == 0, "consent gate prevents SDK initialization");
        caller.SetConsentReady(true); caller.InitializeAds(); caller.InitializeAds();
        Check(fake.Initializes == 1, "repeated initialization initializes SDK once");
        int loads = fake.LoadCalls; caller.LoadRewardedAd(); caller.LoadRewardedAd();
        Check(fake.LoadCalls == loads, "only one in-flight load per format");
        fake.Loaded(OutAdFormat.Rewarded);
        int rewards = 0, results = 0; AdShowResult last = AdShowResult.Failed;
        caller.ShowRewardedAd(() => rewards++, o => { results++; last = o.Result; });
        Check(fake.Shows == 1 && AdsFullscreenCoordinator.IsBusy, "direct network show holds shared lease");
        int busy = 0;
        caller.ShowRewardedAd(() => rewards += 100, o => { if (o.Result == AdShowResult.Busy) busy++; });
        Check(busy == 1 && fake.Shows == 1, "rapid second rewarded request cannot overwrite first");
        fake.Signal(NetworkEvent.Reward); fake.Signal(NetworkEvent.Reward); fake.Signal(NetworkEvent.Closed);
        yield return null; yield return null;
        Check(rewards == 1 && results == 1 && last == AdShowResult.Completed, "reward plus close completes once on main thread");
        fake.Loaded(OutAdFormat.Rewarded);
        caller.ShowRewardedAd(() => rewards++, o => { results++; last = o.Result; });
        fake.Signal(NetworkEvent.Closed); yield return null; yield return null;
        Check(rewards == 1 && results == 2 && last == AdShowResult.Closed, "early close completes without reward");
        fake.Loaded(OutAdFormat.Rewarded);
        caller.ShowRewardedAd(() => rewards++, o => { results++; last = o.Result; });
        fake.Signal(NetworkEvent.ShowFailed);
        Check(results == 3 && last == AdShowResult.Failed && !AdsFullscreenCoordinator.IsBusy, "display failure completes caller and releases lease");
        fake.Loaded(OutAdFormat.Rewarded); fake.OpenOnShow = false;
        caller.ShowRewardedAd(() => rewards++, o => { results++; last = o.Result; });
        Set(caller, "requestedAt", Time.realtimeSinceStartup - 100);
        yield return null;
        Check(last == AdShowResult.TimedOut && !AdsFullscreenCoordinator.IsBusy, "lost native show callback times out and releases the fullscreen lease");
        fake.Signal(NetworkEvent.Closed); yield return null; yield return null;
        Check(!AdsFullscreenCoordinator.IsBusy, "late native close is ignored after timeout recovery");
        fake.OpenOnShow = true; fake.Loaded(OutAdFormat.Banner);
        caller.ShowBanner(); Check(fake.BannerVisible, "banner show records visibility intent");
        caller.HideBanner(); fake.Loaded(OutAdFormat.Banner);
        Check(!fake.BannerVisible, "late banner load cannot undo hide");
        caller.ShowBanner(AdPosition.TopLeft);
        Check(config.defaultBannerPosition == AdPosition.Bottom, "runtime positioning leaves ScriptableObject unchanged");
        var appOpenSettings = (AdsCallerConfig)Get(caller, "settings");
        appOpenSettings.isUsingAppOpenAd = true;
        appOpenSettings.appOpenSource = EnumsJar.AdNetworkSource.AdMob;
        appOpenSettings.AdMobAppOpenId = "appopen";
        appOpenSettings.AppOpenStrategy = 2;
        fake.Loaded(OutAdFormat.AppOpen);
        mediator._pauseAppOpen = true;
        int appOpenShows = fake.Shows;
        caller.ShowAppOpen(o => last = o.Result);
        Check(last == AdShowResult.Disabled && fake.Shows == appOpenShows, "mediator pause blocks direct Online AppOpen");
        mediator._pauseAppOpen = false;
        mediator.ShowAppOpen();
        Check(fake.Shows == appOpenShows + 1 && fake.LastFormat == OutAdFormat.AppOpen && AdsFullscreenCoordinator.IsBusy,
            "mediator routes AppOpen through optional Online capability");
        fake.Signal(NetworkEvent.Closed); yield return null; yield return null;
        Check(!AdsFullscreenCoordinator.IsBusy, "mediated Online AppOpen close releases fullscreen lease");
        appOpenSettings.isUsingAppOpenAd = false;
        fake.Loaded(OutAdFormat.Interstitial); int before = fake.Shows;
        caller.ShowInterstitial(o => last = o.Result); caller.ShowInterstitial(o => { });
        AdsMediator.RemoveAds();
        yield return new WaitForSecondsRealtime(0.1f);
        Check(fake.Shows == before && !AdsFullscreenCoordinator.IsBusy, "remove ads cancels queued interstitial before SDK show");
        Check(!fake.BannerVisible, "remove ads hides network banner");
        fake.Loaded(OutAdFormat.Rewarded);
        fake.Invalidate(OutAdFormat.Rewarded);
        int rewardedLoads = fake.LoadCalls;
        caller.LoadRewardedAd();
        Check(fake.LoadCalls == rewardedLoads + 1, "remove ads still permits rewarded loading");
        fake.Loaded(OutAdFormat.Rewarded);
        Check(caller.GetAvailability(OutAdFormat.Rewarded).CanShow, "remove ads preserves rewarded cache availability");
        Check(caller.GetAvailability(OutAdFormat.Interstitial).State == AdAvailabilityState.Disabled, "remove ads still disables interstitial availability");
        before = fake.Shows;
        mediator.ShowRewardedAd(() => rewards++, () => results += 100);
        Check(fake.Shows == before + 1, "mediated rewarded reaches native adapter after remove ads");
        fake.Signal(NetworkEvent.Reward); fake.Signal(NetworkEvent.Closed);
        yield return null; yield return null;
        Check(rewards == 2 && !AdsFullscreenCoordinator.IsBusy, "rewarded after remove ads grants once and releases fullscreen lease");
        var snapshot = (AdsCallerConfig)Get(caller, "settings");
        snapshot.showAdNotAvailablePopup = true;
        caller.ShowRewardedAd(() => rewards++, o => last = o.Result);
        Check(last == AdShowResult.NotReady && FindObjectsOfType<AdNotAvailablePopup>().Length == 1, "actual Android unavailable request displays configured popup");
        yield return new WaitForSecondsRealtime(2.2f);
        Check(FindObjectsOfType<AdNotAvailablePopup>().Length == 0, "actual Android feedback closes after two seconds");
        PlayerPrefs.DeleteKey(mediator.removeAdsPlayerPrefKey); PlayerPrefs.Save();
        Destroy(go); Destroy(mediatorGo); Destroy(config); yield return null;
    }
}
#endif
