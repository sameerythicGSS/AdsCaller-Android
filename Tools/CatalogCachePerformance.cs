using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Disposable fixture only. Exercises the actual private image loader and cache.
public static class CatalogCachePerformance
{
    static readonly Stack<IEnumerator> work = new Stack<IEnumerator>();
    static AsyncOperation pending;
    static CatalogLoader loader;
    static string game;
    static readonly List<Sprite> sprites = new List<Sprite>();
    static double last, peak, started;
    static string phase;
    static readonly List<string> report = new List<string>();
    public static void Run()
    {
        game = "CachePerf_" + Guid.NewGuid().ToString("N");
        var go = new GameObject(game); go.SetActive(false);
        loader = go.AddComponent<CatalogLoader>();
        loader.localCatalog = ScriptableObject.CreateInstance<GameCatalog>();
        started = EditorApplication.timeSinceStartup;
        work.Push(Checks());
        EditorApplication.update += Tick;
    }
    static void Tick()
    {
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (last > 0) peak = Math.Max(peak, now - last);
            last = now;
            if (now - started > 120) throw new Exception("Timeout");
            if (pending != null && !pending.isDone) return;
            pending = null;
            if (work.Count == 0) { Finish(null); return; }
            var top = work.Peek();
            if (!top.MoveNext()) { work.Pop(); return; }
            if (top.Current is IEnumerator nested) work.Push(nested);
            else if (top.Current is AsyncOperation operation) pending = operation;
        }
        catch (Exception e) { Finish(e); }
    }
    static void Finish(Exception error)
    {
        EditorApplication.update -= Tick;
        if (error != null) Debug.LogException(error);
        string path = Environment.GetEnvironmentVariable("CACHE_PERF_RESULT");
        File.WriteAllText(path, string.Join("\n", report) + (error == null ? "\nPASS" : "\nFAIL " + error));
        EditorApplication.Exit(error == null ? 0 : 1);
    }
    static IEnumerator Images(string urls, string form)
    {
        object[] args = { urls, sprites, game, form };
#if UNITY_6000_0_OR_NEWER
        var method = typeof(CatalogLoader).GetMethod("LoadImagesAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        Task task = Consume((Awaitable)method.Invoke(loader, args));
        while (!task.IsCompleted) yield return null;
        task.GetAwaiter().GetResult();
#else
        var method = typeof(CatalogLoader).GetMethod("LoadImagesRoutine", BindingFlags.Instance | BindingFlags.NonPublic);
        yield return (IEnumerator)method.Invoke(loader, args);
#endif
    }
#if UNITY_6000_0_OR_NEWER
    static async Task Consume(Awaitable value) { await value; }
#endif
    static void Require(bool value, string label)
    {
        if (!value) throw new Exception(label);
        report.Add("CHECK " + label);
    }
    static void Begin(string label) { phase = label; peak = 0; last = 0; }
    static void End() { report.Add(phase + " peak_editor_tick_ms=" + (peak * 1000).ToString("F2")); }
    static IEnumerator Checks()
    {
        if (Environment.GetEnvironmentVariable("CACHE_PERF_THREADED") == "1")
            yield return ThreadingChecks();
        string host = "http://127.0.0.1:18769/";
        string urls = string.Join(",", Enumerable.Range(0, 6).Select(i => host + "image" + i + ".png"));
        Begin("cold_six_1024_images");
        yield return Images(urls, "Cold");
        End();
        Require(sprites.Count == 6 && sprites.All(s => s.texture.width == 1024), "cold images retain dimensions and order");
        string cache = Path.Combine(Application.persistentDataPath, "AdCache", game, "Cold", "image0_0.png");
        byte[] original = File.ReadAllBytes(Environment.GetEnvironmentVariable("CACHE_PERF_IMAGE"));
        bool exact = original.SequenceEqual(File.ReadAllBytes(cache));
        report.Add("cache_matches_download_bytes=" + exact);
        if (Environment.GetEnvironmentVariable("CACHE_PERF_FIXED") == "1") Require(exact, "cache stores original compressed data");
        sprites.Clear();
        Begin("warm_six_1024_images");
        yield return Images(urls.Replace("18769", "1"), "Cold");
        End();
        Require(sprites.Count == 6, "warm cache loads with network unavailable");
        File.WriteAllText(cache, "invalid"); sprites.Clear();
        yield return Images(host + "image0.png", "Cold");
        Require(sprites.Count == 1, "corrupt cache redownloads");
        // JPEG source and extensionless URLs must still reload from the same cache paths.
        var texture = new Texture2D(16, 16); texture.SetPixel(0, 0, Color.red); texture.Apply();
        string jpeg = Path.ChangeExtension(Environment.GetEnvironmentVariable("CACHE_PERF_IMAGE"), ".jpg");
        File.WriteAllBytes(jpeg, texture.EncodeToJPG());
        foreach (string name in new[] { "image.jpg", "extensionless" })
        {
            sprites.Clear(); yield return Images(host + name, name);
            Require(sprites.Count == 1 && sprites[0].texture.width == 16, name + " downloads");
            sprites.Clear(); yield return Images(host.Replace("18769", "1") + name, name);
            Require(sprites.Count == 1 && sprites[0].texture.width == 16, name + " cache reloads");
        }
        string legacy = Path.Combine(Application.persistentDataPath, "AdCache", game, "image.jpg", "image_0.jpg");
        File.WriteAllBytes(legacy, texture.EncodeToPNG());
        sprites.Clear(); yield return Images(host.Replace("18769", "1") + "image.jpg", "image.jpg");
        Require(sprites.Count == 1 && sprites[0].texture.width == 16, "legacy PNG cache under JPEG extension remains compatible");
        string unwritable = Path.Combine(Application.persistentDataPath, "AdCache", game, "WriteFailure", "image0_0.png");
        Directory.CreateDirectory(unwritable); // A directory at the file path causes a bounded write failure.
        sprites.Clear(); yield return Images(host + "image0.png", "WriteFailure");
        Require(sprites.Count == 1, "cache write failure preserves usable downloaded sprite");
        // The fixture's private cache is the only folder removed by this probe.
        Directory.Delete(Path.Combine(Application.persistentDataPath, "AdCache", game), true);
        if (Environment.GetEnvironmentVariable("CACHE_PERF_THREADED") == "1")
        {
            var lifetime = (CancellationTokenSource)typeof(CatalogLoader).GetField("cacheLifetime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(loader);
            lifetime.Cancel(); bool ran = false;
            yield return CacheWork(notes => ran = true);
            Require(!ran, "cancelled loader does not start queued cache work");
        }
    }

    static IEnumerator CacheWork(Action<List<string>> work)
    {
        var method = typeof(CatalogLoader).GetMethod("RunCacheWork", BindingFlags.Instance | BindingFlags.NonPublic);
#if UNITY_6000_0_OR_NEWER
        Task task = Consume((Awaitable)method.Invoke(loader, new object[] { work }));
        while (!task.IsCompleted) yield return null;
        task.GetAwaiter().GetResult();
#else
        yield return (IEnumerator)method.Invoke(loader, new object[] { work });
#endif
    }
    static IEnumerator ThreadingChecks()
    {
        int main = Thread.CurrentThread.ManagedThreadId, worker = main;
        var began = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        Action<List<string>> workItem = notes =>
        {
            worker = Thread.CurrentThread.ManagedThreadId;
            began.Set();
            if (!release.Wait(3000)) throw new Exception("Editor did not release worker");
        };
        // Drive one wrapper separately while the worker waits. Editor ticks must
        // keep running, allowing this test to release it without blocking.
        var method = typeof(CatalogLoader).GetMethod("RunCacheWork", BindingFlags.Instance | BindingFlags.NonPublic);
#if UNITY_6000_0_OR_NEWER
        Task pendingWork = Consume((Awaitable)method.Invoke(loader, new object[] { workItem }));
#else
        var pendingWork = (IEnumerator)method.Invoke(loader, new object[] { workItem });
        Require(pendingWork.MoveNext(), "coroutine yields while worker is pending");
#endif
        double until = EditorApplication.timeSinceStartup + 2;
        while (!began.IsSet && EditorApplication.timeSinceStartup < until) yield return null;
        try
        {
            Require(began.IsSet && worker != main, "cache work executes on a different managed thread");
            double start = EditorApplication.timeSinceStartup;
            for (int i = 0; i < 5; i++) yield return null;
            Require(EditorApplication.timeSinceStartup - start < 1, "Editor keeps ticking while disk worker is blocked");
        }
        finally { release.Set(); }
#if UNITY_6000_0_OR_NEWER
        while (!pendingWork.IsCompleted) yield return null;
        pendingWork.GetAwaiter().GetResult();
#else
        while (pendingWork.MoveNext()) yield return null;
#endif
        Require(Thread.CurrentThread.ManagedThreadId == main, "completion resumes on Unity main thread");

        var incoming = (List<GameAdEntry>)typeof(CatalogLoader).GetField("tempRemoteCatalog", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(loader);
        incoming.Add(new GameAdEntry { gameName = "Snapshot Remote", gamePackageName = "com.remote" });
        loader.localCatalog.gameEntries.Add(new GameAdEntry { gameName = "Snapshot Local", gamePackageName = "com.local" });
        var capture = typeof(CatalogLoader).GetMethod("CaptureCleanupWork", BindingFlags.Instance | BindingFlags.NonPublic);
        var snapshotWork = (Action<List<string>>)capture.Invoke(loader, null);
        var snapshotField = snapshotWork.Target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(f => f.FieldType == typeof(HashSet<string>));
        var snapshot = (HashSet<string>)snapshotField.GetValue(snapshotWork.Target);
        incoming.Clear(); loader.localCatalog.gameEntries.Clear();
        Require(snapshot.Contains("Snapshot Remote") && snapshot.Contains("Snapshot Local") && snapshot.Contains("com.remote") && snapshot.Contains("com.local"), "cleanup owns a stable snapshot of local and remote protection IDs");

        string root = Path.Combine(Path.GetDirectoryName(Environment.GetEnvironmentVariable("CACHE_PERF_RESULT")), "cleanup");
        Directory.CreateDirectory(root);
        foreach (string name in new[] { "remote", "local", "orphan" })
        {
            Directory.CreateDirectory(Path.Combine(root, "AdCache", name));
            File.WriteAllText(Path.Combine(root, "AdCache", name, "image.png"), "fixture");
            File.WriteAllText(Path.Combine(root, name + "_inter_hash.mp4"), "fixture");
        }
        File.WriteAllText(Path.Combine(root, "remote.two_inter_hash.mp4"), "fixture");
        File.WriteAllText(Path.Combine(root, "unrelated.txt"), "fixture");
        var cleanup = typeof(CatalogLoader).GetMethod("CleanupCachedMedia", BindingFlags.Static | BindingFlags.NonPublic);
        var safe = new HashSet<string> { "remote", "local" };
        yield return CacheWork(notes => cleanup.Invoke(null, new object[] { root, safe, notes, CancellationToken.None }));
        Require(Directory.Exists(Path.Combine(root, "AdCache", "remote")) && Directory.Exists(Path.Combine(root, "AdCache", "local")), "cleanup protects local and remote image folders");
        Require(!Directory.Exists(Path.Combine(root, "AdCache", "orphan")), "cleanup deletes orphan images");
        Require(File.Exists(Path.Combine(root, "remote_inter_hash.mp4")) && File.Exists(Path.Combine(root, "local_inter_hash.mp4")), "cleanup protects local and remote videos");
        Require(!File.Exists(Path.Combine(root, "orphan_inter_hash.mp4")) && !File.Exists(Path.Combine(root, "remote.two_inter_hash.mp4")), "cleanup retains exact package-prefix rule");
        Require(File.Exists(Path.Combine(root, "unrelated.txt")), "cleanup leaves unrelated files intact");
        yield return CacheWork(notes => { throw new IOException("Expected fixture I/O failure"); });
        Require(Thread.CurrentThread.ManagedThreadId == main, "worker I/O failure is handled and returns to main thread");
        Directory.Delete(root, true);
    }
}
