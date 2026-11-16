using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SalonCatalogRecoveryRegression
{
    const string Pending = "SalonCatalogRecoveryRegression.Pending";
    const string Host = "http://127.0.0.1:18759";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    static readonly List<string> passed = new List<string>();
    static double started;
    static CatalogLoader loader;
    static string id;

    static SalonCatalogRecoveryRegression()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            started = EditorApplication.timeSinceStartup;
            steps.Push(Checks());
            EditorApplication.update += Tick;
        };
    }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 230) throw new Exception("Timed out");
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
        catch (Exception e) { Finish(e); }
    }
    static void Finish(Exception e)
    {
        EditorApplication.update -= Tick;
        Time.timeScale = 1;
        Directory.CreateDirectory("Validation/CatalogRecovery");
        File.WriteAllText("Validation/CatalogRecovery/results.txt", string.Join("\n", passed) + (e == null ? "\nPASS" : "\nFAIL: " + e));
        if (e != null) Debug.LogException(e);
        else Debug.Log("CATALOG_RECOVERY_REGRESSION_PASSED: " + passed.Count);
        EditorApplication.Exit(e == null ? 0 : 1);
    }
    static JObject Control(string mode = null)
    {
        using (var client = new WebClient())
            return JObject.Parse(client.DownloadString(Host + "/control" + (mode == null ? "" : "?mode=" + mode)));
    }
    static int Count(string path) => (int?)Control()["counts"][path] ?? 0;
    static void Require(bool value, string label)
    {
        if (!value) throw new Exception(label);
        passed.Add(label);
    }
    static object Get(string field) => typeof(CatalogLoader).GetField(field, Private).GetValue(loader);
    static void Set(string field, object value) => typeof(CatalogLoader).GetField(field, Private).SetValue(loader, value);
    static void Call(string method, params object[] args) => typeof(CatalogLoader).GetMethod(method, Private).Invoke(loader, args);
    static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }
    static IEnumerator Finished()
    {
        float end = Time.realtimeSinceStartup + 12;
        while ((bool)Get("remoteLoadInProgress") && Time.realtimeSinceStartup < end) yield return null;
        Require(!(bool)Get("remoteLoadInProgress"), "remote attempt finishes without hanging");
    }
    static void Create(bool urls = true)
    {
        id = Guid.NewGuid().ToString("N");
        var go = new GameObject("CatalogRecovery_" + id);
        go.SetActive(false);
        loader = go.AddComponent<CatalogLoader>();
        loader.localCatalog = ScriptableObject.CreateInstance<GameCatalog>();
        loader.localCatalog.gameEntries.Add(new GameAdEntry { gameName = "Local fallback", gamePackageName = "test.local" });
        loader.sheet1CrossPromoURL = urls ? Host + "/mapping?package=" + Uri.EscapeDataString(Application.identifier) : "";
        loader.sheet2GameDataURL = urls ? Host + "/games?id=" + id : "";
        go.SetActive(true);
    }
    static IEnumerator DestroyLoader()
    {
        var catalog = loader.localCatalog;
        Object.Destroy(loader.gameObject);
        Object.Destroy(catalog);
        yield return null;
        Require(CatalogLoader.Instance == null, "destroy clears the loader singleton");
    }
    static void Reconnect()
    {
        Set("lastReachability", NetworkReachability.NotReachable);
        Call("CheckRemoteRecovery", NetworkReachability.ReachableViaLocalAreaNetwork, Time.realtimeSinceStartup);
    }
    static IEnumerator Checks()
    {
        if (Environment.GetEnvironmentVariable("CATALOG_NESTED_ONLY") == "1")
        {
            Control("success");
            typeof(CatalogLoader).GetField("ValidationNestedFailure").SetValue(null, 1);
            Create();
            yield return Finished();
            Require(loader.IsRemoteLoadComplete && loader.runtimeCatalog[0].gameName == "Local fallback",
                "nested coroutine exception releases loading state and preserves fallback");
            Reconnect();
            yield return Finished();
            Require((bool)Get("remoteCatalogApplied"), "nested coroutine exception can recover on a later attempt");
            yield return DestroyLoader();
            yield break;
        }
        Control("disconnect");
        Create();
        Require(loader.IsCatalogReady && loader.runtimeCatalog[0].gameName == "Local fallback", "local fallback is ready immediately at offline startup");
        yield return Finished();
        Require(loader.IsRemoteLoadComplete && loader.runtimeCatalog[0].gameName == "Local fallback", "failed first attempt preserves fallback and completion contract");
        float due = (float)Get("nextRemoteRetry");
        Require(due > Time.realtimeSinceStartup && due <= Time.realtimeSinceStartup + 2.1f, "first failed attempt schedules bounded retry");
        Set("nextRemoteRetry", 0f);
        Set("lastReachability", NetworkReachability.NotReachable);
        Call("CheckRemoteRecovery", NetworkReachability.NotReachable, Time.realtimeSinceStartup);
        Require(!(bool)Get("remoteLoadInProgress"), "known offline state does not launch another remote attempt");
        Set("nextRemoteRetry", due);
        // Hold a genuine one minute outage without automatic editor reachability overriding it.
        loader.enabled = false;
        int initial = Count("/mapping");
        yield return Wait(60);
        Require(Count("/mapping") == initial && loader.runtimeCatalog[0].gameName == "Local fallback", "one minute outage keeps the local catalog usable");
        Control("success");
        Time.timeScale = 0;
        Set("nextRemoteRetry", Time.realtimeSinceStartup + 100);
        bool gated = Environment.GetEnvironmentVariable("CATALOG_CLEANUP_GATE") == "1";
        ManualResetEventSlim cleanupEntered = null, cleanupRelease = null;
        if (gated)
        {
            cleanupEntered = (ManualResetEventSlim)typeof(CatalogLoader).GetField("ValidationCleanupEntered").GetValue(null);
            cleanupRelease = (ManualResetEventSlim)typeof(CatalogLoader).GetField("ValidationCleanupRelease").GetValue(null);
            cleanupEntered.Reset(); cleanupRelease.Reset();
        }
        loader.enabled = true;
        Reconnect();
        Require((bool)Get("remoteLoadInProgress"), "reconnection immediately starts a request despite an existing backoff");
        if (gated)
        {
            float deadline = Time.realtimeSinceStartup + 8;
            while (!cleanupEntered.IsSet && Time.realtimeSinceStartup < deadline) yield return null;
            try
            {
                Require(cleanupEntered.IsSet, "remote load reaches worker cleanup while Unity keeps ticking");
                Require(loader.runtimeCatalog[0].gameName == "Local fallback" && !(bool)Get("remoteCatalogApplied"), "pending cleanup does not publish a partially applied catalog");
            }
            finally { cleanupRelease.Set(); }
        }
        yield return Finished();
        Require(loader.runtimeCatalog.Count == 1 && loader.runtimeCatalog[0].gamePackageName == "test.remote", "remote catalog replaces fallback after delayed reconnection");
        Require(loader.runtimeCatalog[0].gameBannerImages.Count == 1, "failed image does not block valid image or remote catalog application");
        Require(loader.IsCatalogReady && loader.IsRemoteLoadComplete, "readiness contracts survive the retry");
        Require((float)Get("nextRemoteRetry") > 0, "recovery uses realtime while gameplay is paused");
        int successCount = Count("/mapping");
        for (int i = 0; i < 10; i++) { Reconnect(); Call("OnApplicationFocus", true); Call("OnApplicationPause", false); }
        yield return Wait(.3f);
        Require(Count("/mapping") == successCount, "successful catalog is not reloaded by repeated connectivity or resume events");
        Time.timeScale = 1;
        yield return DestroyLoader();

        Control("slow");
        Create();
        int before = Count("/mapping");
        for (int i = 0; i < 20; i++) { Call("BeginRemoteLoad"); Reconnect(); }
        yield return Finished();
        Require(Count("/mapping") <= before + 1, "overlapping load and reconnection requests coalesce into one attempt");
        yield return DestroyLoader();

        // Service recovers without a reachability transition (Wi-Fi/captive portal case).
        Control("fail");
        Create();
        yield return Finished();
        Control("success");
        float end = Time.realtimeSinceStartup + 6;
        while (!(bool)Get("remoteCatalogApplied") && Time.realtimeSinceStartup < end) yield return null;
        Require((bool)Get("remoteCatalogApplied"), "periodic retry recovers while OS reachability remains online");
        yield return DestroyLoader();

        Control("fail");
        Create();
        yield return Finished();
        foreach (float expected in new[] { 4f, 8f, 16f, 30f, 30f })
        {
            Call("BeginRemoteLoad");
            yield return Finished();
            float delay = (float)Get("nextRemoteRetry") - Time.realtimeSinceStartup;
            Require(delay > expected - .5f && delay <= expected + .1f, "repeated failures back off to " + expected + " seconds");
        }
        Control("success");
        Call("OnApplicationPause", false);
        Call("OnApplicationFocus", true);
        end = Time.realtimeSinceStartup + 6;
        while (!(bool)Get("remoteCatalogApplied") && Time.realtimeSinceStartup < end) yield return null;
        Require((bool)Get("remoteCatalogApplied"), "resume checks connectivity without waiting for the old backoff");
        yield return DestroyLoader();

        foreach (string mode in new[] { "malformed", "null", "unmapped" })
        {
            Control(mode);
            Create();
            yield return Finished();
            Require(loader.runtimeCatalog[0].gameName == "Local fallback", mode + " response retains local catalog");
            Control("success");
            Reconnect();
            yield return Finished();
            Require((bool)Get("remoteCatalogApplied"), mode + " response can recover on a later valid response");
            yield return DestroyLoader();
        }

        Control("slow");
        Create();
        var abandoned = loader;
        yield return DestroyLoader();
        yield return Wait(2.2f);
        Require(!(bool)typeof(CatalogLoader).GetField("remoteCatalogApplied", Private).GetValue(abandoned), "destroyed loader cannot apply an in-flight catalog");

        Control("slowimages");
        int imagesBefore = Count("/missing.png");
        int validBefore = Count("/ok.png");
        Create();
        // This phase crosses both sheet requests before reaching the image.
        // Use Finished()'s 12-second budget when native game builds compete for CPU.
        end = Time.realtimeSinceStartup + 12;
        while (Count("/missing.png") == imagesBefore && Time.realtimeSinceStartup < end) yield return null;
        Require(Count("/missing.png") > imagesBefore, "destruction case reaches an in-flight image download");
        yield return DestroyLoader();
        yield return Wait(2.2f);
        Require(Count("/ok.png") == validBefore, "destroyed loader starts no further image downloads");

        if (gated)
        {
            Control("success");
            var writeEntered = (ManualResetEventSlim)typeof(CatalogLoader).GetField("ValidationWriteEntered").GetValue(null);
            var writeRelease = (ManualResetEventSlim)typeof(CatalogLoader).GetField("ValidationWriteRelease").GetValue(null);
            writeEntered.Reset(); writeRelease.Reset();
            var existing = new HashSet<int>(Resources.FindObjectsOfTypeAll<Texture2D>().Select(t => t.GetInstanceID()));
            Texture2D[] pendingTextures = null;
            try
            {
                Create();
                float deadline = Time.realtimeSinceStartup + 12;
                while (!writeEntered.IsSet && Time.realtimeSinceStartup < deadline) yield return null;
                Require(writeEntered.IsSet, "destruction test reaches pending background cache write");
                pendingTextures = Resources.FindObjectsOfTypeAll<Texture2D>().Where(t => !existing.Contains(t.GetInstanceID()) && t.width == 2 && t.height == 2).ToArray();
                Require(pendingTextures.Length > 0, "pending cache write owns a decoded unpublished texture");
                yield return DestroyLoader();
            }
            finally { writeRelease.Set(); }
            yield return Wait(.3f);
            Require(pendingTextures.All(t => t == null), "destroying loader during cache write releases unpublished textures");
        }

        Control("slow");
        Create();
        loader.gameObject.SetActive(false);
        yield return Wait(.2f);
        Control("success");
        loader.gameObject.SetActive(true);
        yield return Finished();
        // Coroutine loader restarts on Update after reactivation.
        yield return Wait(.2f);
        yield return Finished();
        Require((bool)Get("remoteCatalogApplied"), "deactivation and reactivation do not strand recovery");
        yield return DestroyLoader();

        if (gated)
        {
            Control("success");
            typeof(CatalogLoader).GetField("ValidationCleanupFailure").SetValue(null, 1);
            Create();
            yield return Finished();
            Require((bool)Get("remoteCatalogApplied") && loader.runtimeCatalog[0].gameBannerImages.Count == 1,
                "cleanup I/O failure still publishes usable catalog and completes remote flow");
            yield return DestroyLoader();

            cleanupEntered.Reset(); cleanupRelease.Reset();
            Create();
            float deadline = Time.realtimeSinceStartup + 12;
            while (!cleanupEntered.IsSet && Time.realtimeSinceStartup < deadline) yield return null;
            try
            {
                Require(cleanupEntered.IsSet, "deactivation test reaches pending worker cleanup");
                loader.gameObject.SetActive(false);
                yield return Wait(.2f);
            }
            finally { cleanupRelease.Set(); }
            yield return Wait(.3f);
            loader.gameObject.SetActive(true);
            yield return Wait(.2f);
            yield return Finished();
            Require((bool)Get("remoteCatalogApplied"), "reactivation during threaded cleanup cannot strand remote flow");
            yield return DestroyLoader();

            cleanupEntered.Reset(); cleanupRelease.Reset();
            Create();
            deadline = Time.realtimeSinceStartup + 12;
            while (!cleanupEntered.IsSet && Time.realtimeSinceStartup < deadline) yield return null;
            var destroyedDuringCleanup = loader;
            try
            {
                Require(cleanupEntered.IsSet, "destruction test reaches pending worker cleanup");
                yield return DestroyLoader();
            }
            finally { cleanupRelease.Set(); }
            yield return Wait(.3f);
            Require(!(bool)typeof(CatalogLoader).GetField("remoteCatalogApplied", Private).GetValue(destroyedDuringCleanup),
                "destroyed loader never publishes after worker cleanup cancellation");
        }

        Control("timeout");
        Create();
        float timeoutEnd = Time.realtimeSinceStartup + 40;
        int timeoutFrames = 0;
        while ((bool)Get("remoteLoadInProgress") && Time.realtimeSinceStartup < timeoutEnd)
        { timeoutFrames++; yield return null; }
        Require(!(bool)Get("remoteLoadInProgress") && loader.IsRemoteLoadComplete,
            "nonresponding mapping server reaches request timeout and releases remote flow");
        Require(timeoutFrames > 30 && loader.IsCatalogReady && loader.runtimeCatalog[0].gameName == "Local fallback",
            "local fallback and Unity frames remain available throughout network timeout");
        Control("success");
        Reconnect();
        yield return Finished();
        Require((bool)Get("remoteCatalogApplied"), "request timeout can recover on next successful attempt");
        yield return DestroyLoader();

        int blankCount = Count("/mapping");
        Create(false);
        yield return Wait(.2f);
        Require(loader.IsCatalogReady && loader.IsRemoteLoadComplete && Count("/mapping") == blankCount, "catalog-free configuration makes no remote requests");
        yield return DestroyLoader();
    }
}
