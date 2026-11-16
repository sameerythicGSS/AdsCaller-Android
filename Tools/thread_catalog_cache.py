"""Apply the bounded background-I/O change to both maintained loaders."""
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]
for project in ('AdsCaller-CrossPromo', 'SalonAds-CrossPromo-2022'):
    old = project.endswith('2022')
    path = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / project / 'Assets/AdsCaller/SalonAds/Scripts/Core/CatalogLoader.cs'
    backup = ROOT / 'Validation/CatalogCacheThreading/originals' / project / 'CatalogLoader.cs'
    backup.parent.mkdir(parents=True, exist_ok=True)
    if not backup.exists(): shutil.copy2(path, backup)
    text = path.read_text()
    assert 'RunCacheWork' not in text
    text = text.replace('using System.Linq;', 'using System.Linq;\nusing System.Threading;\nusing System.Threading.Tasks;')
    text = text.replace('    private bool loaderDestroyed;', '    private bool loaderDestroyed;\n    private readonly CancellationTokenSource cacheLifetime = new CancellationTokenSource();')
    text = text.replace('        loaderDestroyed = true;\n        DisposeCatalogRequests();', '        loaderDestroyed = true;\n        cacheLifetime.Cancel();\n        cacheLifetime.Dispose();\n        DisposeCatalogRequests();')
    text = text.replace('                remoteCatalogApplied = true;\n\n                CleanupOrphanedMedia();', ('''                yield return CleanupOrphanedMedia();
                if (loaderDestroyed) yield break;
''' if old else '''                await CleanupOrphanedMedia();
                if (loaderDestroyed) return;
''') + '''                // Commit success after the new asynchronous boundary. If the
                // 2022 coroutine is stopped by deactivation, recovery can retry.
                remoteCatalogApplied = true;''')
    if old:
        text = text.replace('            if (texture != null && cachePath != null) SaveImageCache(request, cachePath);', '''            if (texture != null && cachePath != null)
            {
                byte[] data = ReadCacheData(request);
                if (data != null && data.Length > 0)
                    yield return RunCacheWork(notes => WriteImageCache(data, cachePath));
                if (loaderDestroyed) yield break;
            }''')
    else:
        text = text.replace('                if (texture != null && cachePath != null) SaveImageCache(request, cachePath);', '''                if (texture != null && cachePath != null)
                {
                    byte[] data = ReadCacheData(request);
                    if (data != null && data.Length > 0)
                        await RunCacheWork(notes => WriteImageCache(data, cachePath));
                    if (loaderDestroyed) return null;
                }''')
    start = text.index('    private static void SaveImageCache(')
    end = text.index('    private static Texture2D ReadImageTexture', start)
    worker = '''    // Copy request-owned bytes on the main thread before a worker can outlive
    // the request. Workers receive managed data only, never Unity objects.
    private static byte[] ReadCacheData(UnityWebRequest request)
    {
        try { return request.downloadHandler.data; }
        catch (Exception e)
        {
            Logger.Warn($"Failed to read image cache data: {e.Message}");
            return null;
        }
    }

    private static void WriteImageCache(byte[] data, string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
        File.WriteAllBytes(filePath, data);
    }

    private sealed class CacheWorkResult
    {
        public readonly List<string> Notes = new List<string>();
        public string Warning;
    }

    private static CacheWorkResult ExecuteCacheWork(Action<List<string>> work, CancellationToken token)
    {
        var result = new CacheWorkResult();
        try
        {
            token.ThrowIfCancellationRequested();
            work(result.Notes);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { result.Warning = $"[CatalogLoader] Cache I/O failed: {e.Message}"; }
        return result;
    }

    private void ReportCacheWork(CacheWorkResult result)
    {
        if (loaderDestroyed) return;
        foreach (string note in result.Notes) Logger.Note(note);
        if (result.Warning != null) Logger.Warn(result.Warning);
    }

'''
    worker += ('''    private IEnumerator RunCacheWork(Action<List<string>> work)
    {
        CancellationToken token = cacheLifetime.Token;
        Task<CacheWorkResult> task = Task.Run(() => ExecuteCacheWork(work, token));
        while (!task.IsCompleted) yield return null;
        // The coroutine resumes on Unity's main thread. No blocking Task.Wait/Result.
        ReportCacheWork(task.GetAwaiter().GetResult());
    }

''' if old else '''    private async Awaitable RunCacheWork(Action<List<string>> work)
    {
        CancellationToken token = cacheLifetime.Token;
        CacheWorkResult result;
        await Awaitable.BackgroundThreadAsync();
        try { result = ExecuteCacheWork(work, token); }
        finally { await Awaitable.MainThreadAsync(); }
        ReportCacheWork(result);
    }

''')
    text = text[:start] + worker + text[end:]
    start = text.index('    private void CleanupOrphanedMedia()')
    end = text.index('    #endregion', start)
    cleanup = ('''    private IEnumerator CleanupOrphanedMedia()
    {
        Action<List<string>> work = CaptureCleanupWork();
        yield return RunCacheWork(work);
    }

''' if old else '''    private async Awaitable CleanupOrphanedMedia()
    {
        Action<List<string>> work = CaptureCleanupWork();
        await RunCacheWork(work);
    }

''') + '''    private Action<List<string>> CaptureCleanupWork()
    {
        // Snapshot Unity-owned state before switching threads. The worker never
        // reads a ScriptableObject, runtime catalog, Application property or logger.
        string root = Application.persistentDataPath;
        CancellationToken token = cacheLifetime.Token;
        var safeGameIds = new HashSet<string>();
        AddSafeCacheIds(runtimeCatalog, safeGameIds);
        if (localCatalog != null) AddSafeCacheIds(localCatalog.gameEntries, safeGameIds);
        return notes => CleanupCachedMedia(root, safeGameIds, notes, token);
    }

    private static void AddSafeCacheIds(List<GameAdEntry> catalog, HashSet<string> safeGameIds)
    {
        if (catalog == null) return;
        foreach (var entry in catalog)
        {
            if (!string.IsNullOrEmpty(entry.gameName))
                safeGameIds.Add(string.Join("_", entry.gameName.Split(Path.GetInvalidFileNameChars())));
            if (!string.IsNullOrEmpty(entry.gamePackageName))
                safeGameIds.Add(string.Join("_", entry.gamePackageName.Split(Path.GetInvalidFileNameChars())).Replace(" ", ""));
        }
    }

    private static void CleanupCachedMedia(string root, HashSet<string> safeGameIds,
        List<string> notes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string adCachePath = Path.Combine(root, "AdCache");
        if (Directory.Exists(adCachePath))
        {
            foreach (string folderPath in Directory.GetDirectories(adCachePath))
            {
                token.ThrowIfCancellationRequested();
                string folderName = new DirectoryInfo(folderPath).Name;
                if (!safeGameIds.Contains(folderName))
                {
                    // Enumerated immediate children only; keep deletion inside AdCache.
                    if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(folderPath)),
                        Path.GetFullPath(adCachePath), StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.Delete(folderPath, true);
                    notes.Add($"[Garbage Collection] Deleting orphaned image folder: {folderName}");
                }
            }
        }

        foreach (string filePath in Directory.GetFiles(root, "*.mp4"))
        {
            token.ThrowIfCancellationRequested();
            string fileName = Path.GetFileName(filePath);
            bool isSafe = false;
            foreach (string safeId in safeGameIds)
            {
                if (fileName.StartsWith(safeId + "_", StringComparison.Ordinal))
                {
                    isSafe = true;
                    break;
                }
            }
            if (!isSafe)
            {
                File.Delete(filePath);
                notes.Add($"[Garbage Collection] Deleting orphaned video: {fileName}");
            }
        }
    }
'''
    text = text[:start] + cleanup + text[end:]
    with path.open('w', newline='\r\n') as f: f.write(text)
    print(project + ': background cache writes and cleanup applied')
