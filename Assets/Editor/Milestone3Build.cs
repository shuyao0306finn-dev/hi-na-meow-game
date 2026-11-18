using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M3 / ADR-001 的 UI 迁移段取证入口，与 <see cref="Milestone2Build"/> 并列、互不干扰。
///
/// 为什么单独开一个入口而不是加进 M2Checks：`M2Checks.cs` 在规则源码指纹里
/// （`Milestone2Build.RuleSourceFingerprint`），往里加 UI 用例会让 M2 的指纹无谓变化，
/// 而 M2 的规则一行没改。UI 迁移段自己带证据目录 `outputs/M3-S0.5`。
///
/// 用法：
///   Unity.exe -batchmode -quit -projectPath &lt;工程&gt; -executeMethod Milestone3Build.RunS05Checks -logFile &lt;日志&gt;
/// 可选：-evidence-dir &lt;目录&gt;
///
/// 退出码：0 = 全部 PASS；1 = 有 FAIL。
/// </summary>
public static class Milestone3Build
{
    static string DefaultS05Evidence => Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S0.5"));

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static string EvidenceDirectory
    {
        get { string custom = ArgValue("-evidence-dir"); return string.IsNullOrEmpty(custom) ? DefaultS05Evidence : Path.GetFullPath(custom); }
    }

    [MenuItem("Meow Kitchen/M3 · Run S0.5 checks")]
    static void RunS05ChecksMenu() { RunS05(false); }

    public static void RunS05Checks() { RunS05(true); }

    sealed class Row
    {
        public string caseId, input, expect, actual, verdict;
    }

    static readonly List<Row> rows = new List<Row>();

    static void Case(string caseId, string input, object expect, object actual)
    {
        string e = Convert.ToString(expect, CultureInfo.InvariantCulture);
        string a = Convert.ToString(actual, CultureInfo.InvariantCulture);
        rows.Add(new Row { caseId = caseId, input = input, expect = e, actual = a, verdict = e == a ? "PASS" : "FAIL" });
    }

