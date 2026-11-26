using System;
using System.Collections.Generic;
using System.Text;

namespace MeowKitchen
{
    /// <summary>
    /// Q1（判据 V13）：72 组用例台账。它是"验收清单"的唯一真源——
    /// 逐例 CSV（&lt;组&gt;-cases.csv）说明每一条自动检查的实际结果，
    /// 本台账说明「哪 72 组、每组由谁、用哪种方式、证据落在哪、现在还缺什么」。
    ///
    /// 三条铁律（对应 Q1 的边界）：
    /// ① 原 25 与新增必须分段，不许混成一个 72 行的大表糊过去——M1 断言是 M0 之上冻结的，
    ///    新增组一条不过不代表原 25 条回归；
    /// ② 子样本要写出来（24 个评分格、9 个等待边界……），只写"通过"就是掩盖少跑；
    /// ③ 旧 18 工位与新 23 工位是两条 route，分开记，不许拿 23 的结果给 18 背书。
    ///
    /// 这里只放名单与静态事实，不放"已通过"——status 由执行侧决定，缺件一律写 missing。
    /// </summary>
    public sealed class M2LedgerRow
    {
        /// <summary>原 25 组分段名。</summary>
        public const string FamilyLegacy = "原25";
        /// <summary>M1 补强 12 组分段名。</summary>
        public const string FamilyDefense = "M1补强12";
        /// <summary>本期新增 35 组分段名。</summary>
        public const string FamilyCurrent = "本期35";

        public string id;        // L01..L25 / M1-R01..R12 / M2-S01..
        public string family;    // 上面三个分段名
        public string title;
        public string execKind;  // data / scene / input / human / delivery
        public string mode;      // legacy / economy / both
        public int samples;      // 子样本数（1 表示单点）
        public string group;     // 对应的 V 码；"-" 表示纯人工结论
        public string owner;     // 责任任务
        public string evidence;  // evidence/ 下的相对路径；空表示尚无落点
        public string status;    // automated / manual / missing
    }

    public static class M2Ledger
    {
        public const int LegacyCount = 25;
        public const int DefenseCount = 12;
        public const int CurrentCount = 35;
        public const int TotalCount = LegacyCount + DefenseCount + CurrentCount; // 72

        /// <summary>旧 18 工位 route 与新 23 工位 route 的样本数（V13 要求分开记）。</summary>
        public const int RouteLegacyStations = 18;
        public const int RouteCurrentStations = 23;

        static M2LedgerRow Row(string id, string family, string title, string execKind, string mode,
            int samples, string group, string owner, string evidence, string status)
        {
            return new M2LedgerRow
            {
                id = id, family = family, title = title, execKind = execKind, mode = mode,
                samples = samples, group = group, owner = owner,
                evidence = evidence, status = status
            };
        }

        static List<M2LedgerRow> rows;

        public static List<M2LedgerRow> Rows()
        {
            if (rows != null) return rows;
            rows = new List<M2LedgerRow>();
            rows.AddRange(LegacyRows());
            rows.AddRange(DefenseRows());
            rows.AddRange(CurrentRows());
            return rows;
        }

        /// <summary>原 25 组：M0/M1 冻结，由 V0a 的标签逐一锁住；独立播放器复跑同名材料。</summary>
        static IEnumerable<M2LedgerRow> LegacyRows()
        {
            const string L = M2LedgerRow.FamilyLegacy;
            const string P = "CP1/person1-program/B1/legacy-player";
            string[] titles =
            {
                "锅外加工2秒、中断保留、原料只扣一次",
                "烘饼时间不变、出锅先拿在手上、不自动放桌",
                "手上、桌上、地上散饼均不能加料或对折",
                "先装盘再2秒加料与对折、未对折不可交付、正常收款一次",
                "盘子可移动，是否盘内决定能否加工，跟台子无关",
                "焦饼错料仍可交付并得到对应评价",
                "暂停冻结、24秒焦、32秒火、灭火2秒恢复",
                "满锅和满盘不吞掉手持食物",
                "久等反馈与重开清理桌面、盘内和地面状态",
                "加料锁第一份未对折饼、重复加料只提醒不拦",
                "D-G01 单订单等价：5星、200→300、不重复入账",
                "D-G02 秒数来自配置而非硬编码",
                "D-G03 单订单判定等价：一份土豆丝仍是正确答案",
                "D-G04 焦饼封顶2星（分档改造前不变）",
                "D-G05 暂停同时冻结营业与烘饼计时",
                "D-G06 出锅仍进手、不落桌",
                "D-G07 散饼（含新料在手）仍不可加料与对折",
                "D-N02 六种食材各有拿到→加工→成品形态的完整路径",
                "D-N05 八次标准加料一局内完成且不缺料",
                "D-N01 三单串行金额 100/160/240，收钱后才进下一单",
                "D-N03 同一份饼重复加同种料判错配",
                "D-N04 ORDER-03 两饼同盘可交、一份或三份拒交",
                "D-G08 订单序列回 ORDER-01、钱与桌面清空",
                "D-G09 三单全部完成后 Finished 为真且无下一天入口",
                "D2c 评价跟随刚交付那单，收钱后不挂到下一位顾客名下",
            };
            for (int i = 0; i < titles.Length; i++)
            {
                string id = "L" + (i + 1).ToString("00");
                yield return Row(id, L, titles[i], "data", "legacy", 1, "V0a", "B0", P + "/规则检查.txt", "automated");
            }
        }

