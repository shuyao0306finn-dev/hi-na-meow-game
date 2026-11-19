using System;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ADR-001 · S3 Play Mode 验收入口。
/// 直接打开工程现有的 FirstOrder 场景，在真实 KitchenGame 上挂 S3UiProbe；
/// 不调用 PrototypeBuild.Prepare()，不重建场景，也不启动自动营业。
/// 用法（不能加 -quit）：
/// Unity.exe -projectPath ... -executeMethod S3UiChecks.Run [-evidence-dir ...]
/// </summary>
public static class S3UiChecks
{
    const string ScenePath = "Assets/Scenes/FirstOrder.unity";
    const string StartedKey = "MeowKitchen.S3";
    const string FinishedKey = "MeowKitchen.S3Finished";
    const string PassedKey = "MeowKitchen.S3Passed";

    [MenuItem("Meow Kitchen/M3 · Run S3 checks")]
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

            var probe = new GameObject("S3 Probe");
            probe.AddComponent<S3UiProbe>();

            SessionState.SetBool(StartedKey, true);
            SessionState.SetBool(FinishedKey, false);
            SessionState.SetBool(PassedKey, false);

            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            FailSetup("S3 验收准备失败：" + e);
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
        Debug.Log("M3_S3_CHECKS_EXIT " + (passed ? "PASS" : "FAIL"));
        EditorApplication.Exit(passed ? 0 : 1);
    }

    static void FailSetup(string message)
    {
        Debug.LogError(message);
        Debug.Log("M3_S3_CHECKS_FAIL");
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}