    static void RunS05(bool batch)
    {
        string dir = EvidenceDirectory;
        Directory.CreateDirectory(dir);
        string startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        rows.Clear();

        int exitCode;
        try
        {
            CommandCases();
            CursorCases();
            exitCode = 0;
            foreach (Row r in rows) if (r.verdict == "FAIL") exitCode = 1;
        }
        catch (Exception e)
        {
            rows.Add(new Row { caseId = "EXCEPTION", input = "", expect = "无异常", actual = e.GetType().Name + ": " + e.Message, verdict = "FAIL" });
            exitCode = 1;
        }

        int pass = 0, fail = 0;
        foreach (Row r in rows) { if (r.verdict == "PASS") pass++; else fail++; }

        // 两条不构成逐例断言、但必须落纸的事实：命令集与设计基准。
        string facts =
            "命令集: " + string.Join(" / ", Enum.GetNames(typeof(M3UiCommand))) + "\n" +
            "命令数: " + Enum.GetValues(typeof(M3UiCommand)).Length + "\n" +
            "设置命令: 0 条（负责人 2026-11-18 裁定 I-44：设置页直调 public setter，豁免在 ADR §2 约束 3）\n" +
            "光标公式: locked = !automated && started && !menuOpen && !tabletOpen && focused && !rightButtonHeld\n" +
            "白 sprite: " + WhiteSpriteState() + "\n";

        File.WriteAllText(Path.Combine(dir, "s05-checks.txt"), BuildReport(dir, startedAt, pass, fail, exitCode, facts), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "s05-checks.csv"), BuildCsv(), new UTF8Encoding(false));
        Debug.Log("M3_S05_CHECKS_" + (exitCode == 0 ? "PASS" : "FAIL") + " pass=" + pass + " fail=" + fail + " total=" + rows.Count + " -> " + dir);
        if (batch) EditorApplication.Exit(exitCode);
    }

    /// <summary>1×1 白 sprite 是否真能按路径加载到 —— 这是 `I-22` 的落地证据。</summary>
    static string WhiteSpriteState()
    {
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/White.png");
        if (s == null) return "未找到 Assets/Resources/UI/White.png（uGUI 的 Image 将无法显示纯色块）";
        return "Assets/Resources/UI/White.png 可加载，rect=" + s.rect.width + "x" + s.rect.height + "，pixelsPerUnit=" + s.pixelsPerUnit;
    }

    /// <summary>五条命令 × 关键状态。拒收必须返回 false 且（由实现保证）无副作用。</summary>
    static void CommandCases()
    {
        // 开场页：只有「开始营业」与「退出」可用
        var opening = new UiCommandState { started = false, menuOpen = false, tabletOpen = false, confirmRestart = false, automated = false };
        Case("C-start-at-opening", "opening / StartShift", true, UiCommandRules.Accepts(M3UiCommand.StartShift, opening));
        Case("C-resume-at-opening", "opening / ResumeShift", false, UiCommandRules.Accepts(M3UiCommand.ResumeShift, opening));
        Case("C-close-at-opening", "opening / CloseTablet", false, UiCommandRules.Accepts(M3UiCommand.CloseTablet, opening));
        Case("C-restart-at-opening", "opening / ConfirmRestart", false, UiCommandRules.Accepts(M3UiCommand.ConfirmRestart, opening));
        Case("C-quit-at-opening", "opening / Quit", true, UiCommandRules.Accepts(M3UiCommand.Quit, opening));

        // 正常营业中：五条里有三条都不该受理
        var playing = new UiCommandState { started = true, menuOpen = false, tabletOpen = false, confirmRestart = false, automated = false };
        Case("C-start-while-playing", "playing / StartShift", false, UiCommandRules.Accepts(M3UiCommand.StartShift, playing));
        Case("C-resume-while-playing", "playing / ResumeShift", false, UiCommandRules.Accepts(M3UiCommand.ResumeShift, playing));
        Case("C-close-while-playing", "playing / CloseTablet", false, UiCommandRules.Accepts(M3UiCommand.CloseTablet, playing));
        Case("C-restart-while-playing", "playing / ConfirmRestart", false, UiCommandRules.Accepts(M3UiCommand.ConfirmRestart, playing));

        // 暂停菜单打开（未进入重开确认态）
        var menu = new UiCommandState { started = true, menuOpen = true, tabletOpen = false, confirmRestart = false, automated = false };
        Case("C-resume-in-menu", "menu / ResumeShift", true, UiCommandRules.Accepts(M3UiCommand.ResumeShift, menu));
        Case("C-restart-in-menu-not-confirmed", "menu / ConfirmRestart", false, UiCommandRules.Accepts(M3UiCommand.ConfirmRestart, menu));
        Case("C-close-in-menu", "menu / CloseTablet", false, UiCommandRules.Accepts(M3UiCommand.CloseTablet, menu));

        // 重开确认态：继续营业被拒（避免"继续"与"确认重开"同帧都受理）
        var confirm = new UiCommandState { started = true, menuOpen = true, tabletOpen = false, confirmRestart = true, automated = false };
        Case("C-restart-confirmed", "confirm / ConfirmRestart", true, UiCommandRules.Accepts(M3UiCommand.ConfirmRestart, confirm));
        Case("C-resume-in-confirm", "confirm / ResumeShift", false, UiCommandRules.Accepts(M3UiCommand.ResumeShift, confirm));

        // 平板打开：Esc / Tab 都可以关它
        var tablet = new UiCommandState { started = true, menuOpen = false, tabletOpen = true, confirmRestart = false, automated = false };
        Case("C-close-tablet", "tablet / CloseTablet", true, UiCommandRules.Accepts(M3UiCommand.CloseTablet, tablet));
        Case("C-resume-tablet", "tablet / ResumeShift", false, UiCommandRules.Accepts(M3UiCommand.ResumeShift, tablet));

        // 冒烟模式：光标不锁，但命令受理判据与自动与否无关
        var auto = new UiCommandState { started = true, menuOpen = false, tabletOpen = false, confirmRestart = false, automated = true };
        Case("C-start-while-automated", "automated / StartShift", false, UiCommandRules.Accepts(M3UiCommand.StartShift, auto));
        Case("C-quit-while-automated", "automated / Quit", true, UiCommandRules.Accepts(M3UiCommand.Quit, auto));

        // 未定义的枚举值一律拒收，不抛异常
        Case("C-undefined-command", "(M3UiCommand)99 / Accepts", false, UiCommandRules.Accepts((M3UiCommand)99, playing));
    }

    /// <summary>光标六项短路逐一断言：任一项为真就必须解锁，全否才锁。</summary>
    static void CursorCases()
    {
        var lockAll = new UiCursorState { started = true, menuOpen = false, tabletOpen = false, focused = true, automated = false, rightButtonHeld = false };
        Case("K-lock-when-playing", "playing", true, UiCommandRules.CursorShouldLock(lockAll));

        Case("K-opening", "!started", false, UiCommandRules.CursorShouldLock(new UiCursorState { started = false, focused = true }));
        Case("K-menu", "menuOpen", false, UiCommandRules.CursorShouldLock(new UiCursorState { started = true, menuOpen = true, focused = true }));
        Case("K-tablet", "tabletOpen", false, UiCommandRules.CursorShouldLock(new UiCursorState { started = true, tabletOpen = true, focused = true }));
        Case("K-unfocused", "!focused", false, UiCommandRules.CursorShouldLock(new UiCursorState { started = true, focused = false }));
        Case("K-automated", "automated", false, UiCommandRules.CursorShouldLock(new UiCursorState { started = true, focused = true, automated = true }));
        Case("K-right-button", "rightButtonHeld", false, UiCommandRules.CursorShouldLock(new UiCursorState { started = true, focused = true, rightButtonHeld = true }));

        // 多源叠加：任一为真即解锁，不会因为"另一个条件都满足"而反锁回去
        Case("K-stacked", "menuOpen+tablet+unfocused",
            false, UiCommandRules.CursorShouldLock(new UiCursorState { started = true, menuOpen = true, tabletOpen = true, focused = false }));
    }

    static string BuildReport(string dir, string startedAt, int pass, int fail, int exitCode, string facts)
    {
        var sb = new StringBuilder();
        sb.AppendLine("M3 S0.5 命令层自检（Milestone3Build.RunS05Checks）");
        sb.AppendLine("口径: 只判纯函数 UiCommandRules，不启动播放模式、不碰光标与场景。");
        sb.AppendLine("结论: " + (exitCode == 0 ? "PASS" : "FAIL"));
        sb.AppendLine("统计: pass=" + pass + " fail=" + fail + " total=" + rows.Count);
        sb.AppendLine("基线commit: " + M2Contract.BaselineCommit);
        sb.AppendLine("工作树HEAD: " + ReadGitHeadSafe());
        sb.AppendLine("Unity: " + Application.unityVersion + "  OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("开始时间: " + startedAt);
        sb.AppendLine("argv: " + string.Join(" ", Environment.GetCommandLineArgs()));
        sb.AppendLine();
        sb.AppendLine("## 命令层与光标公式");
        sb.Append(facts);
        sb.AppendLine();
        sb.AppendLine("## 逐例");
        sb.AppendLine("caseId\tinput\texpect\tactual\tverdict");
        foreach (Row r in rows) sb.AppendLine(r.caseId + "\t" + r.input + "\t" + r.expect + "\t" + r.actual + "\t" + r.verdict);
        sb.AppendLine();
        sb.AppendLine("说明: 本文件只证明「命令受理判据」与「光标判据」是纯函数且逐例正确。");
        sb.AppendLine("说明: 真实按钮能否点中、关页后光标是否恢复，属 ADR §11 的 M-01/M-02，须人工过一遍。");
        return sb.ToString();
    }

    static string BuildCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("caseId,input,expect,actual,verdict");
        foreach (Row r in rows)
            sb.AppendLine(Csv(r.caseId) + "," + Csv(r.input) + "," + Csv(r.expect) + "," + Csv(r.actual) + "," + r.verdict);
        return sb.ToString();
    }

    static string Csv(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; }

    /// <summary>只读 git HEAD，失败不抛 —— 取证入口不能因为 git 不在 PATH 就整段失败。</summary>
    static string ReadGitHeadSafe()
    {
        try
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var psi = new System.Diagnostics.ProcessStartInfo("git", "rev-parse HEAD")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string outText = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(5000);
                return string.IsNullOrEmpty(outText) ? "(git 不可用)" : outText;
            }
        }
        catch (Exception e) { return "(git 不可用：" + e.GetType().Name + ")"; }
    }
}
