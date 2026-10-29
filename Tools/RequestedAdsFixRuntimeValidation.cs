#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

public sealed class RequestedAdsFixRuntimeValidation : MonoBehaviour
{
    private const string RunKey = "AdsCaller.RequestedFixes.Runtime";
    private int assertions;
    public static void Run()
    {
        SessionState.SetBool(RunKey, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (SessionState.GetBool(RunKey, false)) new GameObject("Requested fixes validation").AddComponent<RequestedAdsFixRuntimeValidation>();
    }
    private void Check(bool condition, string message) { if (!condition) throw new Exception(message); assertions++; }
    private static int PopupCount() => UnityEngine.Object.FindObjectsOfType<AdNotAvailablePopup>().Length;
    private IEnumerator Start()
    {
        var tests = Tests();
        while (true)
        {
            object current;
            try { if (!tests.MoveNext()) break; current = tests.Current; }
            catch (Exception e) { Time.timeScale = 1; SessionState.SetBool(RunKey, false); Debug.LogException(e); EditorApplication.Exit(1); yield break; }
            yield return current;
        }
        Time.timeScale = 1; SessionState.SetBool(RunKey, false);
        Debug.Log("ADS_FIX_RUNTIME_PASS assertions=" + assertions);
        EditorApplication.Exit(0);
    }
    private IEnumerator Tests()
    {
#if ENABLE_INPUT_SYSTEM
        var previousBackground = InputSystem.settings.backgroundBehavior;
        var previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        var previousUpdate = InputSystem.settings.updateMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.Update();
        InputState.Change(keyboard, new KeyboardState(Key.Enter));
        Check(AdsUiInput.WasConfirmPressed(), "Optional Input System Enter shortcut works");
        InputSystem.Update();
        InputState.Change(keyboard, new KeyboardState(Key.Escape));
        Check(AdsUiInput.WasCancelPressed(), "Optional Input System Escape shortcut works");
        InputSystem.RemoveDevice(keyboard);
        var gamepad = InputSystem.AddDevice<Gamepad>();
        InputSystem.Update();
        InputState.Change(gamepad, new GamepadState().WithButton(GamepadButton.South));
        Check(AdsUiInput.WasConfirmPressed(), "Optional Input System gamepad confirm works");
        InputSystem.Update();
        InputState.Change(gamepad, new GamepadState().WithButton(GamepadButton.East));
        Check(AdsUiInput.WasCancelPressed(), "Optional Input System gamepad cancel works");
        InputSystem.RemoveDevice(gamepad);
        InputSystem.settings.backgroundBehavior = previousBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
        InputSystem.settings.updateMode = previousUpdate;
#endif
        Check(PopupCount() == 0, "No popup initially");
        AdNotAvailablePopup.Show(false, null);
        Check(PopupCount() == 0, "Disabled toggle hides popup");
        Time.timeScale = 0;
        AdNotAvailablePopup.Show(true, null);
        Check(PopupCount() == 1, "Popup displayed while paused");
        yield return new WaitForSecondsRealtime(0.5f);
        AdNotAvailablePopup.Show(true, null);
        Check(PopupCount() == 1, "Repeated request reuses one popup");
        yield return new WaitForSecondsRealtime(1.6f);
        Check(PopupCount() == 1, "Repeated request restarts two-second lifetime");
        yield return new WaitForSecondsRealtime(0.6f);
        Check(PopupCount() == 0, "Popup closes using real time while paused");
        Time.timeScale = 1;

        var go = new GameObject("Mediator"); var mediator = go.AddComponent<AdsMediator>();
        mediator.removeAdsPlayerPrefKey = "AdsFixValidation." + Guid.NewGuid().ToString("N");
        PlayerPrefs.SetInt(mediator.removeAdsPlayerPrefKey, 1);
        mediator.adsMode = EnumsJar_Salon.AdsMode.Online;
        var online = new FakeProvider(AdsProviderKind.Online);
        var cross = new FakeProvider(AdsProviderKind.CrossPromo);
        AdsProviderRegistry.Register(AdsProviderKind.Online, online);
        AdsProviderRegistry.Register(AdsProviderKind.CrossPromo, cross);
        int rewards = 0, failures = 0;
        online.Complete = true;
        mediator.ShowRewardedAd(() => rewards++, () => failures++);
        Check(rewards == 1 && failures == 0 && online.Shows == 1, "RemoveAds allows rewarded through mediator");
        mediator.ShowInterstitial();
        Check(online.Interstitials == 0, "RemoveAds still blocks interstitial");

        online.Complete = false; cross.Complete = true;
        mediator.ShowRewardedAd(() => rewards++, () => failures++);
        Check(rewards == 2 && failures == 0 && cross.Shows == 1, "Rewarded fallback succeeds");
        Check(PopupCount() == 0 && online.Feedback == 0, "Successful fallback shows no unavailable popup");
        cross.Complete = false;
        mediator.ShowRewardedAd(() => rewards++, () => failures++);
        Check(failures == 1 && rewards == 2, "Final failure fires once without reward");
        Check(PopupCount() == 1 && online.Feedback == 1 && cross.Feedback == 0, "Final fallback failure displays primary config popup once");
        yield return new WaitForSecondsRealtime(2.2f);
        Check(PopupCount() == 0, "Mediated failure popup closes");
        AdsProviderRegistry.Unregister(AdsProviderKind.CrossPromo, cross);
        online.Available = false;
        mediator.ShowRewardedAd(() => rewards++, () => failures++);
        Check(PopupCount() == 1 && failures == 2, "Unready primary with absent fallback still shows configured feedback");
        yield return new WaitForSecondsRealtime(2.2f);
        online.Available = true;
        online.ShowRewardedAd(() => rewards++, o => failures++);
        Check(PopupCount() == 1 && online.Feedback == 3, "Direct provider request displays feedback");
        yield return new WaitForSecondsRealtime(2.2f);
        AdsProviderRegistry.Unregister(AdsProviderKind.Online, online);
        PlayerPrefs.DeleteKey(mediator.removeAdsPlayerPrefKey);
        Destroy(go); yield return null;
        Check(!AdNotAvailablePopup.IsUnavailable(new AdShowOutcome(AdShowResult.Closed, OutAdFormat.Rewarded, AdsProviderKind.Online)), "Early rewarded close does not show unavailable feedback");

        var salonType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("AdsCallerSalon")).FirstOrDefault(t => t != null);
        if (salonType != null)
        {
            var salonGo = new GameObject("Inactive CrossPromo"); salonGo.SetActive(false);
            var salon = salonGo.AddComponent(salonType);
            var configField = salonType.GetField("config");
            var config = ScriptableObject.CreateInstance(configField.FieldType);
            configField.SetValue(salon, config);
            config.GetType().GetField("canInitialize").SetValue(config, true);
            string key = "AdsFixCross." + Guid.NewGuid().ToString("N");
            config.GetType().GetField("removeAdsPlayerPrefKey").SetValue(config, key);
            PlayerPrefs.SetInt(key, 1);
            salonType.GetProperty("ArePrefabsLoaded").GetSetMethod(true).Invoke(salon, new object[] { true });
            salonType.GetField("isInitialized", BindingFlags.Public | BindingFlags.Instance).SetValue(salon, true);
            var catalogField = salonType.GetField("runtimeCatalog", BindingFlags.NonPublic | BindingFlags.Instance);
            var catalog = (IList)Activator.CreateInstance(catalogField.FieldType);
            catalog.Add(Activator.CreateInstance(catalogField.FieldType.GetGenericArguments()[0])); catalogField.SetValue(salon, catalog);
            var uiField = salonType.GetField("rewardedAdUI", BindingFlags.NonPublic | BindingFlags.Instance);
            var uiGo = new GameObject("Inactive reward UI"); uiGo.SetActive(false); uiField.SetValue(salon, uiGo.AddComponent(uiField.FieldType));
            var availability = (IAdsAvailabilityProvider)salon;
            Check(availability.GetAvailability(OutAdFormat.Rewarded).CanShow, "Actual CrossPromo rewarded availability ignores RemoveAds");
            Check(availability.GetAvailability(OutAdFormat.Interstitial).State == AdAvailabilityState.Disabled, "Actual CrossPromo interstitial honors RemoveAds");
            salonType.GetField("gameRewardedImageIndices", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(salon, new int[1]);
            var mediaField = config.GetType().GetField("rewardedMediaType");
            mediaField.SetValue(config, Enum.Parse(mediaField.FieldType, "Image"));
            int creativeFailures = 0;
            AdShowResult creativeResult = AdShowResult.Started;
            ((IResultOutAdsProvider)salon).ShowRewardedAd(() => rewards++, o => { creativeFailures++; creativeResult = o.Result; });
            Check(creativeFailures == 1 && creativeResult == AdShowResult.NotReady && !AdsFullscreenCoordinator.IsBusy, "Missing CrossPromo creative reports unavailability and releases lease");
            Check(PopupCount() == 0, "Actual CrossPromo disabled feedback stays hidden for missing creative");
            config.GetType().GetField("showAdNotAvailablePopup").SetValue(config, true);
            ((IResultOutAdsProvider)salon).ShowRewardedAd(() => rewards++, o => { creativeFailures++; creativeResult = o.Result; });
            Check(PopupCount() == 1 && creativeFailures == 2 && creativeResult == AdShowResult.NotReady, "Actual CrossPromo missing creative displays configured popup");
            yield return new WaitForSecondsRealtime(2.2f);
            PlayerPrefs.DeleteKey(key); Destroy(salonGo); Destroy(uiGo); Destroy(config);
        }
    }

    private sealed class FakeProvider : IOutAdsProvider, IAdsAvailabilityProvider, IResultOutAdsProvider, IRewardedUnavailableFeedback
    {
        private readonly AdsProviderKind kind;
        public bool Complete, Available = true;
        public int Shows, Interstitials, Feedback;
        public FakeProvider(AdsProviderKind kind) { this.kind = kind; }
        public bool IsInitialized => true;
        public bool IsBannerAdShowing => false;
        public event Action<AdAvailability> AvailabilityChanged { add { } remove { } }
        public AdAvailability GetAvailability(OutAdFormat format) => new AdAvailability(format, Available ? AdAvailabilityState.Ready : AdAvailabilityState.NotReady);
        public void ShowRewardedUnavailablePopup() { Feedback++; AdNotAvailablePopup.Show(true, null); }
        public void ShowRewardedAd(Action reward, Action<AdShowOutcome> result)
        {
            result = AdNotAvailablePopup.WithFeedback(result, ShowRewardedUnavailablePopup);
            Shows++;
            if (Complete) reward?.Invoke();
            result(new AdShowOutcome(Complete ? AdShowResult.Completed : AdShowResult.NotReady, OutAdFormat.Rewarded, kind));
        }
        public void ShowRewardedAd(Action reward, Action fail = null) => ShowRewardedAd(reward, o => { if (o.Result != AdShowResult.Completed) fail?.Invoke(); });
        public void ShowInterstitial() { Interstitials++; }
        public void ShowInterstitial(Action<AdShowOutcome> result) { ShowInterstitial(); }
        public void ShowBanner() { } public void HideBanner() { }
        public void ShowLargeBanner() { } public void HideLargeBanner() { }
    }
}
#endif
