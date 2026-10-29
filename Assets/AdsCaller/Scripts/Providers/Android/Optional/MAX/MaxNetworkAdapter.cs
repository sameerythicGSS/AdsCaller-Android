using System;
using AdPosition = AdsBannerPosition;

namespace AdsCallerAndroid
{
    public sealed class MaxNetworkAdapter : AdsNetworkAdapter
    {
        private readonly bool[] ready = new bool[5];
        private readonly int[] showRequests = new int[5];
        private readonly bool[] created = new bool[2];
        private readonly bool[] quarantined = new bool[5];
        private bool initializing;
        public override EnumsJar.AdNetworkSource Source => EnumsJar.AdNetworkSource.MAX;
        public MaxNetworkAdapter(AdsCallerConfig config, Action<Action> dispatch) : base(config, dispatch) { Subscribe(); }
        public override void Initialize()
        {
            if (initializing || Initialized || string.IsNullOrWhiteSpace(Config.MaxSdkKey)) return;
            initializing = true;
            if (MaxSdk.IsInitialized()) { SetReady(); return; }
            MaxSdk.SetSdkKey(Config.MaxSdkKey);
            MaxSdk.InitializeSdk();
        }
        private void SdkReady(MaxSdkBase.SdkConfiguration settings) { Dispatch(SetReady); }
        public override bool CanShow(OutAdFormat f)
        {
            if (!Initialized || disposed || quarantined[(int)f] || string.IsNullOrWhiteSpace(Config.MaxId(f))) return false;
            switch (f)
            {
                case OutAdFormat.Interstitial: return MaxSdk.IsInterstitialReady(Config.MaxId(f));
                case OutAdFormat.Rewarded: return MaxSdk.IsRewardedAdReady(Config.MaxId(f));
                case OutAdFormat.AppOpen: return MaxSdk.IsAppOpenAdReady(Config.MaxId(f));
                default: return ready[(int)f];
            }
        }
        public override void Load(OutAdFormat f)
        {
            if (!Initialized || quarantined[(int)f] || CanShow(f)) return;
            string id = Config.MaxId(f);
            if (string.IsNullOrWhiteSpace(id)) return;
            switch (f)
            {
                case OutAdFormat.Interstitial: MaxSdk.LoadInterstitial(id); break;
                case OutAdFormat.Rewarded: MaxSdk.LoadRewardedAd(id); break;
                case OutAdFormat.AppOpen: MaxSdk.LoadAppOpenAd(id); break;
                case OutAdFormat.Banner:
                    if (created[0]) MaxSdk.LoadBanner(id);
                    else { created[0] = true; MaxSdk.CreateBanner(id, new MaxSdk.AdViewConfiguration(Config.defaultBannerPosition.ToMaxPos())); MaxSdk.HideBanner(id); MaxSdk.StopBannerAutoRefresh(id); }
                    break;
                case OutAdFormat.LargeBanner:
                    if (created[1]) MaxSdk.LoadMRec(id);
                    else { created[1] = true; MaxSdk.CreateMRec(id, new MaxSdk.AdViewConfiguration(Config.defaultLargeBannerPosition.ToMaxPos())); MaxSdk.HideMRec(id); MaxSdk.StopMRecAutoRefresh(id); }
                    break;
            }
        }
        public override void Show(OutAdFormat f, int request)
        {
            showRequests[(int)f] = request;
            switch (f)
            {
                case OutAdFormat.Interstitial: MaxSdk.ShowInterstitial(Config.MaxId(f)); break;
                case OutAdFormat.Rewarded: MaxSdk.ShowRewardedAd(Config.MaxId(f)); break;
                case OutAdFormat.AppOpen: MaxSdk.ShowAppOpenAd(Config.MaxId(f)); break;
            }
        }
        public override void SetBanner(OutAdFormat f, bool visible, AdPosition position)
        {
            if (!Initialized || !created[(int)f]) return;
            string id = Config.MaxId(f);
            if (f == OutAdFormat.Banner)
            {
                MaxSdk.UpdateBannerPosition(id, position.ToMaxPos());
                if (visible && CanShow(f)) { MaxSdk.ShowBanner(id); MaxSdk.StartBannerAutoRefresh(id); }
                else { MaxSdk.HideBanner(id); MaxSdk.StopBannerAutoRefresh(id); }
            }
            else
            {
                MaxSdk.UpdateMRecPosition(id, position.ToMaxPos());
                if (visible && CanShow(f)) { MaxSdk.ShowMRec(id); MaxSdk.StartMRecAutoRefresh(id); }
                else { MaxSdk.HideMRec(id); MaxSdk.StopMRecAutoRefresh(id); }
            }
        }
        public override void Invalidate(OutAdFormat f)
        {
            ready[(int)f] = false; showRequests[(int)f] = 0;
            if (f == OutAdFormat.Banner && created[0]) { MaxSdk.DestroyBanner(Config.MaxId(f)); created[0] = false; }
            if (f == OutAdFormat.LargeBanner && created[1]) { MaxSdk.DestroyMRec(Config.MaxId(f)); created[1] = false; }
        }
        public override void QuarantineAfterTimeout(OutAdFormat f)
        {
            quarantined[(int)f] = true;
            Invalidate(f);
        }
        private void NativeEvent(OutAdFormat f, string id, NetworkEvent stage, string reason = null)
        {
            if (id != Config.MaxId(f)) return;
            int request = showRequests[(int)f];
            Dispatch(() =>
            {
                if (disposed) return;
                if (quarantined[(int)f])
                {
                    if (stage == NetworkEvent.Closed || stage == NetworkEvent.ShowFailed)
                        quarantined[(int)f] = false;
                    return;
                }
                if (stage == NetworkEvent.Loaded) ready[(int)f] = true;
                if (stage == NetworkEvent.LoadFailed) ready[(int)f] = false;
                Emit(f, stage, request, reason);
            });
        }
        private void Revenue(string id, MaxSdkBase.AdInfo info)
        {
            bool ours = false;
            foreach (OutAdFormat f in Enum.GetValues(typeof(OutAdFormat))) ours |= id == Config.MaxId(f);
            if (!ours) return;
            Dispatch(() => { if (!disposed) AdsAnalytics.LogRevenue(new AdRevenueInfo(info.NetworkName, "MAX", id, info.AdFormat, info.Revenue)); });
        }
        private void InterstitialLoaded(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Interstitial, id, NetworkEvent.Loaded);
        private void InterstitialLoadFailed(string id, MaxSdkBase.ErrorInfo error) => NativeEvent(OutAdFormat.Interstitial, id, NetworkEvent.LoadFailed, error.ToString());
        private void InterstitialOpened(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Interstitial, id, NetworkEvent.Opened);
        private void InterstitialClosed(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Interstitial, id, NetworkEvent.Closed);
        private void InterstitialShowFailed(string id, MaxSdkBase.ErrorInfo error, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Interstitial, id, NetworkEvent.ShowFailed, error.ToString());
        private void RewardedLoaded(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Rewarded, id, NetworkEvent.Loaded);
        private void RewardedLoadFailed(string id, MaxSdkBase.ErrorInfo error) => NativeEvent(OutAdFormat.Rewarded, id, NetworkEvent.LoadFailed, error.ToString());
        private void RewardedOpened(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Rewarded, id, NetworkEvent.Opened);
        private void RewardedClosed(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Rewarded, id, NetworkEvent.Closed);
        private void RewardedShowFailed(string id, MaxSdkBase.ErrorInfo error, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Rewarded, id, NetworkEvent.ShowFailed, error.ToString());
        private void RewardedReward(string id, MaxSdkBase.Reward reward, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Rewarded, id, NetworkEvent.Reward);
        private void AppOpenLoaded(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.AppOpen, id, NetworkEvent.Loaded);
        private void AppOpenLoadFailed(string id, MaxSdkBase.ErrorInfo error) => NativeEvent(OutAdFormat.AppOpen, id, NetworkEvent.LoadFailed, error.ToString());
        private void AppOpenOpened(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.AppOpen, id, NetworkEvent.Opened);
        private void AppOpenClosed(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.AppOpen, id, NetworkEvent.Closed);
        private void AppOpenShowFailed(string id, MaxSdkBase.ErrorInfo error, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.AppOpen, id, NetworkEvent.ShowFailed, error.ToString());
        private void BannerLoaded(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.Banner, id, NetworkEvent.Loaded);
        private void BannerLoadFailed(string id, MaxSdkBase.ErrorInfo error) => NativeEvent(OutAdFormat.Banner, id, NetworkEvent.LoadFailed, error.ToString());
        private void LargeBannerLoaded(string id, MaxSdkBase.AdInfo info) => NativeEvent(OutAdFormat.LargeBanner, id, NetworkEvent.Loaded);
        private void LargeBannerLoadFailed(string id, MaxSdkBase.ErrorInfo error) => NativeEvent(OutAdFormat.LargeBanner, id, NetworkEvent.LoadFailed, error.ToString());
        private void Subscribe()
        {
            MaxSdkCallbacks.OnSdkInitializedEvent += SdkReady;
            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += InterstitialLoaded;
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += InterstitialLoadFailed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent += InterstitialOpened;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += InterstitialClosed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += InterstitialShowFailed;
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += Revenue;
            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += RewardedLoaded;
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += RewardedLoadFailed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent += RewardedOpened;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += RewardedClosed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += RewardedShowFailed;
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += RewardedReward;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += Revenue;
            MaxSdkCallbacks.AppOpen.OnAdLoadedEvent += AppOpenLoaded;
            MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent += AppOpenLoadFailed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent += AppOpenOpened;
            MaxSdkCallbacks.AppOpen.OnAdHiddenEvent += AppOpenClosed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent += AppOpenShowFailed;
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent += Revenue;
            MaxSdkCallbacks.Banner.OnAdLoadedEvent += BannerLoaded;
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent += BannerLoadFailed;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent += Revenue;
            MaxSdkCallbacks.MRec.OnAdLoadedEvent += LargeBannerLoaded;
            MaxSdkCallbacks.MRec.OnAdLoadFailedEvent += LargeBannerLoadFailed;
            MaxSdkCallbacks.MRec.OnAdRevenuePaidEvent += Revenue;
        }
        private void Unsubscribe()
        {
            MaxSdkCallbacks.OnSdkInitializedEvent -= SdkReady;
            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent -= InterstitialLoaded;
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent -= InterstitialLoadFailed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent -= InterstitialOpened;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent -= InterstitialClosed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent -= InterstitialShowFailed;
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent -= Revenue;
            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent -= RewardedLoaded;
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent -= RewardedLoadFailed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent -= RewardedOpened;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent -= RewardedClosed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent -= RewardedShowFailed;
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent -= RewardedReward;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent -= Revenue;
            MaxSdkCallbacks.AppOpen.OnAdLoadedEvent -= AppOpenLoaded;
            MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent -= AppOpenLoadFailed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent -= AppOpenOpened;
            MaxSdkCallbacks.AppOpen.OnAdHiddenEvent -= AppOpenClosed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent -= AppOpenShowFailed;
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent -= Revenue;
            MaxSdkCallbacks.Banner.OnAdLoadedEvent -= BannerLoaded;
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent -= BannerLoadFailed;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent -= Revenue;
            MaxSdkCallbacks.MRec.OnAdLoadedEvent -= LargeBannerLoaded;
            MaxSdkCallbacks.MRec.OnAdLoadFailedEvent -= LargeBannerLoadFailed;
            MaxSdkCallbacks.MRec.OnAdRevenuePaidEvent -= Revenue;
        }
        public override void Dispose()
        {
            disposed = true; Unsubscribe();
            if (Initialized) { Invalidate(OutAdFormat.Banner); Invalidate(OutAdFormat.LargeBanner); }
        }
    }
}

public static class AdPosExtension
{
    public static MaxSdkBase.AdViewPosition ToMaxPos(this AdPosition position)
    {
        switch (position)
        {
            case AdPosition.Top: return MaxSdkBase.AdViewPosition.TopCenter;
            case AdPosition.TopLeft: return MaxSdkBase.AdViewPosition.TopLeft;
            case AdPosition.TopRight: return MaxSdkBase.AdViewPosition.TopRight;
            case AdPosition.BottomLeft: return MaxSdkBase.AdViewPosition.BottomLeft;
            case AdPosition.BottomRight: return MaxSdkBase.AdViewPosition.BottomRight;
            case AdPosition.Center: return MaxSdkBase.AdViewPosition.Centered;
            default: return MaxSdkBase.AdViewPosition.BottomCenter;
        }
    }
}
