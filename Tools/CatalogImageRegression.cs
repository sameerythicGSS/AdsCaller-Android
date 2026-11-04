using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

// Run only in an isolated fixture with the companion local HTTP server.
public static class CatalogImageRegression
{
    static readonly Stack<IEnumerator> Work = new Stack<IEnumerator>();
    static AsyncOperation pending;
    static double deadline;
    static CatalogLoader loader;
    static string game;
    const string Host = "http://127.0.0.1:18749";

    public static void Run()
    {
        game = "CatalogRegression_" + Guid.NewGuid().ToString("N");
        var go = new GameObject(game);
        go.SetActive(false); // Do not run the production Awake/startup or touch scene state.
        loader = go.AddComponent<CatalogLoader>();
        loader.localCatalog = ScriptableObject.CreateInstance<GameCatalog>();
        deadline = EditorApplication.timeSinceStartup + 100;
        Work.Push(Checks());
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Regression timed out");
            if (pending != null && !pending.isDone) return;
            pending = null;
            if (Work.Count == 0)
            {
                EditorApplication.update -= Tick;
                CurrentVersionDelivery.Run();
                Debug.Log("CATALOG_IMAGE_REGRESSION_PASS");
                EditorApplication.Exit(0);
                return;
            }
            var top = Work.Peek();
            if (!top.MoveNext()) { Work.Pop(); return; }
            if (top.Current is IEnumerator nested) Work.Push(nested);
            else if (top.Current is AsyncOperation operation) pending = operation;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(1);
        }
    }

    static IEnumerator Images(string urls, List<Sprite> images, string form)
    {
#if UNITY_6000_0_OR_NEWER
        var method = typeof(CatalogLoader).GetMethod("LoadImagesAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        Task task = Consume((Awaitable)method.Invoke(loader, new object[] { urls, images, game, form }));
        while (!task.IsCompleted) yield return null;
        task.GetAwaiter().GetResult();
#else
        var method = typeof(CatalogLoader).GetMethod("LoadImagesRoutine", BindingFlags.Instance | BindingFlags.NonPublic);
        yield return (IEnumerator)method.Invoke(loader, new object[] { urls, images, game, form });
#endif
    }
#if UNITY_6000_0_OR_NEWER
    static async Task Consume(Awaitable work) { await work; }
#endif
    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("CATALOG_CHECK_PASS " + message);
    }

    static IEnumerator Checks()
    {
        var images = new List<Sprite>();
        double start = EditorApplication.timeSinceStartup;
        yield return Images(Host + "/stall.png," + Host + "/missing.png," + Host + "/invalid.png," + Host + "/ok.png", images, "Mixed");
        double elapsed = EditorApplication.timeSinceStartup - start;
        Require(images.Count == 1, "stall/404/HTML failures do not block the next valid image");
        Require(elapsed >= 12 && elapsed < 25, "stalled request is bounded by the 15 second timeout");

        images.Clear();
        yield return Images(Host + "/ok.png", images, "Cache");
        Require(images.Count == 1, "valid image downloads and is cached");
        images.Clear();
        yield return Images(Host + "/ok.png?fail=1", images, "Cache");
        Require(images.Count == 1, "valid cached image is reused without requesting failing network URL");
        string cache = Path.Combine(Application.persistentDataPath, "AdCache", game, "Cache", "ok_0.png");
        File.WriteAllText(cache, "corrupt image");
        images.Clear();
        yield return Images(Host + "/ok.png", images, "Cache");
        Require(images.Count == 1 && File.ReadAllBytes(cache)[0] == 137, "corrupt cache falls through to successful redownload");

        images.Clear();
        yield return Images("http://[invalid," + Host + "/ok.png", images, "Malformed");
        Require(images.Count == 1, "malformed URL does not abort remaining images");
        images.Clear();
        yield return Images(Host + "/missing.png," + Host + "/invalid.png", images, "AllFailed");
        Require(images.Count == 0, "all failed images finish without throwing");

        // Run the real catalog pipeline, including its apply step, with a failed and valid image.
#if UNITY_6000_0_OR_NEWER
        loader.sheet1CrossPromoURL = Host + "/mapping?package=" + Uri.EscapeDataString(Application.identifier);
        loader.sheet2GameDataURL = Host + "/games";
        var method = typeof(CatalogLoader).GetMethod("LoadCatalogAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        Task task = Consume((Awaitable)method.Invoke(loader, null));
        while (!task.IsCompleted) yield return null;
        task.GetAwaiter().GetResult();
        Require(loader.runtimeCatalog.Count == 1 && loader.runtimeCatalog[0].gameBannerImages.Count == 1,
            "remote catalog is applied despite failed remote image");
#endif
        UnityEngine.Object.DestroyImmediate(loader.localCatalog);
        UnityEngine.Object.DestroyImmediate(loader.gameObject);
    }
}
