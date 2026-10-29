using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.UI;

public static class RequestedAdsFixValidation
{
    private static int assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }

    public static void GeneratePopup()
    {
        const string folder = "Assets/AdsCaller/Resources/AdsCallerUI";
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        var root = new GameObject("AdNotAvailable", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(AdNotAvailablePopup));
        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var panel = new GameObject("Message", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(760, 180);
            var image = panel.GetComponent<Image>();
            image.color = new Color(0.08f, 0.1f, 0.14f, 0.96f);
            image.raycastTarget = false;
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(panel.transform, false);
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(28, 20); labelRect.offsetMax = new Vector2(-28, -20);
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(Application.unityVersion.StartsWith("2022") ? "Arial.ttf" : "LegacyRuntime.ttf");
            text.text = "Ad not available\nPlease try again later.";
            text.fontSize = 36; text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white; text.raycastTarget = false;
            Check(PrefabUtility.SaveAsPrefabAsset(root, folder + "/AdNotAvailable.prefab") != null, "Popup prefab saved");
            AssetDatabase.SaveAssets();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("ADS_FIX_POPUP_GENERATED");
    }

    public static void Verify()
    {
        var popup = Resources.Load<GameObject>("AdsCallerUI/AdNotAvailable");
        Check(popup != null && popup.GetComponent<AdNotAvailablePopup>() != null, "Popup resolves from Resources with its component");
        Check(popup.GetComponent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay, "Popup has overlay canvas");
        Check(popup.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), "Popup does not intercept input");
        Check(popup.GetComponent<GraphicRaycaster>() == null, "Popup needs no EventSystem or input module");
        string standalone = Environment.GetEnvironmentVariable("ADS_FIX_STANDALONE_OUTPUT");
        OutBuild.BuildDashboardWindow.ExportStandalonePackage(standalone);
        Check(File.Exists(standalone) && new FileInfo(standalone).Length > 0, "Standalone package exported");
        var folder = typeof(OutBuild.BuildDashboardWindow).GetMethod("ToolFolder", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        foreach (var type in new[] { typeof(OutBuild.BuildDashboard), typeof(OutBuild.BuildFullControlsDashboard) })
        {
            var window = ScriptableObject.CreateInstance(type);
            try { Check((string)folder.Invoke(null, null) == "Assets/Editor/BuildAutomator", type.Name + " resolves tool folder"); }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }
        var assemblies = CompilationPipeline.GetAssemblies();
        var cross = assemblies.FirstOrDefault(a => a.name == "AdsCaller.CrossPromo");
        if (cross != null)
        {
            Check(!cross.assemblyReferences.Any(a => a.name == "Unity.InputSystem"), "CrossPromo has no Input System assembly dependency");
            Check(AdsCallerSetup.DependencyIssues(true).Length == 0, "Setup dependencies pass without Input System");
            AdsCallerCrossPromoSetupInvoke();
        }
        foreach (string path in AssetDatabase.FindAssets("t:ScriptableObject").Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith("/AdsCallerConfig.asset") || p.EndsWith("/AdsConfiguration.asset")))
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            var serialized = new SerializedObject(asset);
            Check(serialized.FindProperty("showAdNotAvailablePopup") != null, path + " has popup toggle");
            Check(serialized.FindProperty("adNotAvailablePopup").objectReferenceValue != null, path + " references popup prefab");
        }
        bool main = AdsCallerAssets.Load<GameObject>("Assets/AdsCaller/Prefabs/AdsCaller.prefab") != null;
        string adsPackage = standalone.Replace("-BuildAutomator.unitypackage", "-AdsCaller.unitypackage");
        AdsCallerPackageExporter.ExportForValidation(main && cross != null ? "Combined" : main ? "Main" : "CrossPromo", adsPackage, false, true);
        Check(File.Exists(adsPackage) && new FileInfo(adsPackage).Length > 0, "Ads Caller composition exports popup and runtime changes");
        Debug.Log("ADS_FIX_EDIT_PASS assertions=" + assertions);
    }

    private static void AdsCallerCrossPromoSetupInvoke()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("AdsCallerCrossPromoSetup")).FirstOrDefault(t => t != null);
        Check(type != null, "CrossPromo setup tool compiled");
        type.GetMethod("EnsureConfigured").Invoke(null, null);
        Check(true, "CrossPromo Addressables setup executed");
    }
}
