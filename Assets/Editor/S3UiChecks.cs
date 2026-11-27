using UnityEditor;
using UnityEngine;

/// <summary>
/// ADR-001 · S3 验收入口（已退役）。
///
/// 原 S3 探针验证的是 2026-11 早期的生成式烹饪 HUD（HudView + HudLayout 的行/火候轨道），
/// 该实现已由厨房内实体化的烹饪 HUD 取代：生产流程按设计不再实例化 HudView，
/// 由 Assets/Scripts/KitchenGame.CookingHudCheck.cs 断言「生产里没有旧 HUD 实例」，
/// 新 HUD 的交互、火候轨道与投影改由以下入口覆盖：
///   · -cooking-hud-check           （KitchenGame.CookingHudCheck）
///   · KitchenAudioChecks.StartPlayVerification -cooking-hud-check
///   · KitchenGame.BakingTimerCheck （煎锅实时秒数轨道）
///   · M3UiScreensChecks            （平板/设置/开场等截图级屏幕契约）
/// 因此 S3 不再有可断言的旧界面，保留显式 RETIRED 标记而不是伪造通过。
/// </summary>
public static class S3UiChecks
{
    [MenuItem("Meow Kitchen/M3 · S3 checks (retired)")]
    public static void Run()
    {
        Debug.Log("M3_S3_CHECKS_RETIRED old generated HudView/HudLayout removed; " +
                  "cooking HUD is covered by -cooking-hud-check, BakingTimerCheck and M3UiScreensChecks");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
