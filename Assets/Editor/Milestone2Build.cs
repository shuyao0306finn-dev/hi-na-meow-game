using System;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// B0（阶段 0）：M2 的取证入口。与 <see cref="PrototypeBuild"/> 并列，互不干扰：
/// PrototypeBuild 负责"旧模式能跑能打包"，这里负责"M2 分组判据一次跑完并留下可判的原始文本"。
///
/// 用法（阶段 0 已可用，不含任何未实现的行为）：
///   Unity.exe -batchmode -quit -projectPath &lt;工程&gt; -executeMethod Milestone2Build.RunCP1Checks -logFile &lt;日志&gt;
/// 可选：-evidence-dir &lt;目录&gt; 覆盖输出目录（默认 &lt;仓库&gt;/outputs/M2-CP1）。
///
/// 退出码：0 = 全部 PASS；1 = 有 FAIL；2 = 无 FAIL 但仍有 NOT_IMPLEMENTED（阶段 0 的正常结果）。
/// 铁律：未实现的组永远记 NOT_IMPLEMENTED，不会被写进 PASS 行。
/// </summary>
public static class Milestone2Build
{
    /// <summary>与 PrototypeBuild.Output 同级，但不复用它的目录：M2 证据不能混进 v0.2.1 的验证记录。</summary>
    static string DefaultEvidence => Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M2-CP1"));

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static string EvidenceDirectory
    {
        get { string custom = ArgValue("-evidence-dir"); return string.IsNullOrEmpty(custom) ? DefaultEvidence : Path.GetFullPath(custom); }
    }

    [MenuItem("Meow Kitchen/M2 · Run CP1 checks")]
    public static void RunCP1ChecksMenu() { Run(false); }

    /// <summary>-executeMethod 入口。批处理下必须自己决定退出码，否则 Unity 永远返回 0。</summary>
    public static void RunCP1Checks() { Run(true); }

    static void Run(bool batch)
    {
        string dir = EvidenceDirectory;
        Directory.CreateDirectory(dir);
        string startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        System.Collections.Generic.List<M2GroupResult> results = new System.Collections.Generic.List<M2GroupResult>();
        // 逐组跑：每组跑完就把它自己的逐例证据落成 <组>-cases.csv，失败时也能留下前一组的数据。
        foreach (M2Group g in M2Checks.Groups())
        {
            M2Checks.ClearRows();
            results.Add(M2Checks.RunOne(g));
            if (M2Checks.Rows.Count > 0)
                File.WriteAllText(Path.Combine(dir, g.id + "-cases.csv"), BuildCasesCsv(g.id), new UTF8Encoding(false));
            WriteGroupArtifacts(dir, g.id);
        }
        string summary = M2Checks.Summary(results);
        int fail = M2Checks.FailureCount(results);
        int notImpl = M2Checks.NotImplementedCount(results);
        int exitCode = fail > 0 ? 1 : notImpl > 0 ? 2 : 0;

        File.WriteAllText(Path.Combine(dir, "m2-checks.txt"), BuildReport(results, summary, startedAt), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "m2-checks.csv"), BuildCsv(results), new UTF8Encoding(false));

        // 给机器读的一行结论：CP1/CP2 的结果文档直接引这条，不再从日志里抠。
        string verdict = exitCode == 0 ? "PASS" : exitCode == 1 ? "FAIL" : "PARTIAL";
        Debug.Log("M2_CP1_CHECKS_" + verdict + " " + summary + " -> " + dir);
        if (exitCode == 1) Debug.LogError("M2_CP1_CHECKS_FAILED " + summary);

