using UnityEditor;
using UnityEngine;

/// <summary>
/// ADR-001 · S4 验收入口（已退役）。
///
/// 原 S4 探针验证的是旧开场页（game.introView，生成式 Frame/Open）与旧暂停菜单的
/// 生成式 Frame/Menu/Confirm 子树。这两块界面都已按交付资源重做：
///   · 开场改为 FishOpening 交付页，由 -opening-ui-smoke（KitchenGame.OpeningUiCheck）覆盖；
///   · 暂停菜单改为 ShiftMenuView.PausePage 交付页，由 -pause-ui-only
///     （KitchenGame.PauseUiCheck：Escape 只开交付页、无生成 Frame/Scrim、命令路由、
///     真实暂停时钟、重开确认）覆盖。
/// 旧的 introView/Frame/Scrim 契约已不存在，保留显式 RETIRED 标记而不是伪造通过。
/// </summary>
public static class S4UiChecks
{
    [MenuItem("Meow Kitchen/M3 · S4 checks (retired)")]
    public static void Run()
    {
        Debug.Log("M3_S4_CHECKS_RETIRED old generated intro/pause frames removed; " +
                  "opening covered by -opening-ui-smoke, pause covered by -pause-ui-only (PauseUiCheck)");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
