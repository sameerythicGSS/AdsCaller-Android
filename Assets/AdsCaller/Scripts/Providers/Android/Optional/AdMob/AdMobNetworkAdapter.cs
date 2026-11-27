using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using AdPosition = AdsBannerPosition;
using UnityEngine;

namespace AdsCallerAndroid
{
    public sealed class AdMobNetworkAdapter : AdsNetworkAdapter
    {
        private InterstitialAd interstitial;
        private RewardedAd rewarded;
        private AppOpenAd appOpen;
        private readonly BannerView[] banners = new BannerView[2];
        private readonly bool[] bannerReady = new bool[2];
        private readonly bool[] wanted = new bool[2];
        private readonly AdPosition[] positions = new AdPosition[2];
        private readonly int[] generations = new int[5];
        private readonly int[] showRequests = new int[5];
        private float appOpenLoadedAt;
        public override EnumsJar.AdNetworkSource Source => EnumsJar.AdNetworkSource.AdMob;
        public AdMobNetworkAdapter(AdsCallerConfig config, Action<Action> dispatch) : base(config, dispatch)
        { positions[0] = config.defaultBannerPosition; positions[1] = config.defaultLargeBannerPosition; }

        public override void Initialize()
        {
            if (Initialized) return;
            MobileAds.SetRequestConfiguration(new RequestConfiguration { TestDeviceIds = new List<string>(Config.testDeviceIds ?? Array.Empty<string>()) });
            MobileAds.Initialize(_ => Dispatch(SetReady));
        }

        public override bool CanShow(OutAdFormat format)
        {
            if (!Initialized || disposed) return false;
            switch (format)
            {
                case OutAdFormat.Interstitial: return interstitial != null && interstitial.CanShowAd();
                case OutAdFormat.Rewarded: return rewarded != null && rewarded.CanShowAd();
                case OutAdFormat.AppOpen: return appOpen != null && appOpen.CanShowAd() && Time.realtimeSinceStartup - appOpenLoadedAt < Config.appOpenCacheHours * 3600;
                default: return bannerReady[(int)format];
            }
        }

        public override void Load(OutAdFormat format)
        {
            if (!Initialized || CanShow(format)) return;
            Invalidate(format);
            LoadTier(format, Config.GoogleIds(format), 0, generations[(int)format]);
        }

