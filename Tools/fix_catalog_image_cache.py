"""Remove redundant texture encoding in both maintained catalog loaders."""
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]
for project in ('AdsCaller-CrossPromo', 'SalonAds-CrossPromo-2022'):
    source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / project
    path = source / 'Assets/AdsCaller/SalonAds/Scripts/Core/CatalogLoader.cs'
    backup = ROOT / 'Validation/CatalogCachePerformance/originals' / project / 'CatalogLoader.cs'
    backup.parent.mkdir(parents=True, exist_ok=True)
    if not backup.exists(): shutil.copy2(path, backup)
    text = path.read_text()
    old = '''                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                    File.WriteAllBytes(filePath, texture.EncodeToPNG());
                }
                catch (Exception e)
                {
                    Logger.Warn($"Failed to save local texture cache to disk: {e.Message}");
                }
'''
    assert text.count(old) == 1
    text = text.replace(old, '')
    if project == 'AdsCaller-CrossPromo':
        text = text.replace('texture = await LoadImageTextureAsync(url);', 'texture = await LoadImageTextureAsync(url, filePath);')
        text = text.replace('LoadImageTextureAsync(string url)', 'LoadImageTextureAsync(string url, string cachePath = null)')
        text = text.replace('                return ReadImageTexture(request, url);', '''                Texture2D texture = ReadImageTexture(request, url);
                if (texture != null && cachePath != null) SaveImageCache(request, cachePath);
                return texture;''')
    else:
        text = text.replace('yield return LoadImageTextureRoutine(url, value => texture = value);', 'yield return LoadImageTextureRoutine(url, value => texture = value, filePath);')
        text = text.replace('LoadImageTextureRoutine(string url, Action<Texture2D> completed)', 'LoadImageTextureRoutine(string url, Action<Texture2D> completed, string cachePath = null)')
        text = text.replace('            completed(texture);', '''            if (texture != null && cachePath != null) SaveImageCache(request, cachePath);
            completed(texture);''')
    anchor = '    private static Texture2D ReadImageTexture(UnityWebRequest request, string url)'
    helper = '''    private static void SaveImageCache(UnityWebRequest request, string filePath)
    {
        try
        {
            // Keep the original PNG/JPEG bytes instead of synchronously re-encoding
            // every decoded texture on Unity's main thread. Existing paths and old
            // PNG caches remain compatible; the decoder identifies the image format.
            byte[] data = request.downloadHandler.data;
            if (data == null || data.Length == 0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            File.WriteAllBytes(filePath, data);
        }
        catch (Exception e)
        {
            Logger.Warn($"Failed to save local texture cache to disk: {e.Message}");
        }
    }

'''
    assert text.count(anchor) == 1
    text = text.replace(anchor, helper + anchor)
    with path.open('w', newline='\r\n') as f: f.write(text)
    print(project + ': removed EncodeToPNG from remote cache path')
