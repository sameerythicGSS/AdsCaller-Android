using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SalonPopAnimationRegression
{
    private const string Pending = "SalonPopAnimationRegression.Pending";
    private static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    private static readonly List<string> passed = new List<string>();
    private static double started;
    private static string output;

    static SalonPopAnimationRegression()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            output = Path.GetFullPath("Validation/PopAnimation");
            Directory.CreateDirectory(output);
            started = EditorApplication.timeSinceStartup;
            steps.Push(CheckAll());
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 120) throw new Exception("Timed out");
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
        catch (Exception error) { Finish(error); }
    }

    private static void Finish(Exception error)
    {
        EditorApplication.update -= Tick;
        Time.timeScale = 1;
        File.WriteAllText(Path.Combine(output, "results.txt"), string.Join("\n", passed) +
            (error == null ? "\nPASS\n" : "\nFAIL: " + error));
        if (error != null) Debug.LogException(error);
        else Debug.Log("POP_ANIMATION_REGRESSION_PASSED: " + passed.Count);
        EditorApplication.Exit(error == null ? 0 : 1);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        passed.Add(message);
    }

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static void Call(NativeUIPunchScaler scaler, string method)
    {
        var api = typeof(NativeUIPunchScaler).GetMethod(method);
        Require(api != null, method + " is public and UnityEvent-callable");
        api.Invoke(scaler, null);
    }

    private static IEnumerator Moving(RectTransform target, string label)
    {
        Vector3 initial = target.localScale;
        float end = Time.realtimeSinceStartup + .9f;
        bool moved = false;
        while (Time.realtimeSinceStartup < end)
        {
            moved |= Vector3.Distance(initial, target.localScale) > .005f;
            yield return null;
        }
        Require(moved, label);
    }

    private static IEnumerator Still(RectTransform target, Vector3 expected, string label)
    {
        float end = Time.realtimeSinceStartup + .4f;
        bool held = true;
        while (Time.realtimeSinceStartup < end)
        {
            held &= Vector3.Distance(target.localScale, expected) < .001f;
            yield return null;
        }
        Require(held, label);
    }

    private static IEnumerator CheckAll()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AdsCaller/SalonAds/Prefabs/AdBodies/PopAd.prefab");
        Require(prefab != null, "Shipped Pop Ad prefab exists");
        var owner = Object.Instantiate(prefab);
        var scaler = owner.GetComponent<NativeUIPunchScaler>();
        var target = (RectTransform)owner.transform;
        var settings = new SerializedObject(scaler);
        settings.FindProperty("delayBetweenPunches").floatValue = .06f;
        settings.FindProperty("singlePunchDuration").floatValue = .24f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        yield return Moving(target, "Animation runs without an AdsCallerSalon instance or catalog");
        owner.SetActive(false);
        yield return null;
        owner.SetActive(true);
        yield return Moving(target, "Animation restarts after hide/show");
        Time.timeScale = 0;
        yield return Moving(target, "Animation continues with the game paused");
        // Coroutine cancellation on this component must not affect presentation.
        scaler.StopAllCoroutines();
        yield return Moving(target, "Animation survives coroutine cancellation");
        Call(scaler, "StopAnimation");
        Call(scaler, "StopAnimation");
        yield return Still(target, Vector3.one, "Explicit stop restores and holds the authored scale");
        owner.SetActive(false);
        owner.SetActive(true);
        yield return Still(target, Vector3.one, "Explicit stop remains stopped across hide/show");
        Call(scaler, "StartAnimation");
        Call(scaler, "StartAnimation");
        yield return Moving(target, "Repeated start resumes a single animation");
        for (int i = 0; i < 8; i++)
        {
            owner.SetActive(false);
            Require(Vector3.Distance(target.localScale, Vector3.one) < .001f, "Disable restores base scale " + i);
            owner.SetActive(true);
            yield return Moving(target, "Repeated activation animates " + i);
        }
        scaler.enabled = false;
        yield return Still(target, Vector3.one, "Component disable restores scale");
        scaler.enabled = true;
        yield return Moving(target, "Component re-enable resumes");
        Call(scaler, "StopAnimation");
        owner.SetActive(false);
        Call(scaler, "StartAnimation");
        owner.SetActive(true);
        yield return Moving(target, "Start while inactive takes effect on enable");
        Object.Destroy(owner);
        yield return null;
        Time.timeScale = 1;
    }
}