        if (batch) EditorApplication.Exit(exitCode);
    }

    static string BuildReport(System.Collections.Generic.List<M2GroupResult> results, string summary, string startedAt)
    {
        var sb = new StringBuilder();
        sb.AppendLine("M2 CP1 分组判据（Milestone2Build.RunCP1Checks）");
        sb.AppendLine("结论: " + (M2Checks.FailureCount(results) == 0 && M2Checks.NotImplementedCount(results) == 0 ? "PASS"
            : M2Checks.FailureCount(results) > 0 ? "FAIL" : "PARTIAL（仍有未实现组）"));
        sb.AppendLine("统计: " + summary);
        sb.AppendLine("基线commit: " + M2Contract.BaselineCommit);
        sb.AppendLine("基线版本: " + M2Contract.BaselineVersion);
        sb.AppendLine("工作树HEAD: " + ReadGitHead());
        sb.AppendLine("规则源码指纹: " + RuleSourceFingerprint());
        sb.AppendLine("产品版本: " + Application.version + " / " + Application.productName);
        sb.AppendLine("Unity: " + Application.unityVersion + "  OS: " + SystemInfo.operatingSystem + "  GPU: " + SystemInfo.graphicsDeviceName);
        sb.AppendLine("开始时间: " + startedAt);
        sb.AppendLine("argv: " + string.Join(" ", Environment.GetCommandLineArgs()));
        sb.AppendLine();
        sb.AppendLine("id\tstatus\towner\t判据\t标题\tdetail");
        foreach (M2GroupResult r in results)
            sb.AppendLine(r.id + "\t" + r.status + "\t" + r.owner + "\t" + r.judgment + "\t" + r.title + "\t" + r.detail);
        sb.AppendLine();
        sb.AppendLine("说明: NOT_IMPLEMENTED 表示该判据的收口任务尚未交付，不代表通过，也不代表失败。");
        sb.AppendLine("说明: 本文件是自动取证，不能替代真人输入录像；V8/V10–V12 仍须 CP2 的真人或场景材料。");
        return sb.ToString();
    }

    /// <summary>
    /// B1 起：分组专属的补充材料。命名与 evidence/README.md §3 的材料表对齐，
    /// 便于 CP1 结果文档直接按文件名引用，而不是"从日志里抠一句"。
    /// </summary>
    static void WriteGroupArtifacts(string dir, string group)
    {
        if (group == "V2") { WriteReviewArtifacts(dir); return; }
        if (group != "V1") return;
        File.WriteAllText(Path.Combine(dir, "comments.txt"),
            "V1 评论拼装（主句 焦 > 错 > 等 > 好；复合失误只追加事实句）\n" + string.Join("\n", M2Checks.Notes.ToArray()),
            new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "matching.txt"),
            "V1 匹配规则\n" +
            "① 合法交付：白方盘 + 饼数等于订单 + 每份已对折（数量 / 折叠不合法直接拒收，不产生评价与款项）。\n" +
            "② 匹配：两侧「每饼配料计数多重集」做一一对应（回溯），不是按下标逐份绑定。\n" +
            "③ 两饼位置互换、饼内料序倒置不扣分；缺料 / 多料 / 重复料一律错配。\n" +
            "④ 每份实际饼只能被使用一次（M-twin-ok / M-twin-once 两条用例专门守这一点）。\n" +
            "逐例证据见 V1-cases.csv；24 组合见 score-matrix.csv。\n",
            new UTF8Encoding(false));
        // score-matrix.csv：只留 24 个组合格，方便与冻结点①的 5/3/2/2/4/2/1/1 逐格对照。
        var sb = new StringBuilder();
        sb.AppendLine("order,combo,expect,actual,verdict");
        foreach (M2Row r in M2Checks.Rows)
        {
            if (!r.caseId.StartsWith("S")) continue;
            int dash = r.caseId.IndexOf('-');
            sb.AppendLine(Join(r.caseId.Substring(1, dash - 1), r.caseId.Substring(dash + 1), r.expect, r.actual, r.verdict));
        }
        File.WriteAllText(Path.Combine(dir, "score-matrix.csv"), sb.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// B2 起：评价快照与平均星的材料。命名与 evidence/README.md §3 的 person1/B2 行对齐：
    /// review-history.json 一行一条快照，average.csv 是“条数,平均显示值”。
    /// </summary>
    static void WriteReviewArtifacts(string dir)
    {
        string json = "", average = "";
        foreach (string block in M2Checks.Artifacts)
        {
            int tab = block.IndexOf('\t');
            if (tab < 0) continue;
            string tag = block.Substring(0, tab);
            string body = block.Substring(tab + 1);
            if (tag == "REVIEW-JSON") json = body;
            else if (tag == "AVERAGE") average = body;
        }
        File.WriteAllText(Path.Combine(dir, "review-history.json"), json + (json.Length > 0 ? "\n" : ""), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "average.csv"),
            "count,average\n" + average + (average.Length > 0 ? "\n" : ""), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "read-commands.txt"),
            "V2 已读命令（数据与事件层，可见性判定归 U2）\n" +
            "① 唯一写已读入口 MarkReviewRead(reviewId)；不存在或已读返回 false，且不改动其他条目。\n" +
            "② 新交付条目默认未读，因此“全读后再交付一条”红点重新亮（R-relight）。\n" +
            "③ 打开桌面 / 其他软件 / 反复绘制不得调用 MarkReviewRead；那只由 U2 在条目实际可见时触发。\n" +
            "④ 重开清空条目并换回合 ID，reviewId = 回合ID + orderId 因此不会与上一轮混同。\n" +
            "逐例证据见 V2-cases.csv；快照见 review-history.json；平均星见 average.csv。\n",
            new UTF8Encoding(false));
    }

    /// <summary>B1 起：逐例证据（组 / 用例 / 输入 / 期望 / 实际 / 判定），供判据文档直接引用。</summary>
    static string BuildCasesCsv(string group)
    {
        var sb = new StringBuilder();
        sb.AppendLine("group,case,input,expect,actual,verdict");
        foreach (M2Row r in M2Checks.Rows)
            if (r.group == group) sb.AppendLine(Join(r.group, r.caseId, r.input, r.expect, r.actual, r.verdict));
        return sb.ToString();
    }

    static string BuildCsv(System.Collections.Generic.List<M2GroupResult> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine("group,status,owner,judgment,title,detail");
        foreach (M2GroupResult r in results)
            sb.AppendLine(Join(r.id, r.status, r.owner, r.judgment, r.title, r.detail));
        return sb.ToString();
    }

    static string Join(params string[] cells)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < cells.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Quote(cells[i]));
        }
        return sb.ToString();
    }

    static string Quote(string value)
    {
        string v = value == null ? "" : value.Replace("\r", " ").Replace("\n", " ");
        if (v.IndexOf(',') < 0 && v.IndexOf('"') < 0) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }

    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }

    /// <summary>活的工作树 HEAD（可能是别的分支）；基线 commit 才是判据锚点，两者都记下来。</summary>
    static string ReadGitHead()
    {
        try
        {
            string head = Path.Combine(ProjectRoot, ".git", "HEAD");
            if (!File.Exists(head)) return "（无 .git/HEAD）";
            string text = File.ReadAllText(head).Trim();
            const string RefPrefix = "ref: ";
            if (!text.StartsWith(RefPrefix, StringComparison.Ordinal)) return text;
            string refPath = Path.Combine(ProjectRoot, ".git", text.Substring(RefPrefix.Length).Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(refPath) ? File.ReadAllText(refPath).Trim() + " (" + text.Substring(RefPrefix.Length) + ")" : text;
        }
        catch (Exception e) { return "（读取失败：" + e.GetType().Name + "）"; }
    }

    /// <summary>
    /// 规则源码指纹：把决定判据结果的那几个文件按固定顺序拼起来算 SHA256。
    /// 作用是不靠 commit 号也能判定"这次 PASS 到底验的是哪一版规则"——改了任何一条规则文件，指纹必然变。
    /// 取 docs 之外的最小集合：模型、世界、检查、以及本文件与 M2Checks。
    /// </summary>
    static string RuleSourceFingerprint()
    {
        string[] files =
        {
            "Assets/Scripts/KitchenModel.cs",
            "Assets/Scripts/KitchenChecks.cs",
            "Assets/Scripts/M2Checks.cs",
            "Assets/Editor/Milestone2Build.cs",
        };
        try
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var buffer = new MemoryStream();
                foreach (string rel in files)
                {
                    string full = Path.Combine(ProjectRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                    byte[] body = File.Exists(full) ? File.ReadAllBytes(full) : Encoding.UTF8.GetBytes("<missing>");
                    byte[] name = Encoding.UTF8.GetBytes(rel + "\n");
                    buffer.Write(name, 0, name.Length);
                    buffer.Write(body, 0, body.Length);
                    buffer.WriteByte((byte)'\n');
                }
                buffer.Position = 0;
                byte[] hash = sha.ComputeHash(buffer);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return "sha256:" + sb.ToString();
            }
        }
        catch (Exception e) { return "（计算失败：" + e.GetType().Name + "）"; }
    }
}
