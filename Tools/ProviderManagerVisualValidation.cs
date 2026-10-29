using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ProviderManagerVisualValidation
{
    private static AdsCallerProviderWindow window;
    private static double deadline;
    public static void Run()
    {
        window = ScriptableObject.CreateInstance<AdsCallerProviderWindow>();
        window.titleContent = new GUIContent("Ads Caller · Providers");
        window.position = new Rect(120, 120, 600, 660);
        window.ShowUtility(); window.Repaint();
        deadline = EditorApplication.timeSinceStartup + 4;
        EditorApplication.update += Capture;
    }
    private static void Capture()
    {
        if (EditorApplication.timeSinceStartup < deadline) { window.Repaint(); return; }
        EditorApplication.update -= Capture;
        try
        {
            var rect = window.position;
            var pixels = UnityEditorInternal.InternalEditorUtility.ReadScreenPixel(rect.position, (int)rect.width, (int)rect.height);
            var texture = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGB24, false);
            texture.SetPixels(pixels); texture.Apply();
            string path = Environment.GetEnvironmentVariable("ADSCALLER_PROVIDER_SCREENSHOT");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            int background = pixels.Count(p => Mathf.Abs(p.r - 26f / 255) < .015f && Mathf.Abs(p.g - 36f / 255) < .015f && Mathf.Abs(p.b - 48f / 255) < .015f);
            Debug.Log("PROVIDER_MANAGER_VISUAL_CAPTURE backgroundPixels=" + background);
            UnityEngine.Object.DestroyImmediate(texture); window.Close();
            EditorApplication.Exit(background > 10000 ? 0 : 2);
        }
        catch (Exception e) { Debug.Log("PROVIDER_MANAGER_VISUAL_UNAVAILABLE " + e.Message); window.Close(); EditorApplication.Exit(2); }
    }
}
