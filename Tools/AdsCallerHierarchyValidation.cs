using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Copy into a source-only Editor validation assembly, then execute Run in batch mode.
public static class AdsCallerHierarchyValidation
{
    private static readonly List<string> Passed = new List<string>();
    private static void Check(bool value, string label) { if (!value) throw new Exception(label); Passed.Add(label); }
    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        try
        {
            var canvas = new GameObject("Validation Canvas", typeof(RectTransform), typeof(Canvas));
            var panel = new GameObject("Validation Panel", typeof(RectTransform)); panel.transform.SetParent(canvas.transform, false);
            var command = new MenuCommand(panel); Selection.activeGameObject = panel;
            bool canPop = (bool)typeof(AdsCallerHierarchyMenu).GetMethod("CanAddPop", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { command });
            Check(canPop == AdsCallerProviderManager.HasCrossPromo, "PopAd availability matches installed provider");
            var buttonObject = new GameObject("Validation Button", typeof(RectTransform), typeof(Button));
            buttonObject.transform.SetParent(panel.transform, false);
            var button = buttonObject.GetComponent<Button>();
            UnityEventTools.AddPersistentListener(button.onClick, button.Select);
            var bridge = AdsCallerHierarchyMenu.BindButton(button, AdsButtonAction.Action.ShowInterstitial);
            Check(button.onClick.GetPersistentEventCount() == 2, "binding preserves unrelated listeners");
            AdsCallerHierarchyMenu.BindButton(button, AdsButtonAction.Action.ShowRewarded);
            Check(button.onClick.GetPersistentEventCount() == 2 && buttonObject.GetComponents<AdsButtonAction>().Length == 1, "rebind does not duplicate component or listener");
            Check(AdsCallerHierarchyMenu.ValidateHierarchy(panel).Any(s => s.Contains("On Reward Earned")), "validation finds unwired reward");
            Undo.PerformUndo();
            Check(bridge.action == AdsButtonAction.Action.ShowInterstitial && button.onClick.GetPersistentEventCount() == 2, "Undo restores button action and existing listeners");
            Undo.PerformRedo(); Check(bridge.action == AdsButtonAction.Action.ShowRewarded, "Redo restores rewarded binding");
            int failed = 0, earned = 0; bridge.onRewardFailed.AddListener(() => failed++); bridge.onRewardEarned.AddListener(() => earned++);
            Check(!AdsMediator.TryGetInstance(out _), "mediator query does not spawn a ghost");
            bridge.Execute(); Check(failed == 1 && earned == 0 && !AdsMediator.TryGetInstance(out _), "missing mediator fails reward without granting or spawning");
            var plain = new GameObject("Outside Canvas"); bool rejected = false;
            try { AdsCallerHierarchyMenu.AddPopAd(plain); } catch (InvalidOperationException) { rejected = true; }
            Check(rejected && plain.transform.childCount == 0, "PopAd outside Canvas rejected without mutation");
            if (canPop)
            {
                var first = AdsCallerHierarchyMenu.AddPopAd(panel);
                var second = AdsCallerHierarchyMenu.AddPopAd(panel);
                Check(first.transform.parent == panel.transform && PrefabUtility.IsPartOfPrefabInstance(first), "PopAd is linked prefab under selected parent");
                var rect = (RectTransform)first.transform;
                Check(rect.anchoredPosition3D == Vector3.zero && rect.localScale == Vector3.one && rect.sizeDelta == new Vector2(200, 200), "PopAd centered with prefab size preserved");
                var type = AdsCallerAssets.FindType("SalonPopAd");
                var firstSlot = new SerializedObject(first.GetComponent(type)).FindProperty("popAdSlotID").intValue;
                var secondComponent = second.GetComponent(type);
                var so = new SerializedObject(secondComponent);
                Check(firstSlot != so.FindProperty("popAdSlotID").intValue, "PopAds get distinct slot IDs");
                Undo.PerformUndo(); Check(panel.transform.childCount == 2, "Undo removes only newly added PopAd");
                Undo.PerformRedo(); Check(panel.transform.childCount == 3, "Redo restores linked PopAd");
                secondComponent = panel.transform.GetChild(2).GetComponent(type); so = new SerializedObject(secondComponent);
                so.FindProperty("popAdSlotID").intValue = firstSlot; so.ApplyModifiedPropertiesWithoutUndo();
                Check(AdsCallerHierarchyMenu.ValidateHierarchy(panel).Any(s => s.Contains("duplicate PopAd slot ID")), "validation finds duplicate slots");
                first.SetActive(false);
                var third = AdsCallerHierarchyMenu.AddPopAd(panel);
                Check(new SerializedObject(third.GetComponent(type)).FindProperty("popAdSlotID").intValue != firstSlot, "slot assignment includes inactive PopAds");
            }
            var attribute = typeof(AdsCallerHierarchyMenu).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
                .SelectMany(m => m.GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>()).ToArray();
            Check(attribute.Count(a => !a.validate) == attribute.Count(a => a.validate), "every Hierarchy menu command has availability validation");
            string output = Environment.GetEnvironmentVariable("ADS_HIERARCHY_RESULTS") ?? "Temp/AdsCallerHierarchyResults.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllLines(output, Passed);
            Debug.Log("ADS_HIERARCHY_PASS " + Passed.Count);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        finally
        {
            Selection.objects = Array.Empty<UnityEngine.Object>();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
