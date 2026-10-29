using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using OutBuild;

// Copied into disposable validation projects, never into a shipped tool assembly.
public static class WebGLStudioValidation
{
    private static int checks;
    private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; Debug.Log("WEBGL_CHECK " + name); }
    public static void Run()
    {
        bool webMenuRegistered = typeof(WebGLStudio).GetMethod("Open").GetCustomAttributes(typeof(MenuItem), false).Length > 0;
        Check(webMenuRegistered == (BuildJobs.Target == BuildTarget.WebGL), "WebGL Studio menu appears only for WebGL");
        if (BuildJobs.Target == BuildTarget.Android)
        {
            BuildDashboard.OpenBuild();
            Check(Resources.FindObjectsOfTypeAll<BuildDashboard>().Length > 0 && Resources.FindObjectsOfTypeAll<WebGLStudio>().Length == 0, "Android Build shortcut opens Android dashboard");
            BuildDashboard.OpenRun();
            BuildFullControlsDashboard.Open();
            Check(Resources.FindObjectsOfTypeAll<BuildFullControlsDashboard>().Length > 0 && Resources.FindObjectsOfTypeAll<WebGLStudio>().Length == 0, "Android Run and Full Controls retain Android windows");
        }
        string root = Path.Combine(BuildStorage.Root, "Builds", "fake web build");
        Directory.CreateDirectory(Path.Combine(root, "Build"));
        File.WriteAllText(Path.Combine(root, "index.html"), "<html>preview test</html>");
        File.WriteAllBytes(Path.Combine(root, "Build/game.wasm"), new byte[] { 0, 97, 115, 109 });
        File.WriteAllText(Path.Combine(root, "Build/game.framework.js.gz"), "compressed-fixture");
        File.WriteAllText(Path.Combine(root, "Build/game.data.unityweb"), "fallback-fixture");
        File.WriteAllText(Path.Combine(root, "Build/game.data.br"), "brotli-fixture");
        File.WriteAllText(Path.Combine(root, ".hidden"), "not served");
        try
        {
            var analysis = WebArtifacts.Analyze(root, CancellationToken.None);
            Check(analysis.files.Count == 5 && analysis.payloadBytes > 0, "analysis excludes hidden files and totals payload");
            Check(analysis.warnings.Any(w => w.Contains("Brotli")) && analysis.warnings.Any(w => w.Contains("Fallback")), "hosting warnings reflect actual extensions");
            Check(WebArtifacts.Mime("game.wasm.gz") == "application/wasm" && WebArtifacts.Encoding("game.wasm.gz") == "gzip", "compressed wasm headers");
            Check(WebArtifacts.Encoding("game.data.unityweb") == "", "fallback has no Content-Encoding");
            var kit = WebArtifacts.HostingKit(analysis);
            Check(kit["_headers"].Contains("Content-Encoding: gzip") && kit["_headers"].Contains("Content-Encoding: br"), "hosting kit compression rules");
            Check(!kit["nginx-webgl.conf"].Contains("if (") && kit["nginx-webgl.conf"].Contains("default_type application/wasm"), "nginx uses valid location contexts");
            var original = WebBuildSettings.Capture();
            var changed = WebBuildSettings.Capture(); changed.Recipe(1); changed.Apply();
            Check(PlayerSettings.WebGL.decompressionFallback && PlayerSettings.WebGL.compressionFormat == WebGLCompressionFormat.Gzip, "portable recipe applies");
            original.Apply();
            Check(PlayerSettings.WebGL.compressionFormat == original.compression && PlayerSettings.WebGL.decompressionFallback == original.fallback, "player settings restored");
            string zip = Path.Combine(BuildStorage.Root, "Builds", "upload.zip");
            WebArtifacts.ExportZip(root, zip, CancellationToken.None);
            using (var archive = ZipFile.OpenRead(zip)) Check(archive.GetEntry("index.html") != null && archive.GetEntry("Build/game.wasm") != null && archive.Entries.Count == 5, "ZIP layout supports HTML uploads");
            bool refused = false;
            try { WebArtifacts.ExportZip(root, Path.Combine(root, "bad.zip"), CancellationToken.None); } catch (IOException) { refused = true; }
            Check(refused, "ZIP destination cannot recurse into source");
            byte[] priorZip = File.ReadAllBytes(zip);
            var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            try { WebArtifacts.ExportZip(root, zip, cancelled.Token); } catch (OperationCanceledException) { }
            Check(priorZip.SequenceEqual(File.ReadAllBytes(zip)), "cancelled ZIP preserves previous archive");
            WebPreview.Start(root, 0, true);
            Check(WebPreview.Url.StartsWith("http://127.0.0.1:"), "preview binds to loopback and an available port");
            string html = Request("GET", "/");
            Check(html.Contains("200 OK") && html.Contains("Cross-Origin-Embedder-Policy: require-corp") && html.EndsWith("<html>preview test</html>"), "preview serves HTML and isolation headers");
            string gzip = Request("HEAD", "/Build/game.framework.js.gz");
            Check(gzip.Contains("Content-Type: application/javascript") && gzip.Contains("Content-Encoding: gzip") && !gzip.Contains("compressed-fixture"), "HEAD returns gzip headers without body");
            Check(Request("GET", "/Build/game.data.unityweb").Contains("fallback-fixture") && !Request("HEAD", "/Build/game.data.unityweb").Contains("Content-Encoding"), "fallback payload serving");
            Check(Request("HEAD", "/Build/game.data.br").Contains("Content-Encoding: br"), "Brotli response header");
            Check(Request("GET", "/%2e%2e/ProjectSettings/ProjectVersion.txt").Contains("404"), "encoded traversal rejected");
            Check(Request("GET", "/.hidden").Contains("404") && Request("POST", "/").Contains("405"), "hidden paths and unsupported methods rejected");
            WebPreview.Stop(); Check(!WebPreview.Running, "preview stops cleanly");
            var window = ScriptableObject.CreateInstance<WebGLStudio>();
            var existingStyles = ScriptableObject.CreateInstance<StyleSheet>();
            window.rootVisualElement.styleSheets.Add(existingStyles);
            try
            {
                for (int page = 0; page < 3; page++)
                {
                    typeof(WebGLStudio).GetField("page", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(window, page);
                    window.CreateGUI();
                    Check(window.rootVisualElement.Query<Button>().ToList().Count >= 6, "Studio page " + page + " constructs functional controls");
                    Check(window.rootVisualElement.styleSheets.Contains(existingStyles), "Studio page " + page + " preserves existing editor stylesheet");
                    Check(Enumerable.Range(0, window.rootVisualElement.styleSheets.count).Count(i => window.rootVisualElement.styleSheets[i].name == "WebGLStudio") == 1, "Studio page " + page + " does not duplicate its stylesheet");
                }
                Check(window.rootVisualElement.styleSheets.count > 0, "Studio stylesheet resolves in standalone folder");
            }
            finally { UnityEngine.Object.DestroyImmediate(window); UnityEngine.Object.DestroyImmediate(existingStyles); }
            Debug.Log("WEBGL_STUDIO_PASS " + checks + " checks; Unity " + Application.unityVersion);
        }
        finally { WebPreview.Stop(); }
    }
    public static void SmokeBuild()
    {
        Check(BuildJobs.Target == BuildTarget.WebGL, "smoke fixture uses WebGL target");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Camera").AddComponent<Camera>().backgroundColor = Color.blue;
        EditorSceneManager.SaveScene(scene, "Assets/WebGLSmoke.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/WebGLSmoke.unity", true) };
        var original = WebBuildSettings.Capture();
        string originalJson = JsonUtility.ToJson(original);
        var preset = new BuildPreset { name = "WebGL Smoke", development = false, outputFolder = "Builds", namingTemplate = "WebGLSmoke" };
        preset.web.Recipe(1);
        var record = BuildJobs.Build(preset, "1.0", 1, false, Path.Combine(BuildStorage.Root, "SmokeOutput"));
        Check(record.result == "Succeeded" && File.Exists(Path.Combine(record.path, "index.html")), "real WebGL build publishes index.html");
        Check(JsonUtility.ToJson(WebBuildSettings.Capture()) == originalJson, "real build restores WebGL Player Settings");
        Check(record.web.fallback && record.web.compression == WebGLCompressionFormat.Gzip, "real build records effective WebGL settings");
        Check(record.bytes == WebArtifacts.Analyze(record.path, CancellationToken.None).bytes, "history uses actual published payload size");
        var journal = BuildRecovery.Begin(Path.Combine(BuildStorage.Root, "RecoveryOutput"));
        var changed = WebBuildSettings.Capture(); changed.Recipe(0); changed.Apply();
        BuildRecovery.Recover();
        Check(JsonUtility.ToJson(WebBuildSettings.Capture()) == originalJson, "interrupted build journal restores WebGL settings");
        string zip = Path.Combine(BuildStorage.Root, "SmokeOutput", "release.zip");
        WebArtifacts.ExportZip(record.path, zip, CancellationToken.None);
        Check(File.Exists(zip), "real WebGL output packages successfully");
        Debug.Log("WEBGL_SMOKE_PASS " + checks + " checks");
    }
    private static string Request(string method, string path)
    {
        var uri = new Uri(WebPreview.Url);
        using (var client = new TcpClient("127.0.0.1", uri.Port))
        {
            client.ReceiveTimeout = 10000;
            using (var stream = client.GetStream())
            {
                byte[] bytes = Encoding.ASCII.GetBytes(method + " " + path + " HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n");
                stream.Write(bytes, 0, bytes.Length);
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
    }
}
