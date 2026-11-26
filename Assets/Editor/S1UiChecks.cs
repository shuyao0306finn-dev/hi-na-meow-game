using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ADR-001 · S1 验收入口：「空场景里点得到、按得下、五个状态都播」。
/// 在<b>空的、未保存的</b>场景里实例化 Canvas/EventSystem/Button 三个 prefab，
/// 挂上 <see cref="S1UiProbe"/>，再用 PointerEventData 驱动真实的 uGUI 事件链。
/// 不碰 <c>Assets/Scenes/FirstOrder.unity</c>，也不写任何场景资产。
/// 用法（不能加 -quit，要进 Play Mode）：<c>Unity.exe -projectPath ... -executeMethod S1UiChecks.Run</c>
/// </summary>
public static class S1UiChecks
{
    const string StartedKey = "MeowKitchen.S1";
    const string FinishedKey = "MeowKitchen.S1Finished";
    const string PassedKey = "MeowKitchen.S1Passed";

    [MenuItem("Meow Kitchen/M3 · Run S1 checks")]
    public static void Run()
    {
        try
        {
            PrototypeBuild.Prepare();
        }
        catch (Exception e)
        {
            Debug.LogError("S1 准备场景失败：" + e);
            Exit();
            return;
        }

        // Prepare() 会重建 FirstOrder 场景。S1 要在真正的"空场景"里验，所以再开一个新的空场景，
        // 但保持 FirstOrder.unity 已经存好的内容不动（不 SaveScene，只 NewScene 到内存）。
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var go = new GameObject("S1 Probe");
        go.AddComponent<S1UiProbe>();

        SessionState.SetBool(StartedKey, true);
        SessionState.SetBool(FinishedKey, false);
        SessionState.SetBool(PassedKey, false);

        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
        EditorApplication.EnterPlaymode();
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
        Debug.Log("M3_S1_CHECKS_EXIT " + (passed ? "PASS" : "FAIL"));
        EditorApplication.Exit(passed ? 0 : 1);
    }

    static void Exit()
    {
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}
