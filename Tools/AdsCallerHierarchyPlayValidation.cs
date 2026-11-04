#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class AdsCallerHierarchyPlayValidation : MonoBehaviour
{
    private const string Key = "AdsCaller.Hierarchy.PlayValidation";
    private readonly List<string> passed = new List<string>();
    private sealed class Provider : IOutAdsProvider
    {
        public int Banners, HiddenBanners, Large, HiddenLarge, Interstitials, Rewards;
        public bool IsBannerAdShowing => false;
        public void ShowBanner() { Banners++; }
        public void HideBanner() { HiddenBanners++; }
        public void ShowLargeBanner() { Large++; }
        public void HideLargeBanner() { HiddenLarge++; }
        public void ShowInterstitial() { Interstitials++; }
        public void ShowRewardedAd(Action success, Action failure = null) { Rewards++; success(); success(); }
    }
    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (SessionState.GetBool(Key, false)) new GameObject("Hierarchy Runtime Validation").AddComponent<AdsCallerHierarchyPlayValidation>();
    }
    private void Check(bool condition, string label) { if (!condition) throw new Exception(label); passed.Add(label); }
    private IEnumerator Start()
    {
        var routine = Tests();
        while (true)
        {
            object next;
            try { if (!routine.MoveNext()) break; next = routine.Current; }
            catch (Exception e) { Debug.LogException(e); Finish(1); yield break; }
            yield return next;
        }
        string output = Environment.GetEnvironmentVariable("ADS_HIERARCHY_RESULTS") ?? "Temp/AdsCallerHierarchyPlayResults.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        File.WriteAllLines(output, passed); Debug.Log("ADS_HIERARCHY_PLAY_PASS " + passed.Count); Finish(0);
    }
    private static void Finish(int code) { Time.timeScale = 1f; SessionState.SetBool(Key, false); EditorApplication.Exit(code); }
    private IEnumerator Tests()
    {
        var panelObject = new GameObject("Panel"); panelObject.SetActive(false);
        var panel = panelObject.AddComponent<AdsPanelBehaviour>(); panel.banner = AdsPanelBehaviour.Treatment.Show;
        panel.largeBanner = AdsPanelBehaviour.Treatment.Hide; panel.revertBannerOnDisable = panel.revertLargeBannerOnDisable = true;
        panel.delaySeconds = 0.05f; panelObject.SetActive(true);
        yield return new WaitForSecondsRealtime(0.1f);
        Check(!AdsMediator.TryGetInstance(out _), "panel waits for bootstrap without spawning a ghost");
        panelObject.SetActive(false);
        var mediator = new GameObject("Mediator").AddComponent<AdsMediator>(); mediator.adsMode = EnumsJar_Salon.AdsMode.Online;
        mediator.removeAdsPlayerPrefKey = "HierarchyValidation." + Guid.NewGuid().ToString("N");
        var provider = new Provider(); AdsProviderRegistry.Register(AdsProviderKind.Online, provider);
        yield return null;
        Check(provider.Banners == 0 && provider.HiddenLarge == 0 && provider.HiddenBanners == 0, "disabled waiting panel neither applies nor reverses treatment");
        panelObject.SetActive(true); panelObject.SetActive(false); yield return new WaitForSecondsRealtime(0.1f);
        Check(provider.Banners == 0 && provider.HiddenLarge == 0 && provider.HiddenBanners == 0, "disable cancels pending panel delay");
        Time.timeScale = 0f; panelObject.SetActive(true); yield return new WaitForSecondsRealtime(0.15f);
        Check(provider.Banners == 1 && provider.HiddenLarge == 1, "paused panel routes treatments through mediator using real time");
        panelObject.SetActive(false);
        Check(provider.HiddenBanners == 1 && provider.Large == 1, "disable reverses applied treatments once");
        panelObject.SetActive(true); yield return new WaitForSecondsRealtime(0.15f);
        Check(provider.Banners == 2 && provider.HiddenLarge == 2, "re-enabled panel applies only one cycle");
        var action = new GameObject("Action").AddComponent<AdsButtonAction>(); action.action = AdsButtonAction.Action.ShowRewarded;
        int earned = 0, failed = 0; action.onRewardEarned.AddListener(() => earned++); action.onRewardFailed.AddListener(() => failed++);
        action.Execute(); Check(provider.Rewards == 1 && earned == 1 && failed == 0, "reward action routes through mediator and grants once");
        action.action = AdsButtonAction.Action.ShowInterstitial; action.Execute(); Check(provider.Interstitials == 1, "interstitial action routes through mediator");
        action.action = AdsButtonAction.Action.HideAllBanners; action.Execute();
        Check(provider.HiddenBanners == 2 && provider.HiddenLarge == 3, "hide-all action hides both banner formats");
        mediator.useAdvancedRouting = true; mediator.bannerProvider = AdsProviderKind.CrossPromo;
        var cross = new Provider(); AdsProviderRegistry.Register(AdsProviderKind.CrossPromo, cross);
        action.action = AdsButtonAction.Action.ShowBanner; action.Execute();
        Check(cross.Banners == 1 && provider.Banners == 2, "combined routing respects configured CrossPromo banner provider");
        AdsProviderRegistry.Unregister(AdsProviderKind.CrossPromo, cross);
        AdsProviderRegistry.Unregister(AdsProviderKind.Online, provider);
        action.action = AdsButtonAction.Action.ShowRewarded; action.Execute();
        Check(earned == 1 && failed == 1, "unavailable providers invoke failure without a reward");
    }
}
#endif
