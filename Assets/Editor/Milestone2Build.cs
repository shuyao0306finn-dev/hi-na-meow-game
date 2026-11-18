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

    /// <summary>
    /// Q2（判据 V13 的交付侧）：CP2 收口入口。在 CP1 的 16 组之上再产出三样东西——
    /// `build-manifest.json`（commit / 包 SHA256 / 环境 / 判据锚点）、
    /// `replay-index.csv`（证据目录全量索引，含缺件）、`ledger.csv`（72 组台账）。
    /// 缺件一律写"缺"，不写"通过"；包不存在时写"未构建"，不编造 SHA256。
    /// </summary>
    [MenuItem("Meow Kitchen/M2 · Run CP2 checks")]
    public static void RunCP2ChecksMenu() { RunCP2(false); }

    public static void RunCP2Checks() { RunCP2(true); }

    static string DefaultCp2Evidence => Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M2-CP2"));

    static void RunCP2(bool batch)
    {
        string custom = ArgValue("-evidence-dir");
        string dir = string.IsNullOrEmpty(custom) ? DefaultCp2Evidence : Path.GetFullPath(custom);
        Directory.CreateDirectory(dir);
        string startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        int exitCode = ExecuteChecks(dir, startedAt, "M2_CP2_CHECKS");
        WriteLedger(dir);
        WriteManifest(dir, startedAt);
        WriteReplayIndex(dir);
        if (batch) EditorApplication.Exit(exitCode);
    }

    static void Run(bool batch)
    {
        string dir = EvidenceDirectory;
        Directory.CreateDirectory(dir);
        string startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        int exitCode = ExecuteChecks(dir, startedAt, "M2_CP1_CHECKS");
        WriteLedger(dir);
        if (batch) EditorApplication.Exit(exitCode);
    }

    /// <summary>
    /// 逐组跑 + 逐组落盘。用 M2Checks.Run 的回调而不是先跑完再回头找文件：
    /// 回调时 Rows / Artifacts 正好是"这一组自己的"，不会串组。
    /// </summary>
    static int ExecuteChecks(string dir, string startedAt, string logTag)
    {
        var results = new System.Collections.Generic.List<M2GroupResult>();
        M2Checks.Run(delegate(M2Group g)
        {
            results.Add(M2Checks.LastResults[M2Checks.LastResults.Count - 1]);
            if (M2Checks.Rows.Count > 0)
                File.WriteAllText(Path.Combine(dir, g.id + "-cases.csv"), M2Checks.BuildCasesCsv(g.id), new UTF8Encoding(false));
            WriteGroupArtifacts(dir, g.id);
        });

        string summary = M2Checks.Summary(results);
        int fail = M2Checks.FailureCount(results);
        int notImpl = M2Checks.NotImplementedCount(results);
        int exitCode = fail > 0 ? 1 : notImpl > 0 ? 2 : 0;

        File.WriteAllText(Path.Combine(dir, "m2-checks.txt"), BuildReport(results, summary, startedAt, logTag), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "m2-checks.csv"), BuildCsv(results), new UTF8Encoding(false));

        // 给机器读的一行结论：CP1/CP2 的结果文档直接引这条，不再从日志里抠。
        string verdict = exitCode == 0 ? "PASS" : exitCode == 1 ? "FAIL" : "PARTIAL";
        Debug.Log(logTag + "_" + verdict + " " + summary + " -> " + dir);
        if (exitCode == 1) Debug.LogError(logTag + "_FAILED " + summary);
        return exitCode;
    }

    /// <summary>72 组台账：Q1 的"验收清单"落地成 CSV，Q2 的 replay-index 引它。</summary>
    static void WriteLedger(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "ledger.csv"), M2Ledger.BuildCsv(), new UTF8Encoding(false));
        var missing = M2Ledger.MissingIds();
        File.WriteAllText(Path.Combine(dir, "missing.txt"),
            "缺件 " + missing.Count + " 组（不得记为已通过）：\n" + string.Join("\n", missing.ToArray()) + "\n",
            new UTF8Encoding(false));
    }

    static string BuildReport(System.Collections.Generic.List<M2GroupResult> results, string summary, string startedAt, string logTag)
    {
        var sb = new StringBuilder();
        bool cp2 = logTag == "M2_CP2_CHECKS";
        sb.AppendLine(cp2 ? "M2 CP2 分组判据（Milestone2Build.RunCP2Checks）"
                          : "M2 CP1 分组判据（Milestone2Build.RunCP1Checks）");
        if (cp2) sb.AppendLine("口径: 与 CP1 同一套 16 组；CP2 另出 ledger.csv / build-manifest.json / replay-index.csv。");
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
        if (group == "V3") { WriteUnreadArtifacts(dir); return; }
        if (group == "V4") { WritePauseArtifacts(dir); return; }
        if (group == "V5") { WriteSettingsArtifacts(dir); return; }
        if (group == "V6") { WriteUnlockArtifacts(dir); return; }
        if (group == "V7") { WriteSupplyArtifacts(dir); return; }
        if (group == "V8") { WriteEconomyArtifacts(dir); return; }
        if (group == "V9") { WriteRankingArtifacts(dir); return; }
        if (group == "V10") { WriteLayoutArtifacts(dir); return; }
        if (group == "V14") { WriteWashArtifacts(dir); return; }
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

    /// <summary>
    /// U1 / V4：把逐例表与“唯一 Paused 公式”口径一起留档。
    /// 真实输入（Tab / Esc / 失焦）由 pause-input.mp4 承载，这里只落数据层。
    /// </summary>
    static void WritePauseArtifacts(string dir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# V4 暂停取证（U1）");
        sb.AppendLine("Paused = !started || menuOpen || tabletOpen || (!focused && !automated)");
        sb.AppendLine("营业dt = Paused ? 0 : (NaN / +-Infinity / 负值 ? 0 : frameDt)");
        sb.AppendLine("四条营业时钟：待客 waitingTime / 烘饼 bakeTime / 加工 item.progress / 洗碗（随 W1，CP2 补判）");
        sb.AppendLine();
        sb.AppendLine("case,input,expect,actual,verdict");
        foreach (M2Row r in M2Checks.Rows) sb.AppendLine(Join(r.caseId, r.input, r.expect, r.actual, r.verdict));
        File.WriteAllText(Path.Combine(dir, "pause-cases.txt"), sb.ToString(), new UTF8Encoding(false));

        var notes = new StringBuilder();
        foreach (string note in M2Checks.Notes) notes.AppendLine(note);
        if (notes.Length > 0) File.WriteAllText(Path.Combine(dir, "pause-notes.txt"), notes.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// U1 / V5：设置三键、换算表与保留规则。
    /// settings-relaunch.log 里说明：memory-store 重载等价于“退出再启动”，
    /// 真实进程重启的那一次由独立播放器追加（不得用这里的记录冒充）。
    /// </summary>
    static void WriteSettingsArtifacts(string dir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"keys\": {");
        sb.AppendLine("    \"lightsOn\": \"" + LocalSettings.KeyLights + "\",");
        sb.AppendLine("    \"bgmOn\": \"" + LocalSettings.KeyBgm + "\",");
        sb.AppendLine("    \"musicVolume\": \"" + LocalSettings.KeyVolume + "\"");
        sb.AppendLine("  },");
        sb.AppendLine("  \"defaults\": { \"lightsOn\": " + LocalSettings.DefaultLightsOn + ", \"bgmOn\": " + LocalSettings.DefaultBgmOn + ", \"musicVolume\": " + LocalSettings.DefaultMusicVolume + " },");
        sb.AppendLine("  \"volumeMapping\": [ { \"percent\": 0, \"bgmVolume\": 0.0 }, { \"percent\": 60, \"bgmVolume\": 0.6 }, { \"percent\": 100, \"bgmVolume\": 1.0 } ],");
        sb.AppendLine("  \"rules\": [\"BGM 开关只控音乐总线\", \"关键 SFX 不受设置影响\", \"重开回合与退出再启动都保留\", \"单键损坏只回该键默认\"]");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(dir, "settings.json"), sb.ToString(), new UTF8Encoding(false));

        var log = new StringBuilder();
        log.AppendLine("# settings-relaunch：计划口径记录");
        log.AppendLine("mode=memory-store-reload（同一份存储新建 LocalSettings，等价于退出后再启动；真实进程重启待独立播放器取证）");
        foreach (M2Row r in M2Checks.Rows)
            if (r.caseId == "S-defaults" || r.caseId == "S-save-reload" || r.caseId == "S-corrupt-isolated" || r.caseId == "S-vol-60")
                log.AppendLine(Join(r.caseId, r.input, r.expect, r.actual, r.verdict));
        File.WriteAllText(Path.Combine(dir, "settings-relaunch.log"), log.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// E1 / V6：五项教学免费解锁的事件流。只记模型事件，点击与否由 U2 的界面取证。
    /// </summary>
    static void WriteUnlockArtifacts(string dir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# V6 解锁事件（E1，界面取证归 U2）");
        sb.AppendLine("规则：Potato 开局已有；其余五项由王大锤第二单教学免费解锁，扣 0、只执行一次、不增加库存。");
        sb.AppendLine("已解锁再点不产生事件；旧模式下四条命令一律拒绝。");
        sb.AppendLine();
        sb.AppendLine("event-log," + Artifact("UNLOCK-EVENTS"));
        File.WriteAllText(Path.Combine(dir, "unlock-events.csv"), sb.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// E1 / V7：箱子状态转移与库存台账。箱子的可见落点与拾取动画归 E2。
    /// </summary>
    static void WriteSupplyArtifacts(string dir)
    {
        var box = new StringBuilder();
        box.AppendLine("# V7 订货箱事件（E1）");
        box.AppendLine("规则：下单成功当场在 SupplyWindow 固定落点生成箱子（无配送时钟、无 InTransit）；");
        box.AppendLine("对箱短按 F 一次性补货并令箱消失；已有箱未收时再下单整条拒绝且零修改。");
        box.AppendLine();
        box.AppendLine("event-log," + Artifact("BOX-EVENTS"));
        File.WriteAllText(Path.Combine(dir, "box-events.csv"), box.ToString(), new UTF8Encoding(false));

        var ledger = new StringBuilder();
        ledger.AppendLine("# V7 库存台账（原料份数真值）");
        ledger.AppendLine("单位：Stock = 原料份数；箱内包数 × 每包份数 = 入库份数（面粉 4 / 其余 2）。");
        ledger.AppendLine();
        ledger.AppendLine("sku=stock," + Artifact("STOCK-LEDGER"));
        File.WriteAllText(Path.Combine(dir, "stock-ledger.csv"), ledger.ToString(), new UTF8Encoding(false));

        // E2：正式六架逐一取货后的余量（每架各造 1 份，所以取完应为 0）。
        var shelves = new StringBuilder();
        shelves.AppendLine("# E2 正式 active shelf 表实取（六架各空手按 F 一次）");
        shelves.AppendLine("legacy 静态三架表不动（E2 边界①）；Spot 只追加到末尾（边界②）；零工序料不读 stepVerbs[0]（边界③）；奶油 5 份（边界④）。");
        shelves.AppendLine();
        shelves.AppendLine("after-take," + Artifact("SHELF-LEDGER"));
        File.WriteAllText(Path.Combine(dir, "shelf-ledger.csv"), shelves.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// E1 / V8：正式模式六节点与余额不足的拒绝记录。真实键鼠路径由 Q2 的录像承载。
    /// </summary>
    static void WriteEconomyArtifacts(string dir)
    {
        var econ = new StringBuilder();
        econ.AppendLine("# V8 正式模式经济（E1）");
        econ.AppendLine("标准账：200 开局 → 首单收款 300 → 教学免费解锁仍 300 → 首批订货 200 → 第二笔收款 360 → 第三笔收款 600。");
        econ.AppendLine("解锁扣 0（UnlockPrice = 0），首批订货 = 粉/土豆/火腿/肉松/草莓各 1 包 = 100。");
        econ.AppendLine();
        econ.AppendLine("path," + Artifact("ECONOMY"));
        File.WriteAllText(Path.Combine(dir, "economy.csv"), econ.ToString(), new UTF8Encoding(false));

        var bad = new StringBuilder();
        bad.AppendLine("# V8 余额不足拒绝（失败零修改、余额不为负）");
        bad.AppendLine("判定在写入之前统一做：balance >= 总价才扣；不足则整条失败，balance / 库存 / 箱 / 购物车四字段零修改。");
        bad.AppendLine();
        bad.AppendLine("case-detail," + Artifact("INSUFFICIENT-BALANCE"));
        File.WriteAllText(Path.Combine(dir, "insufficient-balance.csv"), bad.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// W1 / V14：洗碗演出的取证。
    /// wash.mp4 必须由真人操作录制，脚本不得合成，所以这里只落可判的数据与待录说明。
    /// </summary>
    static void WriteWashArtifacts(string dir)
    {
        var wash = new StringBuilder();
        wash.AppendLine("# V14 洗碗与无限取盘（W1）");
        wash.AppendLine("冻结口径：2 秒（WashState.Duration）整段演出；演出中再按 F 不叠加、不重置；结束瞬间恰好产出 1 个干净白方盘。");
        wash.AppendLine("暂停：洗碗吃营业 dt，平板 / 菜单 / 失焦期间 dt = 0，故倒计时与烟雾一起冻结，恢复后接着走完。");
        wash.AppendLine("脏盘：水槽内 4 个脏盘是固定场景摆设，不进入模型状态，洗多少次都不变（外观由 S1 的 dirty-plates.png 取证）。");
        wash.AppendLine("交付盘：正式模式交付后空盘不自动回出餐口；旧模式保持原行为（M0/M1 断言不动）。");
        wash.AppendLine();
        wash.AppendLine("summary," + Artifact("WASH-CASES"));
        File.WriteAllText(Path.Combine(dir, "wash-cases.csv"), wash.ToString(), new UTF8Encoding(false));

        var pause = new StringBuilder();
        pause.AppendLine("# V14 暂停口径（与 V4 的洗碗时钟同源）");
        pause.AppendLine("case,expect,note");
        pause.AppendLine("W-pause-frozen,0.500,演出 0.5 秒后暂停 60 秒，进度不动");
        pause.AppendLine("W-pause-no-plate,none,暂停期间不产盘");
        pause.AppendLine("W-pause-not-early,none,恢复后 1.4 秒（合计 1.9）仍不产盘");
        pause.AppendLine("W-pause-finish,Plate,合计 2.0 秒恰好产出一盘");
        pause.AppendLine("W-bad-dt,0.000 / none,NaN、±Infinity、负值都不推进");
        File.WriteAllText(Path.Combine(dir, "wash-pause.csv"), pause.ToString(), new UTF8Encoding(false));

        var todo = new StringBuilder();
        todo.AppendLine("# 待录：wash.mp4");
        todo.AppendLine("必须由真人键鼠录制，禁止脚本合成。录制内容：");
        todo.AppendLine("1. 空手走到洗碗池，短按 F，看到 2 秒烟雾遮挡，散开时手上出现一个干净白方盘；");
        todo.AppendLine("2. 手里拿着碗再按 F，出现提示「先放下手里的东西再洗碗」，碗没被覆盖；");
        todo.AppendLine("3. 连续按 F 10 次（间隔小于 2 秒），确认没有任何一次叠加出第二个盘；");
        todo.AppendLine("4. 洗 20 次后对水槽拍一张特写，确认 4 个脏盘数量 / 外观 / 位置完全没变；");
        todo.AppendLine("5. 演出进行中按 Tab 打开平板、停留 60 秒再关掉，确认烟雾与倒计时都冻住、关掉后接着洗完。");
        File.WriteAllText(Path.Combine(dir, "wash-todo.txt"), todo.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// U2 / V3：未读清除的取证。口径是「画出来几条清几条」，不是「打开评价页就全清」。
    /// unread.mp4 必须真人录制，这里只落可判的数据与待录说明。
    /// </summary>
    static void WriteUnreadArtifacts(string dir)
    {
        var events = new StringBuilder();
        events.AppendLine("# V3 未读事件（U2，可见性收口）");
        events.AppendLine("入口：KitchenModel.MarkReadUpTo(visibleCount) —— drawn 就是这一帧真正画出来的条数。");
        events.AppendLine("打开平板桌面 / 切到设置或订货 / 反复绘制已读条目，都不得清任何未读。");
        events.AppendLine("两层红点共用条件 HasUnreadReviews（任一未读即亮），新交付默认未读所以红点会重新亮。");
        events.AppendLine();
        events.AppendLine("summary," + Artifact("UNREAD-EVENTS"));
        File.WriteAllText(Path.Combine(dir, "unread-events.csv"), events.ToString(), new UTF8Encoding(false));

        var todo = new StringBuilder();
        todo.AppendLine("# 待录：unread.mp4");
        todo.AppendLine("必须由真人键鼠录制，禁止脚本合成。录制内容：");
        todo.AppendLine("1. 交付第一单后右上出现「Tab · 新评价」红点，打开平板但停在桌面，确认红点仍在；");
        todo.AppendLine("2. 切到「上新」「订货」再回来，确认红点仍在（其他软件不清未读）；");
        todo.AppendLine("3. 进「评价」页，看到第一条时红点消失；再交付第二单，红点重新亮；");
        todo.AppendLine("4. 进评价页看到第二条，红点再次消失，未读数归 0。");
        File.WriteAllText(Path.Combine(dir, "unread-todo.txt"), todo.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// U2 / V9：排名与终局两态。reset-and-ranking.csv 与 Q2 的 end-state.png 同源，
    /// 这里先落数据层（交付瞬间 999、两态重开、无下一天）。
    /// </summary>
    static void WriteRankingArtifacts(string dir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# V9 排名与终局两态（U2）");
        sb.AppendLine("规则：第三单交付的瞬间就记第 999 名，不等末款；排名只存本机，不联网比对。");
        sb.AppendLine("AllOrdersDone 只在末款收进钱箱后为真；两态（交付未收 / 已收）各重开一次都回到初始。");
        sb.AppendLine("重开保留音量设置与已保存照片，清空订单 / 余额 / 解锁 / 评价 / 排名。");
        sb.AppendLine();
        sb.AppendLine("summary," + Artifact("RANKING"));
        File.WriteAllText(Path.Combine(dir, "reset-and-ranking.csv"), sb.ToString(), new UTF8Encoding(false));

        var todo = new StringBuilder();
        todo.AppendLine("# 待截：end-state.png");
        todo.AppendLine("1. 第三单交付后（手里空、桌上有待收款）截一张平板「排行」页，显示「本次排名 第 999 名」；");
        todo.AppendLine("2. 收完末款后再截一张，确认排名仍是 999、没有下一天入口。");
        File.WriteAllText(Path.Combine(dir, "end-state-todo.txt"), todo.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// U2 / V10：平板布局的两分辨率与空态 / 灰态。截图必须真人按 F12 或系统截图，
    /// 这里落的是布局表算出的可判数值。
    /// </summary>
    static void WriteLayoutArtifacts(string dir)
    {
        var layout = new StringBuilder();
        layout.AppendLine("# V10 平板布局（U2 / A1b）");
        layout.AppendLine("设计基准 1440×900；缩放取 min(w/1440, h/900)，余量居中。");
        layout.AppendLine("Shell=" + TabletLayout.Shell + "  AppCard=" + TabletLayout.AppCard + "  Back=" + TabletLayout.BackButton);
        layout.AppendLine();
        layout.AppendLine("resolution,scale,offsetX,offsetY,shellFits");
        float[] widths = { 1280f, 1920f, 1440f };
        float[] heights = { 720f, 1080f, 900f };
        for (int i = 0; i < widths.Length; i++)
        {
            layout.AppendLine(Join(widths[i].ToString("0") + "x" + heights[i].ToString("0"),
                TabletLayout.Scale(widths[i], heights[i]).ToString("0.0000"),
                TabletLayout.OffsetX(widths[i], heights[i]).ToString("0.0"),
                TabletLayout.OffsetY(widths[i], heights[i]).ToString("0.0"),
                TabletLayout.FitsOnScreen(TabletLayout.Shell, widths[i], heights[i]).ToString().ToLowerInvariant()));
        }
        File.WriteAllText(Path.Combine(dir, "layout.csv"), layout.ToString(), new UTF8Encoding(false));

        var todo = new StringBuilder();
        todo.AppendLine("# 待截：平板四态（V10）");
        todo.AppendLine("1. 1280×720 与 1920×1080 各截桌面 + 五个软件，确认没有裁切或遮挡；");
        todo.AppendLine("2. 空态：无评价 / 空购物车 / 无待收箱各一张；");
        todo.AppendLine("3. 已购灰态：五项全部学会后截「上新」页，确认勾 +「已购买」+ 按钮置灰（unlock-states.png）；");
        todo.AppendLine("4. 未读态：有 1 条未读时截桌面与评价页各一张。");
        File.WriteAllText(Path.Combine(dir, "layout-todo.txt"), todo.ToString(), new UTF8Encoding(false));
    }

    /// <summary>取 M2Checks.Artifacts 里某个 tag 的内容；缺失时回一句可判的说明，不伪造数值。</summary>
    static string Artifact(string tag)
    {
        foreach (string block in M2Checks.Artifacts)
        {
            int tab = block.IndexOf('\t');
            if (tab < 0) continue;
            if (block.Substring(0, tab) == tag) return block.Substring(tab + 1);
        }
        return "(未记录 " + tag + ")";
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

    /// <summary>
    /// Q2：构建清单。commit、包 SHA256、环境、判据锚点三件套（基线 commit / 工作树 HEAD / 规则源码指纹）。
    /// 包不存在时写 "未构建"，不编造哈希；这是"所有缺件点名"的一部分。
    /// </summary>
    static void WriteManifest(string dir, string startedAt)
    {
        string player = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/第一单试玩_v0.2.1/Windows/MeowKitchen.exe"));
        string sha = File.Exists(player) ? Sha256OfFile(player) : "未构建";
        long bytes = File.Exists(player) ? new FileInfo(player).Length : 0;
        string builtAt = File.Exists(player)
            ? File.GetLastWriteTime(player).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "";

        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"product\": \"" + Js(Application.productName) + "\",");
        sb.AppendLine("  \"productVersion\": \"" + Js(Application.version) + "\",");
        sb.AppendLine("  \"baselineCommit\": \"" + M2Contract.BaselineCommit + "\",");
        sb.AppendLine("  \"baselineVersion\": \"" + M2Contract.BaselineVersion + "\",");
        sb.AppendLine("  \"workingTreeHead\": \"" + Js(ReadGitHead()) + "\",");
        sb.AppendLine("  \"ruleSourceFingerprint\": \"" + Js(RuleSourceFingerprint()) + "\",");
        sb.AppendLine("  \"unityVersion\": \"" + Js(Application.unityVersion) + "\",");
        sb.AppendLine("  \"os\": \"" + Js(SystemInfo.operatingSystem) + "\",");
        sb.AppendLine("  \"gpu\": \"" + Js(SystemInfo.graphicsDeviceName) + "\",");
        sb.AppendLine("  \"graphicsApi\": \"" + Js(SystemInfo.graphicsDeviceType.ToString()) + "\",");
        sb.AppendLine("  \"resolution\": \"" + Screen.width + "x" + Screen.height + "\",");
        // 批处理下 Screen 是编辑器的 640×480 缺省值，不是播放器窗口；这里显式说明，
        // 免得结果文档把 640×480 当成"实际运行分辨率"引用。
        sb.AppendLine("  \"resolutionNote\": \"" + (Application.isBatchMode
            ? "批处理下为编辑器默认值，非播放器窗口分辨率；真实分辨率见 V10 的 layout.csv" : "运行时实际窗口")
            + "\",");        sb.AppendLine("  \"operator\": \"" + Js(Environment.UserName) + "\",");
        sb.AppendLine("  \"startedAt\": \"" + Js(startedAt) + "\",");
        sb.AppendLine("  \"argv\": \"" + Js(string.Join(" ", Environment.GetCommandLineArgs())) + "\",");
        sb.AppendLine("  \"playerPath\": \"" + Js(player) + "\",");
        sb.AppendLine("  \"playerSha256\": \"" + sha + "\",");
        sb.AppendLine("  \"playerBytes\": " + bytes + ",");
        sb.AppendLine("  \"playerBuiltAt\": \"" + Js(builtAt) + "\",");
        sb.AppendLine("  \"ledgerCount\": " + M2Ledger.TotalCount + ",");
        sb.AppendLine("  \"ledgerSamples\": " + M2Ledger.SampleTotal() + ",");
        sb.AppendLine("  \"routes\": { \"legacy\": " + M2Ledger.RouteLegacyStations + ", \"current\": " + M2Ledger.RouteCurrentStations + " },");
        sb.AppendLine("  \"missing\": \"" + Js(string.Join(",", M2Ledger.MissingIds().ToArray())) + "\"");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(dir, "build-manifest.json"), sb.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// Q2：证据索引。遍历本目录下所有文件，给出相对路径 / 字节数 / SHA256。
    /// 索引只列"实际存在的东西"——缺的那几项由 missing.txt 点名，不在这里假装有一行。
    /// </summary>
    static void WriteReplayIndex(string dir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("path,bytes,sha256,kind");
        string[] files;
        try { files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories); }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(dir, "replay-index.csv"),
                "path,bytes,sha256,kind\n" + "\"(读取失败：\" + " + Js(e.GetType().Name) + ")\",0,,\n", new UTF8Encoding(false));
            return;
        }
        Array.Sort(files, StringComparer.Ordinal);
        foreach (string f in files)
        {
            string name = Path.GetFileName(f);
            if (name == "replay-index.csv") continue;
            string rel = f.Substring(dir.Length).TrimStart(Path.DirectorySeparatorChar).Replace('\\', '/');
            string kind = name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ? "video"
                : name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image"
                : name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? "table"
                : name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? "manifest"
                : name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ? "log"
                : "text";
            sb.AppendLine(Join(rel, new FileInfo(f).Length.ToString(), Sha256OfFile(f), kind));
        }
        File.WriteAllText(Path.Combine(dir, "replay-index.csv"), sb.ToString(), new UTF8Encoding(false));
    }

    static string Sha256OfFile(string path)
    {
        try
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return "sha256:" + sb.ToString();
            }
        }
        catch (Exception e) { return "（计算失败：" + e.GetType().Name + "）"; }
    }

    static string Js(string value)
    {
        if (value == null) return "";
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
    }

    /// <summary>
    /// Q1：编辑器侧启动 M2 全量烟测。与 PrototypeBuild.StartPlaySmoke 同一套标记法，
    /// 但用独立的 SessionState 键，两者可以分别跑、互不清除对方的结论。
    /// </summary>
    public static void StartM2Smoke()
    {
        PrototypeBuild.Prepare();
        SessionState.SetBool("MeowKitchen.M2Smoke", true);
        SessionState.SetBool("MeowKitchen.M2SmokeFinished", false);
        EditorApplication.playModeStateChanged -= OnM2PlayState;
        EditorApplication.playModeStateChanged += OnM2PlayState;
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void RestoreM2SmokeHook()
    {
        EditorApplication.playModeStateChanged -= OnM2PlayState;
        EditorApplication.playModeStateChanged += OnM2PlayState;
    }

    static void OnM2PlayState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode
            && SessionState.GetBool("MeowKitchen.M2Smoke", false)
            && SessionState.GetBool("MeowKitchen.M2SmokeFinished", false))
        {
            bool passed = SessionState.GetBool("MeowKitchen.M2SmokePassed", false);
            SessionState.SetBool("MeowKitchen.M2Smoke", false);
            EditorApplication.Exit(passed ? 0 : 1);
        }
    }

    static string BuildCsv(System.Collections.Generic.List<M2GroupResult> results)    {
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
