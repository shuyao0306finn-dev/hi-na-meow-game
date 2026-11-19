using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ADR-001 · S2 验收入口：平板五软件迁 prefab 之后，
/// 布局对账（LayoutAudit，容差 1px）+ 五页真实点击 + <c>interactable</c> 语义 + 已读规则。
/// 在<b>空的、未保存的</b>场景里挂 <see cref="S2UiProbe"/>，由它自己用 `KitchenUi.Install`
/// 把 Canvas / EventSystem / Tablet 三个 prefab 拉起来，全程走真实的 uGUI 事件链。
/// 不碰 <c>Assets/Scenes/FirstOrder.unity</c>，也不写任何场景或 prefab 资产。
/// 用法（<b>不能</b>加 -quit，要进 Play Mode）：
/// <c>Unity.exe -projectPath ... -executeMethod S2UiChecks.Run -evidence-dir ...</c>
/// </summary>
public static class S2UiChecks
{
    const string StartedKey = "MeowKitchen.S2";
    const string FinishedKey = "MeowKitchen.S2Finished";
    const string PassedKey = "MeowKitchen.S2Passed";

    [MenuItem("Meow Kitchen/M3 · Run S2 checks")]
    public static void Run()
    {
        try
        {
            PrototypeBuild.Prepare();
        }
        catch (Exception e)
        {
            Debug.LogError("S2 准备场景失败：" + e);
            Exit();
            return;
        }

        // Prepare() 会重建 FirstOrder 场景。S2 要在一个干净场景里从 prefab 装配，
        // 所以再开一个新的空场景，但不 SaveScene —— FirstOrder.unity 保持已存内容不动。
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var go = new GameObject("S2 Probe");
        go.AddComponent<S2UiProbe>();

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
        Debug.Log("M3_S2_CHECKS_EXIT " + (passed ? "PASS" : "FAIL"));
        EditorApplication.Exit(passed ? 0 : 1);
    }

    static void Exit()
    {
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}
