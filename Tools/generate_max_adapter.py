from pathlib import Path
p = Path(__file__).resolve().parents[1]/'Assets/AdsCaller/Scripts/Network/MaxNetworkAdapter.cs'
code = '''using System;
using GoogleMobileAds.Api;

namespace AdsCallerAndroid
{
    public sealed class MaxNetworkAdapter : AdsNetworkAdapter
    {
        private readonly bool[] ready = new bool[5];
        private readonly int[] showRequests = new int[5];
        private readonly bool[] created = new bool[2];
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
            if (!Initialized || disposed || string.IsNullOrWhiteSpace(Config.MaxId(f))) return false;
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
            if (!Initialized || CanShow(f)) return;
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
        private void NativeEvent(OutAdFormat f, string id, NetworkEvent stage, string reason = null)
        {
            if (id != Config.MaxId(f)) return;
            int request = showRequests[(int)f];
            Dispatch(() =>
            {
                if (disposed) return;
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
'''
formats=[('Interstitial','Interstitial'),('Rewarded','Rewarded'),('AppOpen','AppOpen'),('Banner','Banner'),('MRec','LargeBanner')]
subs=[('MaxSdkCallbacks.OnSdkInitializedEvent','SdkReady')]
for native,f in formats:
    events=[('Loaded','OnAdLoadedEvent','MaxSdkBase.AdInfo info',''),('LoadFailed','OnAdLoadFailedEvent','MaxSdkBase.ErrorInfo error',', error.ToString()')]
    if f not in ['Banner','LargeBanner']:
        events += [('Opened','OnAdDisplayedEvent','MaxSdkBase.AdInfo info',''),('Closed','OnAdHiddenEvent','MaxSdkBase.AdInfo info',''),('ShowFailed','OnAdDisplayFailedEvent','MaxSdkBase.ErrorInfo error, MaxSdkBase.AdInfo info',', error.ToString()')]
    if f=='Rewarded': events += [('Reward','OnAdReceivedRewardEvent','MaxSdkBase.Reward reward, MaxSdkBase.AdInfo info','')]
    for stage,event,args,reason in events:
        name=f+stage
        code+=f'        private void {name}(string id, {args}) => NativeEvent(OutAdFormat.{f}, id, NetworkEvent.{stage}{reason});\n'
        subs.append((f'MaxSdkCallbacks.{native}.{event}',name))
    subs.append((f'MaxSdkCallbacks.{native}.OnAdRevenuePaidEvent','Revenue'))
for name,op in [('Subscribe','+='),('Unsubscribe','-=')]:
    code+='        private void '+name+'()\n        {\n'
    for event,handler in subs: code+=f'            {event} {op} {handler};\n'
    code+='        }\n'
code+='''        public override void Dispose()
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
'''
p.write_text(code,encoding='utf-8')