        /// <summary>
        /// M1 补强 12 组：V0b 双轨与 Eigen 断言；R10 是唯一同时覆盖 18 / 23 两条 route 的组，
        /// 所以它的 samples 写 2（两条 route 各算一个样本），不是 1。
        /// </summary>
        static IEnumerable<M2LedgerRow> DefenseRows()
        {
            const string D = M2LedgerRow.FamilyDefense;
            const string P = "CP2/person1-program/Q1";
            yield return Row("M1-R01", D, "加工中断保留进度、2 秒完成一次、原料只扣一次", "data", "legacy", 6, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R02", D, "16 熟 / 24 焦 / 32 火与取出阶段", "data", "legacy", 6, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R03", D, "加料锁第一份未折饼、重复只提醒、散饼拒加料拒对折", "data", "legacy", 4, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R04", D, "满锅满盘不吞物、ORDER-03 数量不符拒交且保引用", "data", "legacy", 5, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R05", D, "三步结算：交付 / 收钱 / 招呼各自的状态与金额", "data", "legacy", 5, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R06", D, "订单台账与配置秒数（改 processingSeconds 不影响台账）", "data", "legacy", 4, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R07", D, "评分与评论语义不变、原价不倒扣、rated 跟随刚交单", "data", "legacy", 4, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R08", D, "四营业钟同冻、叠加暂停源逐个解除、不补暂停时长", "input", "both", 5, "V4", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R09", D, "重开清回合、设置与解锁数据分离", "data", "both", 5, "V0b", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R10", D, "18 / 23 两条工位 route 各自可达（选中距离 2.59 / 2.61 米）", "scene", "both", 2, "V7", "Q1", P + "/camera-route.csv", "automated");
            yield return Row("M1-R11", D, "取放不吞物、地面安全位、对箱手不空被拒", "input", "both", 5, "V7", "Q1", P + "/m1-defense.csv", "automated");
            yield return Row("M1-R12", D, "双轨与构建：旧三架仍 3、旧 18 与 700 预期、版本 / manifest / GUID", "delivery", "both", 4, "V0b", "Q1", P + "/m1-defense.csv", "automated");
        }

        /// <summary>本期新增 35 组：逐条挂到主文档的 16 条判据上，人工项不算 automated。</summary>
        static IEnumerable<M2LedgerRow> CurrentRows()
        {
            const string C = M2LedgerRow.FamilyCurrent;
            const string P = "CP2";

            yield return Row("M2-S01", C, "评分 8 组合 × 3 单 = 24 子样本，星值与文案逐格比对", "data", "legacy", 24, "V1", "B1", P + "/person1-program/B1/score-matrix.csv", "automated");
            yield return Row("M2-S02", C, "三单等待阈值 −0.01 / 0 / +0.01 与非法等待值", "data", "legacy", 13, "V1", "B1", P + "/person1-program/B1/V1-cases.csv", "automated");
            yield return Row("M2-S03", C, "双饼一一匹配：互换、料序倒置、缺料、多料、重复、同料双饼", "data", "legacy", 7, "V1", "B1", P + "/person1-program/B1/matching.txt", "automated");
            yield return Row("M2-S04", C, "合法失误仍可交付、只生 1 条评价、非法盘无评无钱", "data", "legacy", 6, "V1", "B1", P + "/person1-program/B1/V1-cases.csv", "automated");

            yield return Row("M2-R01", C, "每条交付恰 1 条评价、清盘前深拷贝", "data", "legacy", 4, "V2", "B2", P + "/person1-program/B2/V2-cases.csv", "automated");
            yield return Row("M2-R02", C, "平均星 0→1→2→3 条与中点 AwayFromZero", "data", "legacy", 7, "V2", "B2", P + "/person1-program/B2/average.csv", "automated");
            yield return Row("M2-R03", C, "稳定 reviewId / 顾客 ID / 照片键 / 评论快照", "data", "legacy", 6, "V2", "B2", P + "/person1-program/B2/review-history.json", "automated");
            yield return Row("M2-R04", C, "已读命令：只有实际显示才清、未知 ID 返回 false、不误清他条", "input", "legacy", 7, "V3", "U2", P + "/person1-program/U2/unread-events.csv", "automated");
            yield return Row("M2-R05", C, "三顾客姓名 / 头像 / 照片键与店铺配置一一对应", "human", "both", 3, "V10", "A1b", P + "/person3-ui/A2/review-photos.png", "manual");

            yield return Row("M2-U01", C, "五软件固定、Desktop 不算第六、未来项禁用", "input", "both", 5, "V4", "U1", P + "/person1-program/U1/V4-cases.csv", "automated");
            yield return Row("M2-U02", C, "四钟同冻：加工 / 烘饼 / 待客 / 洗碗各 60 秒", "input", "both", 4, "V4", "W1", P + "/person1-program/W1/wash-pause.csv", "automated");
            yield return Row("M2-U03", C, "叠加暂停源逐个解除、blockHeldKey 保留", "input", "both", 6, "V4", "U1", P + "/person1-program/U1/V4-cases.csv", "automated");
            yield return Row("M2-U04", C, "设置默认 1/1/60、越界拒绝、损坏键回默认、重开不清", "data", "both", 16, "V5", "U1", P + "/person1-program/U1/settings.json", "automated");
            yield return Row("M2-U05", C, "BGM 0/60/100 → 0/0.6/1 且不越到关键 SFX；关灯仍能辨认熟焦", "human", "both", 3, "V5", "U1", P + "/person1-program/U1/settings-relaunch.log", "manual");

            yield return Row("M2-E01", C, "双轨开局：旧 200/8/六料各 4 与正式 200/粉 8/土豆 4/其余 0", "data", "both", 2, "V0b", "E1", P + "/person1-program/E1/V0b-cases.csv", "automated");
            yield return Row("M2-E02", C, "五项教学免费各扣 0、连点 10 次只一次、已购仍能订货", "input", "economy", 13, "V6", "E1", P + "/person1-program/E1/V6-cases.csv", "automated");
            yield return Row("M2-E03", C, "购物车：混装总价、重复提交、非法车、溢出", "data", "economy", 19, "V7", "E1", P + "/person1-program/E1/V7-cases.csv", "automated");
            yield return Row("M2-E04", C, "箱子不自入库、下单即出箱、对箱 F 才补货", "data", "economy", 4, "V7", "E2", P + "/person1-program/E2/V7-cases.csv", "automated");
            yield return Row("M2-E05", C, "对箱 F 按份数入库、箱消失、重复按无副作用", "input", "economy", 3, "V7", "E2", P + "/person1-program/E2/V7-cases.csv", "automated");
            yield return Row("M2-E06", C, "手不空对箱被拒、Delivery 不代补货", "input", "economy", 1, "V7", "E2", P + "/person1-program/E2/V7-cases.csv", "automated");
            yield return Row("M2-E07", C, "七原料实架取货、零工序直接就绪、空架提示", "scene", "economy", 5, "V7", "E2", P + "/person1-program/E2/shelf-ledger.csv", "automated");
            yield return Row("M2-E08", C, "原料份与容器次数分开：酱 20→19→18、奶油 5→4→3", "data", "both", 12, "V7", "P1", P + "/person1-program/E1/stock-ledger.csv", "automated");
            yield return Row("M2-E09", C, "余额 19 拒绝且四字段零修改、恰 20 成功归 0、全程不为负", "data", "economy", 8, "V8", "E1", P + "/person1-program/E1/insufficient-balance.csv", "automated");
            yield return Row("M2-E10", C, "三状态重开（购物车 / 箱待收 / 箱已补）", "data", "economy", 5, "V8", "E1", P + "/person1-program/E1/V8-cases.csv", "automated");

            yield return Row("M2-W01", C, "2 秒演出恰出 1 盘、连按 10 次不叠加、20 次后 4 脏盘不变", "data", "both", 12, "V14", "W1", P + "/person1-program/W1/V14-cases.csv", "automated");
            yield return Row("M2-W02", C, "持物被拒、平板 / Esc / 失焦冻结、交付盘不回收", "input", "both", 14, "V14", "W1", P + "/person1-program/W1/wash-cases.csv", "automated");

            yield return Row("M2-F01", C, "第三单交付瞬间记 999、不等末款、三条评价保留", "data", "both", 13, "V9", "U2", P + "/person1-program/U2/reset-and-ranking.csv", "automated");
            yield return Row("M2-F02", C, "末款两态 AllOrdersDone、无下一天、重开全清", "data", "both", 3, "V9", "Q2", P + "/person1-program/U2/V9-cases.csv", "automated");
            yield return Row("M2-F03", C, "正式 200 真实键鼠走完三单（取粉 / 解锁 / 混装 / 对箱 / 收钱）", "human", "economy", 6, "V8", "Q2", P + "/person1-program/Q2/full-session-no-injection.mp4", "missing");

            yield return Row("M2-A01", C, "1280×720 / 1920×1080 桌面与五软件不裁切", "data", "both", 19, "V10", "A1b", P + "/person1-program/U2/layout.csv", "automated");
            yield return Row("M2-A02", C, "四外观 / 五顾客 NPC 与 HandAnchor 七物件握持", "human", "both", 10, "V11", "C3", P + "/person4-character/C3/grip-matrix.csv", "missing");
            yield return Row("M2-A03", C, "七原料取放 / 空态、六饼态与评价照片", "human", "both", 7, "V12", "S2", P + "/person5-world/S2/ingredient-states.csv", "missing");
            yield return Row("M2-A04", C, "三次起火 ≤1 秒指出、灯开关 5 熟 5 焦辨认、洗碗 2 秒烟雾", "human", "both", 13, "V12", "S2", P + "/person5-world/S2/fire-observation.csv", "missing");

            yield return Row("M2-Q01", C, "冻结交付 commit、自动矩阵与 Play / Player 三路全跑、包 SHA256 与环境", "delivery", "both", 3, "V13", "Q1", P + "/person1-program/Q2/build-manifest.json", "automated");
            yield return Row("M2-Q02", C, "QA-01…35 逐条范围 / 步骤 / 预期 / 结果 / 承接与 §5 签认", "delivery", "both", 35, "V13", "P2", P + "/person2-qa/P2/qa-01-35.csv", "manual");
        }

        public static List<M2LedgerRow> Family(string family)
        {
            var list = new List<M2LedgerRow>();
            foreach (M2LedgerRow r in Rows()) if (r.family == family) list.Add(r);
            return list;
        }

        /// <summary>子样本总和：台账里 72 行背后实际多少条逐例检查。</summary>
        public static int SampleTotal()
        {
            int n = 0;
            foreach (M2LedgerRow r in Rows()) n += r.samples;
            return n;
        }

        public static int CountStatus(string status)
        {
            int n = 0;
            foreach (M2LedgerRow r in Rows()) if (r.status == status) n++;
            return n;
        }

        /// <summary>缺件名单：证据还没做出来的组。Q1 要求"所有缺件点名"，不许沉默。</summary>
        public static List<string> MissingIds()
        {
            var list = new List<string>();
            foreach (M2LedgerRow r in Rows()) if (r.status == "missing" || string.IsNullOrEmpty(r.evidence)) list.Add(r.id);
            return list;
        }

        public static bool Exists(string id)
        {
            foreach (M2LedgerRow r in Rows()) if (r.id == id) return true;
            return false;
        }

        public static string BuildCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine("id,family,samples,execKind,mode,group,owner,status,evidence,title");
            foreach (M2LedgerRow r in Rows())
                sb.AppendLine(string.Join(",", Esc(r.id), Esc(r.family), r.samples.ToString(), Esc(r.execKind),
                    Esc(r.mode), Esc(r.group), Esc(r.owner), Esc(r.status), Esc(r.evidence), Esc(r.title)));
            return sb.ToString();
        }

        static string Esc(string value)
        {
            string v = value == null ? "" : value.Replace("\r", " ").Replace("\n", " ");
            if (v.IndexOf(',') < 0 && v.IndexOf('"') < 0) return v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
    }
}
