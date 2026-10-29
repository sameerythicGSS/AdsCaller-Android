using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AdsCallerConfig)), CanEditMultipleObjects]
public class AdsCallerConfigEditor : Editor
{
    private static readonly string[][] Sections =
    {
        new[] { "SDK and testing", "MaxSdkKey", "AdMobAppId", "useGoogleTestAds", "testDeviceIds", "adMobStrategy", "isAdsBypass", "bypassRewardedPanel" },
        new[] { "Startup and consent", "initializeOnAwake", "initializeOnStart", "requestConsentOnInitialize", "tagForUnderAgeOfConsent", "initializationTimeoutSeconds", "showMediationDebugger" },
        new[] { "Banner", "canShowBanner", "bannerSource", "MaxBannerId", "AdMobBannerId", "AdMobBannerId_Medium", "AdMobBannerId_Low", "useAdaptiveBanner", "defaultBannerPosition", "showBannerOnSceneChange", "bannerDelay" },
        new[] { "MREC", "canShowLargeBanner", "largeBannerSource", "MaxLargeBannerId", "AdMobLargeBannerId", "AdMobLargeBannerId_Medium", "AdMobLargeBannerId_Low", "defaultLargeBannerPosition" },
        new[] { "Interstitial", "canShowInterstitial", "interstitialSource", "MaxInterstitialId", "AdMobInterstitialId", "AdMobInterstitialId_Medium", "AdMobInterstitialId_Low", "allowInterstitialNetworkFallback", "interstitialCooldown", "interstitialShowingDelay" },
        new[] { "Rewarded", "showAdNotAvailablePopup", "adNotAvailablePopup", "isUsingRewardedAd", "rewardedSource", "MaxRewardedId", "AdMobRewardedId", "AdMobRewardedId_Medium", "AdMobRewardedId_Low", "allowRewardedNetworkFallback", "rewardCloseGraceSeconds" },
        new[] { "App open", "isUsingAppOpenAd", "appOpenSource", "MaxAppOpenId", "AdMobAppOpenId", "AdMobAppOpenId_Medium", "AdMobAppOpenId_Low", "AppOpenStrategy", "delayBetweenAppopen", "minimumBackgroundSeconds", "appOpenInitialDelaySeconds", "fullscreenResumeSuppressionSeconds", "appOpenCacheHours" },
        new[] { "Recovery", "retryBaseSeconds", "retryMaximumSeconds", "retryJitter", "loadTimeoutSeconds", "showStartTimeoutSeconds", "fullscreenWatchdogSeconds" },
        new[] { "Logging and analytics", "isTestLog", "enableFirebase", "enableAppsFlyer", "appsFlyerDebugRevenue" }
    };
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var logo = AdsCallerAssets.Load<Texture2D>("Assets/AdsCaller/Editor/Branding/AdsCaller.png");
        if (logo != null) GUILayout.Label(logo, GUILayout.Height(70), GUILayout.MaxWidth(300));
        EditorGUILayout.HelpBox("Android configuration. Runtime uses a snapshot; saved IDs are preserved when Google test ads are enabled. Shared routing and pacing are configured on AdsMediator.", MessageType.Info);
        AdsCallerSdkStatus.Draw(serializedObject);
        foreach (var section in Sections)
        {
            string key = "AdsCaller.Android.Inspector." + section[0];
            bool open = SessionState.GetBool(key, section[0] == "SDK and testing");
            open = EditorGUILayout.Foldout(open, section[0], true, EditorStyles.foldoutHeader); SessionState.SetBool(key, open);
            if (!open) continue;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            for (int i = 1; i < section.Length; i++)
            {
                string name = section[i]; var property = serializedObject.FindProperty(name);
                if (property == null) continue;
                if ((name.EndsWith("_Medium") || name.EndsWith("_Low")) && serializedObject.FindProperty("adMobStrategy").enumValueIndex == 0) continue;
                if (name == "AppOpenStrategy") property.intValue = EditorGUILayout.Popup("Initial app-open policy", property.intValue, new[] { "Returning users", "All users", "Resume only" });
                else EditorGUILayout.PropertyField(property, true);
            }
        }
        if (serializedObject.ApplyModifiedProperties())
            foreach (Object obj in targets) AdsAndroidEditorIntegration.SyncSdkSettings((AdsCallerConfig)obj);
        if (!serializedObject.isEditingMultipleObjects)
            foreach (string issue in ((AdsCallerConfig)target).ValidateConfiguration()) EditorGUILayout.HelpBox(issue, MessageType.Warning);
        if (GUILayout.Button("Sync SDK settings")) AdsAndroidEditorIntegration.SyncSdkSettings((AdsCallerConfig)target);
    }
}

[CustomEditor(typeof(AdsCaller))]
public class AdsCallerEditor : Editor
{
    private Editor configEditor;
    public override void OnInspectorGUI()
    {
        serializedObject.Update(); EditorGUILayout.PropertyField(serializedObject.FindProperty("config")); serializedObject.ApplyModifiedProperties();
        var caller = (AdsCaller)target;
        if (caller.config == null)
        {
            EditorGUILayout.HelpBox("Assign an AdsCallerConfig asset. The provider stays unavailable without one.", MessageType.Warning);
            AdsCallerSdkStatus.Draw(null);
        }
        else
        {
            if (GUILayout.Button("Select configuration")) Selection.activeObject = caller.config;
            CreateCachedEditor(caller.config, typeof(AdsCallerConfigEditor), ref configEditor);
            configEditor.OnInspectorGUI();
        }
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("Log runtime diagnostics")) caller.LogDiagnostics();
            if (GUILayout.Button("Open MAX mediation debugger")) caller.ShowDebugMediationManager();
        }
    }
    private void OnDisable() { if (configEditor != null) DestroyImmediate(configEditor); }
}
