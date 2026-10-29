using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class CrossPromoAdToggleValidation
{
    private static int assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    public static void Run()
    {
        GameObject owner = null;
        AdsConfiguration config = null;
        try
        {
            config = ScriptableObject.CreateInstance<AdsConfiguration>();
            Check(config.canShowBanner && config.canShowLargeBanner && config.canShowInterstitial && config.canShowPopAd,
                "New configurations preserve enabled defaults");
            var asset = AssetDatabase.LoadAssetAtPath<AdsConfiguration>("Assets/AdsCaller/SalonAds/AdsConfiguration.asset");
            Check(asset != null && asset.canShowBanner && asset.canShowLargeBanner && asset.canShowInterstitial && asset.canShowPopAd,
                "Existing configuration asset preserves enabled defaults");
            var serialized = new SerializedObject(config);
            foreach (string field in new[] { "canShowBanner", "canShowLargeBanner", "canShowInterstitial", "canShowPopAd" })
            {
                var property = serialized.FindProperty(field);
                Check(property != null && property.propertyType == SerializedPropertyType.Boolean, field + " is an Inspector toggle");
            }
            serialized.FindProperty("canShowBanner").boolValue = false;
            serialized.ApplyModifiedProperties();
            Check(!config.canShowBanner, "Inspector edits reach the runtime configuration");
            Undo.PerformUndo();
            Check(config.canShowBanner, "Inspector toggle supports Undo");

            owner = new GameObject("CrossPromo toggle validation");
            owner.SetActive(false); // Avoid Addressables loads; exercise provider API with controlled readiness.
            var salon = owner.AddComponent<AdsCallerSalon>();
            salon.config = config;
            config.canInitialize = true;
            config.removeAdsPlayerPrefKey = "CrossPromoToggleValidation_" + Guid.NewGuid();
            config.canShowBanner = config.canShowLargeBanner = config.canShowInterstitial = config.canShowPopAd = false;
            foreach (var format in new[] { OutAdFormat.Banner, OutAdFormat.LargeBanner, OutAdFormat.Interstitial })
                Check(salon.GetAvailability(format).State == AdAvailabilityState.Disabled,
                    format + " reports disabled even before loading completes");
            salon.ShowBanner();
            salon.ShowBanner(EnumsJar_Salon.AdPosition.TopCenter);
            salon.StartBannerCycle();
            salon.ShowLargeBanner();
            salon.ShowLargeBanner(EnumsJar_Salon.AdPosition.TopCenter);
            Check(!salon.IsBannerAdShowing && !salon.IsLargeBannerAdShowing && !salon.bannerCycleActive,
                "Manual display and cycle calls cannot bypass disabled formats");
            AdShowOutcome? result = null;
            salon.ShowInterstitial(outcome => result = outcome);
            Check(result.HasValue && result.Value.Result == AdShowResult.Disabled && !AdsFullscreenCoordinator.IsBusy,
                "Disabled interstitial completes its callback and releases the fullscreen lock");
            salon.StartPopAdCycle();
            salon.RegisterPopAdSlot(0);
            Check(!salon.popAdCycleActive && !salon.CanShowPopAds, "Disabled Pop ads cannot start or register");

            salon.SetRuntimeCatalog(new List<GameAdEntry> { new GameAdEntry() });
            config.showBannerOnStart = config.startPopAdCycleOnStart = true;
            salon.InitializeSystem();
            Check(salon.IsInitialized && !salon.bannerCycleActive && !salon.popAdCycleActive,
                "Startup preferences cannot bypass format toggles");

            typeof(AdsCallerSalon).GetProperty("ArePrefabsLoaded").SetValue(salon, true);
            SetField(salon, "bannerAdUI", owner.AddComponent<SalonBannerAd>());
            SetField(salon, "largeBannerAdUI", owner.AddComponent<SalonLargeBannerAd>());
            SetField(salon, "interstitialAdUI", owner.AddComponent<SalonInterstitialAd>());
            SetField(salon, "rewardedAdUI", owner.AddComponent<OutSalonRewardedAd>());
            config.canShowBanner = config.canShowLargeBanner = config.canShowInterstitial = config.canShowPopAd = true;
            foreach (var format in new[] { OutAdFormat.Banner, OutAdFormat.LargeBanner, OutAdFormat.Interstitial, OutAdFormat.Rewarded })
                Check(salon.GetAvailability(format).CanShow, format + " retains its enabled path");
            foreach (var format in new[] { OutAdFormat.Banner, OutAdFormat.LargeBanner, OutAdFormat.Interstitial })
            {
                config.canShowBanner = format != OutAdFormat.Banner;
                config.canShowLargeBanner = format != OutAdFormat.LargeBanner;
                config.canShowInterstitial = format != OutAdFormat.Interstitial;
                foreach (var other in new[] { OutAdFormat.Banner, OutAdFormat.LargeBanner, OutAdFormat.Interstitial, OutAdFormat.Rewarded })
                    Check(salon.GetAvailability(other).State == (other == format ? AdAvailabilityState.Disabled : AdAvailabilityState.Ready),
                        "Disabling " + format + " selectively preserves " + other);
            }

            int refreshed = 0;
            salon.OnPopAdRefreshed += (slot, game, sprite) => refreshed++;
            salon.RegisterPopAdSlot(0);
            config.canShowPopAd = false;
            typeof(AdsCallerSalon).GetMethod("CycleAllPopAds", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(salon, null);
            Check(refreshed == 1 && !salon.popAdCycleActive, "Disabling an existing Pop slot sends hide feedback and stops cycling");
            config.canShowPopAd = true;
            Check(salon.CanShowPopAds && salon.GetAvailability(OutAdFormat.Rewarded).CanShow,
                "Pop policy remains independent of other formats and rewarded ads");
            Debug.Log("CROSSPROMO_TOGGLES_PASS assertions=" + assertions);
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
        finally
        {
            if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
            if (config != null) UnityEngine.Object.DestroyImmediate(config);
        }
    }
}
