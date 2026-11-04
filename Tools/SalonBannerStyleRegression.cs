using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SalonBannerStyleRegression
{
    private const string Pending = "SalonBannerStyleRegression.Pending";
    private static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    private static readonly List<string> passed = new List<string>();
    private static double started;
    private static string output;
    private static AdsConfiguration config;
    private static SalonBannerAd ad;
    private static Sprite first, second, third;

    static SalonBannerStyleRegression()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            output = Path.GetFullPath("Validation/BannerStyles");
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

    public static void RunVisuals()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string folder = Path.GetFullPath("Validation/BannerStyles/Previews");
        Directory.CreateDirectory(folder);
        var configuration = ScriptableObject.CreateInstance<AdsConfiguration>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AdsCaller/SalonAds/Prefabs/AdBodies/Banner.prefab");
        var camera = new GameObject("PreviewCamera").AddComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.12f, .14f, .18f);
        foreach (Vector2 dimensions in new[] { new Vector2(1080, 1920), new Vector2(1920, 1080) })
        foreach (AdsConfiguration.BannerStyle style in Enum.GetValues(typeof(AdsConfiguration.BannerStyle)))
        {
            var go = Object.Instantiate(prefab);
            var banner = go.GetComponent<SalonBannerAd>();
            go.GetComponent<CanvasScaler>().enabled = false;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)go.transform;
            root.localScale = Vector3.one;
            root.sizeDelta = dimensions;
            root.position = Vector3.zero;
            root.pivot = Vector2.one * .5f;
            configuration.bannerStyle = style;
            banner.Configure(configuration);
            banner.closeButton.gameObject.SetActive(true);
            Require(banner.bannerImage.sprite != null, "Preview artwork exists");
            Canvas.ForceUpdateCanvases();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographicSize = dimensions.y / 2;
            var target = new RenderTexture((int)dimensions.x, (int)dimensions.y, 24);
            camera.targetTexture = target;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(folder, dimensions.x + "x" + dimensions.y + "-" + style + ".png"), pixels.EncodeToPNG());
            RenderTexture.active = previous;
            camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(target); Object.DestroyImmediate(pixels); Object.DestroyImmediate(go);
        }
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(configuration);
        Debug.Log("BANNER_VISUALS_PASSED");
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
        else Debug.Log("BANNER_STYLE_REGRESSION_PASSED: " + passed.Count);
        EditorApplication.Exit(error == null ? 0 : 1);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        passed.Add(message);
    }

    private static bool Near(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < 0.1f;

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static void Show(Sprite sprite)
    {
#if UNITY_2023_1_OR_NEWER
        _ = ad.UpdateBannerVisualsAsync(sprite);
#else
        ad.UpdateBannerVisuals(sprite);
#endif
    }

    private static void Settled(Sprite expected, string label)
    {
        Require(ad.bannerImage.sprite == expected, label + ": latest sprite");
        Require(Near(ad.bannerImage.rectTransform.anchoredPosition, Vector2.zero), label + ": resting position");
        Require(ad.bannerImage.transform.parent.childCount == 1, label + ": no orphan reel");
    }

    private static IEnumerator CheckAll()
    {
        config = ScriptableObject.CreateInstance<AdsConfiguration>();
        Require(config.bannerStyle == AdsConfiguration.BannerStyle.Standard, "New configs retain standard size");
        Require(!config.showBannerCloseButton, "New configs hide the close button by default");
        var saved = AssetDatabase.LoadAssetAtPath<AdsConfiguration>("Assets/AdsCaller/SalonAds/AdsConfiguration.asset");
        Require(saved != null && saved.bannerStyle == AdsConfiguration.BannerStyle.Standard, "Existing serialized config retains standard size");
        Require(!saved.showBannerCloseButton, "Existing config keeps close button hidden");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AdsCaller/SalonAds/Prefabs/AdBodies/Banner.prefab");
        var go = Object.Instantiate(prefab);
        ad = go.GetComponent<SalonBannerAd>();
        go.GetComponent<CanvasScaler>().enabled = false;
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var canvasRect = (RectTransform)go.transform;
        canvasRect.localScale = Vector3.one;
        canvasRect.sizeDelta = new Vector2(1080, 1920);
        ad.Configure(config);
        first = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
        second = Sprite.Create(Texture2D.blackTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
        third = Sprite.Create(Texture2D.grayTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
        yield return null;

        int closes = 0;
        bool hiddenAtNotification = false;
        Action onClosed = () => { closes++; hiddenAtNotification = !ad.gameObject.activeSelf; };
        ad.OnCloseButtonClicked += onClosed;
        Require(!ad.closeButton.gameObject.activeSelf, "Configuration hides the close button");
        ad.closeButton.onClick.Invoke();
        Require(closes == 0 && ad.gameObject.activeSelf, "Hidden close button cannot close or announce");
        config.showBannerCloseButton = true;
        yield return null;
        yield return null;
        Require(ad.closeButton.gameObject.activeInHierarchy, "Runtime config enables close button");
        Show(first);
        yield return Wait(.07f);
        ad.closeButton.onClick.Invoke();
        Require(closes == 1 && hiddenAtNotification, "Close announces exactly once after hiding banner");
        ad.closeButton.onClick.Invoke();
        Require(closes == 1, "Repeated close on hidden banner does not announce again");
        yield return Wait(.6f);
        Settled(first, "Close during reel transition");
        ad.gameObject.SetActive(true);
        yield return null;
        ad.gameObject.SetActive(false);
        Require(closes == 1, "Programmatic hide does not announce a close-button click");
        ad.gameObject.SetActive(true);
        config.showBannerCloseButton = false;
        ad.closeButton.onClick.Invoke();
        Require(closes == 1 && ad.gameObject.activeSelf, "Disabled config rejects click before layout refresh");
        yield return null;
        yield return null;
        Require(!ad.closeButton.gameObject.activeSelf, "Runtime config disables close button");
        config.showBannerCloseButton = true;
        yield return null;
        yield return null;
        ad.closeButton.onClick.Invoke();
        Require(closes == 2, "Reused banner retains one close listener");
        ad.gameObject.SetActive(true);
        yield return null;
        ad.OnCloseButtonClicked -= onClosed;
        ad.closeButton.onClick.Invoke();
        Require(closes == 2 && !ad.gameObject.activeSelf, "Close event supports unsubscribing");
        ad.gameObject.SetActive(true);
        config.showBannerCloseButton = false;
        yield return null;

        foreach (Vector2 canvasSize in new[] { new Vector2(1080, 1920), new Vector2(1920, 1080), new Vector2(640, 360) })
        {
            canvasRect.sizeDelta = canvasSize;
            foreach (AdsConfiguration.BannerStyle style in Enum.GetValues(typeof(AdsConfiguration.BannerStyle)))
            {
                config.bannerStyle = style;
                yield return null;
                yield return null;
                Vector2 expected = style == AdsConfiguration.BannerStyle.Adaptive ? new Vector2(canvasSize.x, canvasSize.x * 193f / 1283f) :
                    style == AdsConfiguration.BannerStyle.FullWidth ? new Vector2(canvasSize.x, 193) :
                    style == AdsConfiguration.BannerStyle.Small ? new Vector2(960, 150) : new Vector2(1283, 193);
                expected *= Mathf.Min(1, Mathf.Min(canvasSize.x / expected.x, canvasSize.y / expected.y));
                Require(Near(ad.snapContainer.rect.size, expected), canvasSize + " " + style + ": window dimensions");
                Require(Near(ad.bannerImage.rectTransform.rect.size, expected), style + ": image matches mask");
                Require(Near(((RectTransform)ad.bannerImage.transform.parent).rect.size, expected), style + ": container matches mask");
                Require(ad.snapContainer.GetComponent<RectMask2D>() != null, style + ": mask preserved");
                Require(ad.bannerButton.interactable && ad.bannerImage.raycastTarget, style + ": banner clickable");
                Require(ad.closeButton.transform.parent == ad.snapContainer, style + ": close follows window");
                var closeRect = (RectTransform)ad.closeButton.transform;
                Require(Near(closeRect.anchorMax, Vector2.one) && closeRect.rect.width > 0, style + ": close at top right");
                Show(second);
                yield return Wait(.65f);
                Settled(second, style + " " + canvasSize + " transition");
            }
        }

        foreach (float x in new[] { 0f, .5f, 1f })
        foreach (float y in new[] { 0f, .5f, 1f })
        {
            var anchor = new Vector2(x, y);
            ad.snapContainer.anchorMin = ad.snapContainer.anchorMax = ad.snapContainer.pivot = anchor;
            ad.snapContainer.anchoredPosition = Vector2.zero;
            ad.Configure(config);
            Require(ad.snapContainer.anchorMin == anchor && ad.snapContainer.pivot == anchor && ad.snapContainer.anchoredPosition == Vector2.zero,
                "Preserve placement " + anchor);
        }

        Time.timeScale = 0;
        Show(first);
        yield return Wait(.7f);
        Settled(first, "Paused game transition");
        ad.gameObject.SetActive(false);
        Require(Time.timeScale == 0, "Hiding banner preserves game pause");
        ad.gameObject.SetActive(true);
        Time.timeScale = 1;

        for (int i = 0; i < 5; i++)
        {
            Show(first);
            yield return Wait(.07f);
            Show(second);
            yield return Wait(.07f);
            Show(third);
            yield return Wait(.65f);
            Settled(third, "Overlapping updates " + i);

            Show(second);
            yield return Wait(.07f);
            ad.gameObject.SetActive(false);
            yield return null;
            ad.gameObject.SetActive(true);
            yield return Wait(.6f);
            Settled(second, "Hide/show interruption " + i);

            Show(first);
            yield return Wait(.07f);
            config.bannerStyle = i % 2 == 0 ? AdsConfiguration.BannerStyle.Adaptive : AdsConfiguration.BannerStyle.Small;
            canvasRect.sizeDelta = i % 2 == 0 ? new Vector2(1920, 1080) : new Vector2(1080, 1920);
            yield return Wait(.6f);
            Settled(first, "Resize/style interruption " + i);
        }

        Show(second);
        yield return Wait(.07f);
        Object.Destroy(go);
        yield return Wait(.7f);
        Require(true, "Destroy during async transition completed");
        Object.Destroy(config);
        Object.Destroy(first); Object.Destroy(second); Object.Destroy(third);
    }
}
