using System;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ADR-001 · S3 本地截图入口。使用真实 FirstOrder 场景和三档 RenderTexture：
/// 1280×720、1440×900、1920×1080；产物只写 outputs/M3-S3/shots，不入库。
/// </summary>
public static class S3UiShots
{
    const string ScenePath = "Assets/Scenes/FirstOrder.unity";
    const string StartedKey = "MeowKitchen.S3Shot";
    const string FinishedKey = "MeowKitchen.S3ShotFinished";
    const string PassedKey = "MeowKitchen.S3ShotPassed";

    [MenuItem("Meow Kitchen/M3 · Capture S3 HUD shots")]
    public static void Run()
    {
        if (!File.Exists(ScenePath))
        {
            FailSetup("真实 KitchenGame 场景不存在：" + ScenePath);
            return;
        }

        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (UnityEngine.Object.FindObjectOfType<KitchenGame>() == null)
            {
                FailSetup(ScenePath + " 中没有 KitchenGame");
                return;
            }

            var probe = new GameObject("S3 Shot");
            probe.AddComponent<S3UiShotProbe>();

            SessionState.SetBool(StartedKey, true);
            SessionState.SetBool(FinishedKey, false);
            SessionState.SetBool(PassedKey, false);

            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            FailSetup("S3 截图准备失败：" + e);
        }
    }

    [InitializeOnLoadMethod]
    static void RestoreHook()
    {
        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        if (!SessionState.GetBool(StartedKey, false)) return;
        if (!SessionState.GetBool(FinishedKey, false)) return;

        bool passed = SessionState.GetBool(PassedKey, false);
        SessionState.SetBool(StartedKey, false);
        EditorApplication.playModeStateChanged -= OnPlayState;
        Debug.Log("M3_S3_SHOTS_EXIT " + (passed ? "PASS" : "FAIL"));
        EditorApplication.Exit(passed ? 0 : 1);
    }

    static void FailSetup(string message)
    {
        Debug.LogError(message);
        Debug.Log("M3_S3_SHOTS_FAIL");
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}