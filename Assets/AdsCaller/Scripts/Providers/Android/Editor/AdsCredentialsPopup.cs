using System;
using UnityEditor;
using UnityEngine;

/// <summary>Amazon setup extension point with the complete Android configuration inspector.</summary>
public class AdsCredentialsPopup : EditorWindow
{
    private AdsCallerConfig config;
    private Action completed;
    private Editor inspector;
    private Vector2 scroll;
    public static void ShowWindow(AdsCallerConfig config, Action onComplete)
    {
        var window = GetWindow<AdsCredentialsPopup>(true, "Android Ads Configuration", true);
        window.config = config; window.completed = onComplete; window.minSize = new Vector2(520, 560); window.ShowUtility();
    }
    private void OnGUI()
    {
        if (config == null) { EditorGUILayout.HelpBox("Choose an AdsCallerConfig asset first.", MessageType.Warning); return; }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        Editor.CreateCachedEditor(config, typeof(AdsCallerConfigEditor), ref inspector); inspector.OnInspectorGUI();
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Save and continue setup", GUILayout.Height(36)))
        {
            AdsAndroidEditorIntegration.SyncSdkSettings(config); AssetDatabase.SaveAssets();
            var callback = completed; completed = null; Close(); callback?.Invoke();
        }
    }
    private void OnDisable() { if (inspector != null) DestroyImmediate(inspector); }
}