        private void LoadTier(OutAdFormat format, string[] ids, int tier, int generation, string priorErrors = null)
        {
            if (disposed || generation != generations[(int)format]) return;
            if (tier >= ids.Length) { Emit(format, NetworkEvent.LoadFailed, reason: priorErrors ?? "No AdMob ad unit is configured"); return; }
            string id = ids[tier];
            Action<string> failed = reason =>
            {
                if (disposed || generation != generations[(int)format]) return;
                Logger.Warn($"[AdsCaller/Android/AdMob] {format} tier {tier + 1}: {reason}");
                string detail = $"tier {tier + 1} ({id}): {reason}";
                LoadTier(format, ids, tier + 1, generation, priorErrors == null ? detail : priorErrors + " | " + detail);
            };
            Action<AdValue> paid = value => Dispatch(() =>
            {
                if (!disposed) AdsAnalytics.LogRevenue(new AdRevenueInfo("AdMob", "AdMob", id, format.ToString(), value.Value / 1000000d, value.CurrencyCode));
            });
            // The object generation is captured by every callback, including show and reward callbacks.
            Action<NetworkEvent, string> eventForAd = (stage, reason) =>
            {
                int request = showRequests[(int)format];
                Dispatch(() => { if (generation == generations[(int)format]) Emit(format, stage, request, reason); });
            };
            var request = new AdRequest();
            if (format == OutAdFormat.Interstitial)
                InterstitialAd.Load(id, request, (ad, error) => Dispatch(() =>
                {
                    if (disposed || generation != generations[(int)format]) { ad?.Destroy(); return; }
                    if (error != null || ad == null) { ad?.Destroy(); failed(error?.ToString() ?? "null ad"); return; }
                    interstitial = ad;
                    ad.OnAdPaid += paid;
                    ad.OnAdFullScreenContentOpened += () => eventForAd(NetworkEvent.Opened, null);
                    ad.OnAdFullScreenContentClosed += () => eventForAd(NetworkEvent.Closed, null);
                    ad.OnAdFullScreenContentFailed += e => eventForAd(NetworkEvent.ShowFailed, e.ToString());
                    Emit(format, NetworkEvent.Loaded);
                }));
            else if (format == OutAdFormat.Rewarded)
                RewardedAd.Load(id, request, (ad, error) => Dispatch(() =>
                {
                    if (disposed || generation != generations[(int)format]) { ad?.Destroy(); return; }
                    if (error != null || ad == null) { ad?.Destroy(); failed(error?.ToString() ?? "null ad"); return; }
                    rewarded = ad;
                    ad.OnAdPaid += paid;
                    ad.OnAdFullScreenContentOpened += () => eventForAd(NetworkEvent.Opened, null);
                    ad.OnAdFullScreenContentClosed += () => eventForAd(NetworkEvent.Closed, null);
                    ad.OnAdFullScreenContentFailed += e => eventForAd(NetworkEvent.ShowFailed, e.ToString());
                    Emit(format, NetworkEvent.Loaded);
                }));
            else if (format == OutAdFormat.AppOpen)
                AppOpenAd.Load(id, request, (ad, error) => Dispatch(() =>
                {
                    if (disposed || generation != generations[(int)format]) { ad?.Destroy(); return; }
                    if (error != null || ad == null) { ad?.Destroy(); failed(error?.ToString() ?? "null ad"); return; }
                    appOpen = ad; appOpenLoadedAt = Time.realtimeSinceStartup;
                    ad.OnAdPaid += paid;
                    ad.OnAdFullScreenContentOpened += () => eventForAd(NetworkEvent.Opened, null);
                    ad.OnAdFullScreenContentClosed += () => eventForAd(NetworkEvent.Closed, null);
                    ad.OnAdFullScreenContentFailed += e => eventForAd(NetworkEvent.ShowFailed, e.ToString());
                    Emit(format, NetworkEvent.Loaded);
                }));
            else
            {
                int index = (int)format;
                banners[index]?.Destroy();
                var size = format == OutAdFormat.LargeBanner ? AdSize.MediumRectangle : Config.useAdaptiveBanner ? AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth) : AdSize.Banner;
                var banner = new BannerView(id, size, (GoogleMobileAds.Api.AdPosition)(int)positions[index]);
                banners[index] = banner;
                banner.Hide();
                banner.OnAdPaid += paid;
                banner.OnBannerAdLoaded += () => Dispatch(() =>
                {
                    if (disposed || generation != generations[index] || banners[index] != banner) return;
                    bannerReady[index] = true;
                    if (wanted[index]) banner.Show(); else banner.Hide();
                    Emit(format, NetworkEvent.Loaded);
                });
                banner.OnBannerAdLoadFailed += error => Dispatch(() =>
                {
                    if (disposed || generation != generations[index] || banners[index] != banner) return;
                    bannerReady[index] = false; banner.Hide(); failed(error.ToString());
                });
                banner.LoadAd(request);
            }
        }

        public override void Show(OutAdFormat format, int request)
        {
            showRequests[(int)format] = request;
            switch (format)
            {
                case OutAdFormat.Interstitial: interstitial.Show(); break;
                case OutAdFormat.AppOpen: appOpen.Show(); break;
                case OutAdFormat.Rewarded:
                    int generation = generations[(int)format];
                    rewarded.Show(_ => Dispatch(() =>
                    { if (generation == generations[(int)format]) Emit(format, NetworkEvent.Reward, request); }));
                    break;
            }
        }
        public override void SetBanner(OutAdFormat format, bool visible, AdPosition position)
        {
            int index = (int)format; wanted[index] = visible; positions[index] = position;
            var banner = banners[index]; if (banner == null) return;
            banner.SetPosition((GoogleMobileAds.Api.AdPosition)(int)position);
            if (visible && bannerReady[index]) banner.Show(); else banner.Hide();
        }
        public override void Invalidate(OutAdFormat format)
        {
            generations[(int)format]++; showRequests[(int)format] = 0;
            switch (format)
            {
                case OutAdFormat.Interstitial: interstitial?.Destroy(); interstitial = null; break;
                case OutAdFormat.Rewarded: rewarded?.Destroy(); rewarded = null; break;
                case OutAdFormat.AppOpen: appOpen?.Destroy(); appOpen = null; break;
                default: int i = (int)format; banners[i]?.Destroy(); banners[i] = null; bannerReady[i] = false; break;
            }
        }
        public override void Dispose()
        { disposed = true; foreach (OutAdFormat f in Enum.GetValues(typeof(OutAdFormat))) Invalidate(f); }
    }
}
