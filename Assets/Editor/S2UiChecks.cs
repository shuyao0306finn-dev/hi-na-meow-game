using UnityEditor;
using UnityEngine;

/// <summary>
/// ADR-001 · S2 验收入口（已退役）。
///
/// 2026-11-25 集成提交把平板五页逐页换成交付 prefab：旧的生成子树
/// （Frame/SupplyPage、Frame/SettingsPage、Frame/UnlocksPage、评价页、排行页）
/// 在装配时被 KitchenGame.NewItems / KitchenGame.SettingsUi / OrderingPage 等销毁，
/// S2UiProbe 依赖的旧节点查找全部失效（最后一次运行停在 SupplyPage 的
/// Row0/RowPlus 上抛 NullReferenceException）。
///
/// 页面级验收改由交付页各自的聚焦冒烟承担：
///   -ordering-buttons-only  订货行、已学清单、按份付款、预留与四种开始/八种平板动作
///   -reviews-ui-only        信箱、评分、照片归属
///   -rankings-ui-only       排行榜交付页
///   -new-items-ui-only      上新页学习/已购禁用
///   -pause-ui-only          暂停菜单交付页
///   -cooking-hud-check      烹饪 HUD 与计时卡
///   -opening-ui-smoke       桌面、五个应用入口、返回桌面、相机与业务暂停
///
/// 因此这里保留入口并明确打出 RETIRED，退出码 0 表示「已退役且替代覆盖存在」，
/// 不再伪装成通过，也不保留必然失败的旧断言。
/// </summary>
public static class S2UiChecks
{
    [MenuItem("Meow Kitchen/M3 · S2 checks (retired)")]
    public static void Run()
    {
        Debug.Log("M3_S2_CHECKS_RETIRED old generated tablet page subtrees removed; " +
            "pages are covered by -ordering-buttons-only, -reviews-ui-only, -rankings-ui-only, " +
            "-new-items-ui-only, -pause-ui-only, -cooking-hud-check and -opening-ui-smoke");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
