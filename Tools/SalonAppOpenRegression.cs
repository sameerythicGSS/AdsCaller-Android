using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SalonAppOpenRegression
{
    private const string Pending = "SalonAppOpenRegression.Pending";
    private static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    private static readonly List<string> passed = new List<string>();
    private static double started;
    private static string output;

    static SalonAppOpenRegression()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            output = Path.GetFullPath("Validation/AppOpen");
            Directory.CreateDirectory(output);
            started = EditorApplication.timeSinceStartup;
            steps.Push(CheckAll());
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 120) throw new Exception("Timed out");
            EditorApplication.QueuePlayerLoopUpdate();
            while (steps.Count > 0)
            {
                var current = steps.Peek();
                if (!current.MoveNext()) { steps.Pop(); continue; }
                if (current.Current is IEnumerator nested) { steps.Push(nested); continue; }
                return;
            }
            Finish(null);
        }
        catch (Exception error) { Finish(error); }
    }

    private static void Finish(Exception error)
    {
        EditorApplication.update -= Tick;
        Time.timeScale = 1;
        File.WriteAllText(Path.Combine(output, "results.txt"), string.Join("\n", passed) +
            (error == null ? "\nPASS\n" : "\nFAIL: " + error));
        if (error != null) Debug.LogException(error);
        else Debug.Log("APPOPEN_REGRESSION_PASSED: " + passed.Count);
        EditorApplication.Exit(error == null ? 0 : 1);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        passed.Add(message);
    }

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, value);
    private static object Get(object target, string name) => target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(target);
    private static void State(AdsCallerSalon provider, bool background) => typeof(AdsCallerSalon).GetMethod("HandleAppState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(provider, new object[] { background });
    private static void ReadyResume(AdsCallerSalon provider)
    {
        State(provider, true);
        Set(provider, "backgroundAt", Time.realtimeSinceStartup - 10f);
        State(provider, false);
    }
    private static IEnumerator CheckAll()
    {
        var config = ScriptableObject.CreateInstance<AdsConfiguration>();
        Require(!config.canShowAppOpen && config.showAppOpenOnLaunch && config.showAppOpenOnResume, "AppOpen opt-in preserves existing flows; launch/resume defaults ready");
        var editor = UnityEditor.Editor.CreateEditor(config);
        var inspector = editor.CreateInspectorGUI();
        Require(inspector != null, "Custom configuration inspector created");
        var foldouts = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Foldout>(inspector).ToList();
        Require(foldouts.Count == 9, "Nine config sections include every ad type");
        Require(foldouts.Find(f => f.text == "App Open") != null, "App Open has a dedicated foldout");
        Object.DestroyImmediate(editor);
        config.canInitialize = true;
        config.showBannerOnStart = config.startPopAdCycleOnStart = false;
        config.showAppOpenOnLaunch = false;
        config.canShowAppOpen = true;
        config.delayBetweenAppopen = 0;
        config.fullscreenResumeSuppressionSeconds = 0;
        config.removeAdsPlayerPrefKey = "AppOpenRegressionRemoved";
        PlayerPrefs.DeleteKey(config.removeAdsPlayerPrefKey);
        PlayerPrefs.DeleteKey("RemoveAds");
        var mediatorOwner = new GameObject("AppOpen mediator");
        var mediator = mediatorOwner.AddComponent<AdsMediator>();
        mediator.adsMode = EnumsJar_Salon.AdsMode.CrossPromo;
        mediator.useAdsCallerRewarded = false;
        var owner = new GameObject("AppOpen provider");
        owner.SetActive(false);
        var salon = owner.AddComponent<AdsCallerSalon>();
        salon.config = config;
        owner.SetActive(true);
        var factory = owner.GetComponent<AdUIFactory>();
        var warmup = typeof(AdUIFactory).GetMethod("PreloadAdPrefabs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        foreach (string handleName in new[] { "bannerHandle", "interstitialHandle", "rewardedHandle", "largeBannerHandle" })
        {
            var handle = (UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<GameObject>)Get(factory, handleName);
            Require(handle.IsValid(), handleName + " requested before startup waits for first prefab");
            warmup.Invoke(factory, null);
            Require(handle.Equals(Get(factory, handleName)), handleName + " warmup reuses owned request");
        }
        float deadline = Time.realtimeSinceStartup + 25f;
        while (!salon.ArePrefabsLoaded && Time.realtimeSinceStartup < deadline) yield return null;
        Require(salon.ArePrefabsLoaded, "Shipped Addressables UI prefabs load");
        var texture = new Texture2D(8, 8);
        var sprite = Sprite.Create(texture, new Rect(0,0,8,8), Vector2.one * .5f);
        var entry = new GameAdEntry { gameName = "App Open Test", gamePackageName = "test.appopen", gameInterstitialImages = new List<Sprite> { sprite } };
        salon.SetRuntimeCatalog(new List<GameAdEntry> { entry });
        salon.InitializeSystem();
        Require(salon.GetAvailability(OutAdFormat.AppOpen).CanShow, "Manual AppOpen ready with existing catalog image");
        int opened = 0, closed = 0, interOpened = 0, interClosed = 0, results = 0;
        AdShowOutcome last = default;
        salon.OnAppOpenOpened += () => opened++;
        salon.OnAppOpenClosed += () => closed++;
        salon.OnInterstitialOpened += () => interOpened++;
        salon.OnInterstitialClosed += () => interClosed++;
        Action<AdShowOutcome> result = value => { last = value; results++; };
        Time.timeScale = .65f;
        AudioListener.volume = .42f;
        salon.ShowAppOpen(result);
        Require(salon.IsAppOpenShowing && AdsFullscreenCoordinator.IsBusy && opened == 1, "Manual AppOpen opens and holds fullscreen lease");
        Require(Time.timeScale == 0 && AudioListener.volume == 0, "AppOpen pauses gameplay and audio");
        Require(!salon.IsInterstitialShowing && salon.currentInterstitialIndex == -1 && interOpened == 0, "Independent UI, rotation and interstitial callbacks");
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.Busy && results == 1, "Duplicate AppOpen returns Busy exactly once");
        var ui = (SalonInterstitialAd)Get(salon, "appOpenAdUI");
        Require(ui.image.sprite == sprite, "AppOpen shows actual catalog sprite");
        yield return Wait(.1f);
        ui.OnCloseButtonClicked();
        Require(!salon.IsAppOpenShowing && !AdsFullscreenCoordinator.IsBusy && closed == 1 && results == 2 && last.Result == AdShowResult.Closed, "Close completes once and releases lease");
        Require(Mathf.Approximately(Time.timeScale,.65f) && Mathf.Approximately(AudioListener.volume,.42f), "Close restores prior gameplay and audio state");
        Require(interClosed == 0, "AppOpen close does not raise interstitial callback");
        ui.OnCloseButtonClicked();
        Require(closed == 1 && results == 2, "Repeated close is harmless");
        mediator._pauseAppOpen = true;
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.Disabled && !salon.IsAppOpenShowing, "Mediator pause blocks direct provider calls immediately");
        Require((bool)Get(salon,"_pauseAppOpen"), "Salon private pause follows mediator");
        mediator.ShowAppOpen();
        Require(!salon.IsAppOpenShowing, "Mediator pause blocks facade calls");
        mediator._pauseAppOpen = false;
        mediator.ShowAppOpen();
        Require(salon.IsAppOpenShowing, "Mediator routes Cross Promo AppOpen");
        ui.OnCloseButtonClicked();
        config.canShowAppOpen = false;
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.Disabled, "Format enable toggle enforced");
        config.canShowAppOpen = true;
        PlayerPrefs.SetInt(config.removeAdsPlayerPrefKey,1);
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.Disabled, "CrossPromo Remove Ads enforced");
        PlayerPrefs.DeleteKey(config.removeAdsPlayerPrefKey);
        PlayerPrefs.SetInt("RemoveAds",1);
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.Disabled, "Shared Remove Ads enforced");
        PlayerPrefs.DeleteKey("RemoveAds");
        AdsFullscreenCoordinator.TryAcquire("test online",OutAdFormat.Rewarded,out int lease,out _);
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.Busy && !salon.IsAppOpenShowing, "Online fullscreen blocks CrossPromo AppOpen");
        AdsFullscreenCoordinator.Release(lease);
        config.fullscreenResumeSuppressionSeconds = 10;
        Require(!salon.GetAvailability(OutAdFormat.AppOpen).CanShow, "Shared fullscreen suppression enforced");
        config.fullscreenResumeSuppressionSeconds = 0;
        config.delayBetweenAppopen = 20;
        Require(!salon.GetAvailability(OutAdFormat.AppOpen).CanShow, "AppOpen interval enforced");
        config.delayBetweenAppopen = 0;
        entry.gameInterstitialImages.Clear();
        salon.ShowAppOpen(result);
        Require(last.Result == AdShowResult.NotReady && !AdsFullscreenCoordinator.IsBusy, "Missing creative skips without fullscreen lock leak");
        entry.gameInterstitialImages.Add(sprite);
        // Manual behavior has passed. Exercise automatic launch and resume next.
        config.showAppOpenOnLaunch = true;
        config.appOpenInitialDelaySeconds = 0;
        Set(salon,"launchHandled",false);
        Set(salon,"appOpenStartedAt",Time.realtimeSinceStartup);
        yield return Wait(.1f);
        Require(salon.IsAppOpenShowing, "Automatic launch opens when ready");
        ui.OnCloseButtonClicked();
        int afterLaunch = opened;
        yield return Wait(.1f);
        Require(opened == afterLaunch, "Launch runs once per session");
        config.minimumBackgroundSeconds = 3;
        State(salon,true); State(salon,false);
        Require(!salon.IsAppOpenShowing, "Brief background trip skips resume");
        ReadyResume(salon);
        Require(salon.IsAppOpenShowing, "Eligible background resume automatically opens");
        State(salon,true); Set(salon,"backgroundAt",Time.realtimeSinceStartup-10);
        ui.OnCloseButtonClicked(); State(salon,false);
        Require(!salon.IsAppOpenShowing, "Background during fullscreen cannot chain another AppOpen");
        Set(salon,"suppressNextAppOpenResume",true);
        ReadyResume(salon);
        Require(!salon.IsAppOpenShowing, "Store return suppressed");
        ReadyResume(salon);
        Require(salon.IsAppOpenShowing, "Store suppression consumed once");
        ui.OnCloseButtonClicked();
        mediator._pauseAppOpen=true;
        ReadyResume(salon);
        Require(!salon.IsAppOpenShowing, "Mediator pause blocks automatic resume");
        mediator._pauseAppOpen=false;
        yield return Wait(.1f);
        Require(!salon.IsAppOpenShowing, "Unpausing never replays a missed resume");
        mediator.useAdvancedRouting=true;
        mediator.appOpenProvider=AdsProviderKind.Online;
        ReadyResume(salon);
        Require(!salon.IsAppOpenShowing, "Cross Promo automatic lifecycle respects Online routing");
        mediator.appOpenProvider=AdsProviderKind.CrossPromo;
        ReadyResume(salon);
        Require(salon.IsAppOpenShowing, "Advanced Cross Promo routing enables resume");
        ui.OnCloseButtonClicked();
        config.AppOpenStrategy=2;
        Set(salon,"launchHandled",false);
        yield return Wait(.1f);
        Require(!salon.IsAppOpenShowing, "Resume-only strategy skips launch");
        config.AppOpenStrategy=1;
        Set(salon,"appOpenStartedAt",Time.realtimeSinceStartup-30);
        yield return Wait(.1f);
        Require(!salon.IsAppOpenShowing, "Expired startup window cannot interrupt gameplay later");
        config.showAppOpenOnLaunch=false;
        config.canShowInterstitial=true;
        config.interstitialMediaType=EnumsJar_Salon.AdMediaType.Image;
        ((SalonInterstitialAd)Get(salon,"interstitialAdUI")).closeButtonDelay=0;
        salon.ShowInterstitial(result);
        Require(salon.IsInterstitialShowing && interOpened==1, "Existing interstitial still opens with its own callback");
        ((SalonInterstitialAd)Get(salon,"interstitialAdUI")).OnCloseButtonClicked();
        yield return Wait(.1f);
        Require(!salon.IsInterstitialShowing && interClosed==1, "Existing interstitial still hides and raises its close callback");
        // Unity batch mode does not pump the Game View EndOfFrame used by the
        // existing Unity 6 interstitial waiter. Complete that boundary explicitly.
        if (AdsFullscreenCoordinator.IsBusy)
            typeof(AdsCallerSalon).GetMethod("CompleteInterstitial",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(salon,new object[]{AdShowResult.Closed,"batch EndOfFrame boundary"});
        Require(!AdsFullscreenCoordinator.IsBusy && last.Format==OutAdFormat.Interstitial, "Interstitial result boundary releases fullscreen lease");
        int originalIndex=salon.currentInterstitialIndex;
        salon.ShowAppOpen(result);
        ui.OnCloseButtonClicked();
        Require(salon.currentInterstitialIndex==originalIndex && interOpened==1 && interClosed==1, "AppOpen preserves interstitial rotation and callbacks after reuse");
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var pause=typeof(AdsCallerSalon).GetMethod("OnApplicationPause",flags);
        var focus=typeof(AdsCallerSalon).GetMethod("OnApplicationFocus",flags);
        int beforeResume=opened;
        focus.Invoke(salon,new object[]{false});
        pause.Invoke(salon,new object[]{true});
        Set(salon,"backgroundAt",Time.realtimeSinceStartup-10);
        pause.Invoke(salon,new object[]{false});
        Require(!salon.IsAppOpenShowing, "Pause resume waits until app regains focus");
        focus.Invoke(salon,new object[]{true});
        Require(salon.IsAppOpenShowing && opened==beforeResume+1, "Combined focus and pause events produce one resume ad");
        focus.Invoke(salon,new object[]{true});
        pause.Invoke(salon,new object[]{false});
        Require(opened==beforeResume+1, "Duplicate foreground notifications cannot double show");
        ui.OnCloseButtonClicked();
        foreach (string prefabName in new[]{"Interstitial","Interstitial_landscape"})
        {
            var dormant=new GameObject("Dormant template"); dormant.SetActive(false);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AdsCaller/SalonAds/Prefabs/AdBodies/"+prefabName+".prefab");
            var template=Object.Instantiate(prefab,dormant.transform).GetComponent<SalonInterstitialAd>();
            template.gameObject.SetActive(false);
            var original=Get(salon,"interstitialAdUI");
            Set(salon,"interstitialAdUI",template);
            Object.Destroy(ui.gameObject);
            yield return null;
            Set(salon,"appOpenAdUI",null);
            salon.ShowAppOpen(result);
            ui=(SalonInterstitialAd)Get(salon,"appOpenAdUI");
            Require(salon.IsAppOpenShowing && ui.image.sprite==sprite && ui.closeButton!=null, prefabName+" AppOpen renders with existing wired prefab");
            ui.OnCloseButtonClicked();
            Require(!AdsFullscreenCoordinator.IsBusy,prefabName+" AppOpen releases fullscreen on close");
            Set(salon,"interstitialAdUI",original);
            Object.Destroy(dormant);
        }
        salon.ShowAppOpen(result);
        salon.enabled=false;
        Require(!salon.IsAppOpenShowing && !AdsFullscreenCoordinator.IsBusy && last.Result==AdShowResult.Disabled, "Provider disable closes UI and completes outstanding session");
        Object.Destroy(owner); Object.Destroy(mediatorOwner);
        Object.Destroy(config); Object.Destroy(sprite); Object.Destroy(texture);
        yield return null;
        Time.timeScale=1;
        AudioListener.volume=1;
    }
}
