using System;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>S2 截图取景入口（照 S2UiChecks 的 SessionState 套路，进 Play Mode 取图）。</summary>
public static class S2UiShots
{
    const string StartedKey = "MeowKitchen.S2Shot";
    const string FinishedKey = "MeowKitchen.S2ShotFinished";

    [MenuItem("Meow Kitchen/M3 · Capture S2 tablet shots")]
    public static void Run()
    {
        try
        {
            PrototypeBuild.Prepare();
        }
        catch (Exception e)
        {
            Debug.LogError("S2 截图准备场景失败：" + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("S2 Shot");
        go.AddComponent<S2UiShotProbe>();

        SessionState.SetBool(StartedKey, true);
        SessionState.SetBool(FinishedKey, false);
        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void RestoreHook()
    {
        if (SessionState.GetBool(StartedKey, false))
        {
            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
        }
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        if (!SessionState.GetBool(StartedKey, false)) return;
        if (!SessionState.GetBool(FinishedKey, false)) return;

        SessionState.SetBool(StartedKey, false);
        EditorApplication.playModeStateChanged -= OnPlayState;
        Debug.Log("M3_S2_SHOTS_EXIT");
        EditorApplication.Exit(0);
    }
}
