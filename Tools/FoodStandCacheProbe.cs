using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// Temporary instrumentation in a separately identified full Food Stand build.
public sealed class FoodStandCacheProbe : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly List<float> frames = new List<float>();
    readonly Queue<float> recent = new Queue<float>();
    CatalogLoader loader;
    float started, found;
    bool applied, ended;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (Application.identifier != "com.adscaller.foodstand.cachevalidation") return;
        var go = new GameObject("Temporary Food Stand cache probe");
        DontDestroyOnLoad(go); go.AddComponent<FoodStandCacheProbe>();
    }
    void Awake() { started = Time.realtimeSinceStartup; Debug.Log("FOOD_CACHE_BEGIN main=" + Thread.CurrentThread.ManagedThreadId); }
    void Update()
    {
        if (ended) return;
        if (loader == null)
        {
            loader = CatalogLoader.Instance;
            if (loader == null) return;
            found = Time.realtimeSinceStartup;
            Debug.Log("FOOD_CACHE_LOCAL count=" + loader.runtimeCatalog.Count + " ready=" + loader.IsCatalogReady);
            _ = CheckWorker();
        }
        float dt = Time.unscaledDeltaTime * 1000f;
        frames.Add(dt); recent.Enqueue(dt); if (recent.Count > 20) recent.Dequeue();
        bool current = (bool)typeof(CatalogLoader).GetField("remoteCatalogApplied", Private).GetValue(loader);
        if (!applied && current)
        {
            applied = true;
            int sprites = loader.runtimeCatalog.Sum(e => (e.gameBannerImages?.Count ?? 0) + (e.gameInterstitialImages?.Count ?? 0) + (e.gameRewardedImages?.Count ?? 0) + (e.gameLargeBannerImages?.Count ?? 0) + (e.gamePopAdImages?.Count ?? 0));
            Debug.Log("FOOD_CACHE_APPLIED seconds=" + (Time.realtimeSinceStartup-found) + " games=" + loader.runtimeCatalog.Count + " sprites=" + sprites + " recent20_max_ms=" + recent.Max() + " main=" + Thread.CurrentThread.ManagedThreadId + " names=" + string.Join("|", loader.runtimeCatalog.Select(e => e.gameName)));
        }
        if ((applied && Time.realtimeSinceStartup-found > 55) || Time.realtimeSinceStartup-started > 150)
        {
            ended = true; var sorted = frames.OrderBy(x => x).ToArray();
            Debug.Log("FOOD_CACHE_RESULT applied=" + applied + " initialized=" + (AdsCallerSalon.Instance != null && AdsCallerSalon.Instance.IsInitialized) + " frames=" + frames.Count + " max_ms=" + sorted.LastOrDefault() + " p95_ms=" + (sorted.Length == 0 ? 0 : sorted[(int)((sorted.Length-1)*.95)]) + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }
    async Task CheckWorker()
    {
        var method = typeof(CatalogLoader).GetMethod("RunCacheWork", Private);
        if (method == null) { Debug.Log("FOOD_CACHE_WORKER baseline_no_worker"); return; }
        int main = Thread.CurrentThread.ManagedThreadId, worker = main;
        string file = Path.Combine(Application.persistentDataPath, "thread-probe.txt");
        Action<List<string>> action = notes => { worker = Thread.CurrentThread.ManagedThreadId; File.WriteAllText(file, "worker proof"); };
        await (Awaitable)method.Invoke(loader, new object[] { action });
        Debug.Log("FOOD_CACHE_WORKER main=" + main + " worker=" + worker + " resumed=" + Thread.CurrentThread.ManagedThreadId + " passed=" + (worker != main && Thread.CurrentThread.ManagedThreadId == main));
    }
}
