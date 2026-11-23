using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    /// <summary>
    /// B0（阶段 0）：M2 的冻结契约集中在这里 —— 只放"数字与名单"，不放行为。
    /// 任何一项改动都要走主文档 §5 变更并注日期；否则 docs 与代码会各说一套。
    /// </summary>
    public static class M2Contract
    {
        /// <summary>B0 锁定的基线：主文档题头与 §4.1 引用的是这一个 commit。</summary>
        public const string BaselineCommit = "d4e2e3713d72db030a44e95bd9d0b096a2b43f1f";
        public const string BaselineVersion = "0.2.4";

        // ---- 旧模式（默认构造，M0/M1 冻结，任何一条都不许被 M2 改动）----
        public const float ProcessingSeconds = 2f;
        public const float BakingStageSeconds = 8f;
        public const int LegacyBalance = 200;
        public const int LegacyFlour = 8;
        public const int LegacyShelfEach = 4;
        public const int LegacySpotCount = 18;
        public const int LegacyShelfCount = 3;

        // ---- 正式经济模式（v1.7 对齐，2026-11-17）----
        // 禁止负余额（§5#7 裁定）＋ 五项由王大锤第二单教学免费解锁（v1.7 §9.3）＋ 开局沿用 v1.7 §12.2 的 200。
        // 标准账：200 开局 → 首单收款 300 → 教学免费解锁仍 300 → 首批订货 200 → 第二笔 360 → 第三笔 600。
        // 收入 500 与首批订货 100 都没变，变的只是解锁从扣 100 变为扣 0。
        public const int FormalBalance = 200;
        public const int FormalFlour = 8;
        public const int FormalPotato = 4;
        public const int FormalOtherShelf = 0;
        public const int FormalEnding = 600;

        // ---- 上新 / 订货 / 洗碗 / 排名 ----
        /// <summary>五项上新由教学解锁，不扣款；保留常量是为了让"它曾经要 20"可被 diff 看见。</summary>
        public const int UnlockPrice = 0;
        public const int PackPrice = 20;
        public const int FlourUnitsPerPack = 4;
        public const int OtherUnitsPerPack = 2;
        /// <summary>洗碗演出：短按 F 起 2 秒自动产出 1 个干净白方盘；v1.7 起没有配送倒计时。</summary>
        public const float DishSeconds = 2f;
        public const int RankingPosition = 999;

        /// <summary>原 25 条标签与顺序（KitchenChecks.Run() 的输出）。逐字冻结，改一个字都要走变更。</summary>
        public static readonly string[] LegacyLabels =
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

        /// <summary>三单台账的冻结值（ORDER-01/02/03 的售价、久等阈值、饼数）。</summary>
        public static readonly int[] OrderPrices = { 100, 160, 240 };
        public static readonly float[] OrderWaits = { 180f, 240f, 300f };
        public static readonly int[] OrderCakeCounts = { 1, 1, 2 };
    }

    /// <summary>B0：共享 fixture。所有分组用例都从这里造模型，别各自 new 一套默认值。</summary>
    public static class M2Fixture
    {
        public static PrototypeConfig LegacyConfig() { return new PrototypeConfig(); }

        /// <summary>旧模式：默认构造，粉 8 / 六料各 4 / 余额 200。原 25 组与 -prototype-smoke 走这一条。</summary>
        public static KitchenModel Legacy() { return new KitchenModel(LegacyConfig()); }

        public static KitchenModel Legacy(OrderDef[] orders) { return new KitchenModel(LegacyConfig(), orders); }

        /// <summary>
        /// 正式经济模式的配置样例：B0 只能表达"资金 + 计时"，货架表 / 首批库存 / 解锁由 E1-E2 接入。
        /// 故意不叫 Formal()：现在拿它造模型，Reset() 仍会按旧模式发 4 份料，那会假造出一个没实现的正式模式。
        /// </summary>
        public static PrototypeConfig FormalConfigSample()
        {
            return new PrototypeConfig { initialBalance = M2Contract.FormalBalance };
        }

        /// <summary>
        /// E1：正式经济模式。开局 200 / 粉 8 / 土豆 4 / 其余 0，解锁只有土豆，
        /// 订货与取货都走 <see cref="CommerceState"/> 的命令，UI 不直接写余额与库存。
        /// </summary>
        public static KitchenModel Formal()
        {
            KitchenModel model = new KitchenModel(FormalConfigSample(), null, true);
            // M4-D1：M2 的纯模型用例直接代表营业中状态，不经过选猫/店门。
            model.SetBusinessOpen(true);
            return model;
        }

        public static KitchenModel Formal(OrderDef[] orders)
        {
            KitchenModel model = new KitchenModel(FormalConfigSample(), orders, true);
            model.SetBusinessOpen(true);
            return model;
        }

        /// <summary>造一车：每个 sku 一包（用于"解锁后仍能付费订货"这类最小用例）。</summary>
        public static List<CartLine> Cart(params SupplySku[] skus)
        {
            var cart = new List<CartLine>();
            if (skus != null) foreach (SupplySku s in skus) cart.Add(new CartLine(s, 1));
            return cart;
        }

        /// <summary>造一块含 n 份展开饼的方盘（复用 M1 的注入辅助，不是真实取料路径）。</summary>
        public static Item Plate(KitchenModel m, int cakes) { return KitchenChecks.Plated(m, cakes); }

        /// <summary>按订单表把一份方盘配好并对折（复用 M1 的注入辅助）。</summary>
        public static Item MakeFor(KitchenModel m, OrderDef order) { return KitchenChecks.Make(m, order); }

        /// <summary>交付并把这一单的钱收进来，返回收取金额。</summary>
        public static int DeliverAndCash(KitchenModel m, Item plate)
        {
            KitchenChecks.Deliver(m, plate);
            int paid = m.moneyOnTable;
            KitchenChecks.Cash(m);
            return paid;
        }

        // ---- B1：评分与匹配的 fixture（直接造饼，不走真实取料；合法性与星级只看盘子内容）----

        public static Item Cake(Ingredient[] want, bool burnt = false)
        {
            var cake = new Item(Kind.FoldedCake);
            if (want != null) foreach (Ingredient id in want) cake.contents.Add(id);
            cake.burnt = burnt;
            return cake;
        }

        /// <summary>按订单表做一份"全对"的方盘。</summary>
        public static Item PlateOf(OrderDef order, bool burnt = false)
        {
            var plate = new Item(Kind.Plate);
            foreach (Ingredient[] want in order.cakes) plate.cakes.Add(Cake(want, burnt));
            return plate;
        }

        /// <summary>把第一份饼的配料换成订单没要的那种，保证整盘不再是任何一份订单的多重集。</summary>
        public static Item WrongPlateOf(OrderDef order, bool burnt = false)
        {
            Item plate = PlateOf(order, burnt);
            Ingredient pick = Ingredient.Ham;
            foreach (IngredientDef def in Ingredients.All)
                if (Array.IndexOf(order.cakes[0], def.id) < 0) { pick = def.id; break; }
            plate.cakes[0].contents.Clear();
            plate.cakes[0].contents.Add(pick);
            return plate;
        }

        /// <summary>把订单里某一份饼的料序倒过来（多重集相同，必须仍然匹配）。</summary>
        public static Item ReverseFillingOrder(OrderDef order)
        {
            Item plate = PlateOf(order);
            for (int i = 0; i < plate.cakes.Count; i++)
                if (plate.cakes[i].contents.Count > 1) plate.cakes[i].contents.Reverse();
            return plate;
        }
    }

    public enum M2Status { Pass, Fail, NotImplemented }

    /// <summary>B1 起的逐例证据行。分组执行时往 <see cref="M2Checks.Rows"/> 里追加，由取证入口写成 CSV。</summary>
    public sealed class M2Row
    {
        public string group, caseId, input, expect, actual, verdict;
    }

    public sealed class M2Group
    {
        public readonly string id;
        public readonly string title;
        public readonly string owner;
        public readonly string judgment;
        readonly Action body;

        public M2Group(string id, string title, string owner, string judgment, Action body)
        {
            this.id = id; this.title = title; this.owner = owner; this.judgment = judgment; this.body = body;
        }

        public bool Implemented { get { return body != null; } }
        public void Invoke() { body(); }
    }

    public sealed class M2GroupResult
    {
        public string id, title, owner, judgment, status, detail;
    }

    /// <summary>
    /// B0：M2 检查的分组骨架。一组对应一条判据（V0a…V13），由该判据的收口任务实现。
    /// 铁律：没有实现的组一律 NOT_IMPLEMENTED，不许返回 PASS；RunCP1Checks 会因此非 0 退出。
    /// </summary>
    public static class M2Checks
    {
        public const string NotImplementedPrefix = "未实现";

        public static void Require(bool condition, string message) { KitchenChecks.Require(condition, message); }

        /// <summary>B1 起：逐例证据。分组跑完由 Milestone2Build 写成 &lt;组&gt;-cases.csv。</summary>
        public static readonly List<M2Row> Rows = new List<M2Row>();

        public static void Case(string group, string caseId, string input, string expect, string actual)
        {
            var row = new M2Row { group = group, caseId = caseId, input = input, expect = expect, actual = actual };
            row.verdict = expect == actual ? "PASS" : "FAIL";
            Rows.Add(row);
            if (row.verdict == "FAIL") throw new Exception("M2 用例不符（" + group + " " + caseId + "）：期望「" + expect + "」实际「" + actual + "」");
        }

        public static void ClearRows() { Rows.Clear(); Notes.Clear(); Artifacts.Clear(); }

        /// <summary>B1 起：不参与逐例判定的补充文本（如实际拼出的评论句子），由取证入口写成 comments.txt。</summary>
        public static readonly List<string> Notes = new List<string>();

        /// <summary>B2 起：整段快照类材料（评价历史 JSON 行、平均星表），由取证入口写成 review-history.json 等。</summary>
        public static readonly List<string> Artifacts = new List<string>();

        /// <summary>显式禁用表：每条写 "ID 日期 原因"。空表示没有禁用项。</summary>
        public static string[] Disabled() { return new string[0]; }

        static List<M2Group> groups;

        public static List<M2Group> Groups()
        {
            if (groups != null) return groups;
            groups = new List<M2Group>
            {
                new M2Group("V0a", "旧模式基线：原 25 条标签/顺序、默认构造、静态货架、三单台账", "B0", "V0a", BaselineLock),
                new M2Group("V0b", "双轨：旧模式与正式模式的字段/终值差异", "E1", "V0b", RunDualTrack),
                new M2Group("V1", "评分：8 组合、9 边界、两饼一一匹配", "B1", "V1", RunScores),
                new M2Group("V2", "评价快照：清盘前深拷贝、历史字段、平均星（含 V3 数据层与 V9 重开清空）", "B2", "V2", RunReviews),
                new M2Group("V3", "已读：逐条实际显示才清、两层红点（可见性收口归 U2）", "U2", "V3", RunUnread),
                new M2Group("V4", "暂停：唯一 Paused、四钟同冻、失焦与叠加源", "U1", "V4", RunPauseContract),
                new M2Group("V5", "设置：灯/BGM/音量默认值与跨启动保留", "U1", "V5", RunSettings),
                new M2Group("V6", "解锁：五项教学免费各扣 0、只解锁一次、已购不再扣", "E1", "V6", RunUnlocks),
                new M2Group("V7", "订货箱：下单即出箱、对箱 F 补货恰一次、单箱约束（场景侧取证归 E2）", "E1", "V7", RunSupply),
                new M2Group("V8", "经济：禁负余额、失败零修改、开局 200、标准账六节点", "E1", "V8", RunEconomy),
                new M2Group("V9", "排名：第三单交付瞬间固定 999、Reset 清空", "U2", "V9", RunRanking),
                new M2Group("V10", "界面：1440×900 布局、素材 ID、空态与灰态", "A1b", "V10", RunLayout),
                new M2Group("V11", "角色：HandAnchor、七件握持、碰撞拆分", "C3", "V11", null),
                new M2Group("V12", "资产：饼六态、料罐余量、保底光与火情反馈", "S2", "V12", null),
                new M2Group("V13", "交付：72 组台账、子样本、缺件点名（manifest 与包 SHA256 由 RunCP2Checks 产出）", "Q2", "V13", RunDelivery),
                new M2Group("V14", "洗碗：2 秒演出恰出一盘、连按不叠加、暂停冻结、4 脏盘不变", "W1", "V14", RunWash),
            };
            return groups;
        }

        public static M2Group Find(string id)
        {
            foreach (M2Group g in Groups()) if (g.id == id) return g;
            return null;
        }

        /// <summary>
        /// Q1（判据 V13）：全量汇总入口。逐组跑、逐组留档，最后给一份可判的结果列表。
        ///
        /// 与 <see cref="RunAll"/> 的区别只有一点，但很关键：RunAll 每跑一组就把上一组的
        /// <see cref="Rows"/> 冲掉，只能拿到组级 PASS/FAIL；Run 把每组的逐例 CSV 与整段材料
        /// 一并收进 <see cref="GroupCsv"/> / <see cref="GroupArtifacts"/>，所以"少跑几条"
        /// 在结果里是可查的，而不是只有一句 ok。
        ///
        /// 边界（Q1）：这里只做自动取证与覆盖编排，不把 smoke 当成真实输入证据。
        /// </summary>
        public static List<M2GroupResult> Run()
        {
            return Run(null);
        }

        /// <summary>
        /// 同 <see cref="Run()"/>，但每跑完一组就回调一次（此时 <see cref="Rows"/> /
        /// <see cref="Artifacts"/> 正是该组自己的数据）。取证入口用它一边跑一边落
        /// &lt;组&gt;-cases.csv，而不是等全部跑完再回头找——后者只能拿到最后一组。
        /// </summary>
        public static List<M2GroupResult> Run(Action<M2Group> afterEach)
        {
            var results = new List<M2GroupResult>();
            GroupCsv.Clear();
            GroupArtifacts.Clear();
            // 先把同一个列表引用挂到 LastResults：回调里就能看到"刚跑完的这一组已经进去了"，
            // 而不是等到整轮结束才赋值（那样回调里访问 LastResults 必然是空表）。
            LastResults = results;
            foreach (M2Group g in Groups())
            {
                ClearRows();
                results.Add(RunOne(g));
                if (Rows.Count > 0) GroupCsv.Add(g.id + "\t" + BuildCasesCsv(g.id));
                foreach (string block in Artifacts) GroupArtifacts.Add(g.id + "\t" + block);
                if (afterEach != null) afterEach(g);
            }
            return results;
        }

        /// <summary>最近一次 <see cref="Run"/> 的结果，供结果文档 / 取证入口引用，避免重跑。</summary>
        public static List<M2GroupResult> LastResults = new List<M2GroupResult>();

        /// <summary>逐组逐例 CSV（"组ID\tCSV 全文"），由取证入口写成 &lt;组&gt;-cases.csv。</summary>
        public static readonly List<string> GroupCsv = new List<string>();

        /// <summary>逐组整段材料（"组ID\tTAG\t内容"），由取证入口按 TAG 分写。</summary>
        public static readonly List<string> GroupArtifacts = new List<string>();

        /// <summary>把某一组的逐例记录拼成 CSV。组内没有逐例记录时返回空串（不是表头）。</summary>
        public static string BuildCasesCsv(string group)
        {
            var sb = new System.Text.StringBuilder();
            bool any = false;
            foreach (M2Row r in Rows)
            {
                if (r.group != group) continue;
                if (!any) { sb.AppendLine("group,case,input,expect,actual,verdict"); any = true; }
                sb.AppendLine(Csv(r.group) + "," + Csv(r.caseId) + "," + Csv(r.input) + "," +
                              Csv(r.expect) + "," + Csv(r.actual) + "," + Csv(r.verdict));
            }
            return any ? sb.ToString() : "";
        }

        static string Csv(string value)
        {
            string v = value == null ? "" : value.Replace("\r", " ").Replace("\n", " ");
            if (v.IndexOf(',') < 0 && v.IndexOf('"') < 0) return v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }

        public static List<M2GroupResult> RunAll()
        {
            var results = new List<M2GroupResult>();
            foreach (M2Group g in Groups()) results.Add(RunOne(g));
            return results;
        }

        public static M2GroupResult RunOne(M2Group g)
        {
            var r = new M2GroupResult { id = g.id, title = g.title, owner = g.owner, judgment = g.judgment };
            if (!g.Implemented)
            {
                r.status = "NOT_IMPLEMENTED";
                r.detail = NotImplementedPrefix + "：由 " + g.owner + " 交付后启用；不得预填 PASS";
                return r;
            }
            try
            {
                g.Invoke();
                r.status = "PASS";
                r.detail = "ok";
            }
            catch (Exception e)
            {
                r.status = "FAIL";
                r.detail = e.Message;
            }
            return r;
        }

        public static int FailureCount(List<M2GroupResult> results)
        {
            int n = 0;
            foreach (M2GroupResult r in results) if (r.status == "FAIL") n++;
            return n;
        }

        public static int NotImplementedCount(List<M2GroupResult> results)
        {
            int n = 0;
            foreach (M2GroupResult r in results) if (r.status == "NOT_IMPLEMENTED") n++;
            return n;
        }

        public static string Summary(List<M2GroupResult> results)
        {
            int pass = 0, fail = 0, notImpl = 0;
            foreach (M2GroupResult r in results)
            {
                if (r.status == "PASS") pass++;
                else if (r.status == "FAIL") fail++;
                else notImpl++;
            }
            return "pass=" + pass + " fail=" + fail + " not_implemented=" + notImpl + " total=" + results.Count;
        }

        /// <summary>
        /// V1（B1）：评分与匹配。三块——
        /// ① 8 种失误组合 × 3 单 = 24 个评分结果，逐格比对冻结点①的 5/3/2/2/4/2/1/1；
        /// ② 三单阈值各 t−0.01 / t / t+0.01，共 9 个严格边界；
        /// ③ 两饼互换、料序倒置必须仍匹配；缺料 / 多料 / 重复料必须错配；非法盘不得生成评价。
        /// </summary>
        public static void RunScores()
        {
            ClearRows();
            var m = M2Fixture.Legacy();
            int orderIndex = 0;
            foreach (OrderDef order in Orders.All)
            {
                int i = orderIndex++;
                CheckEightCombos(m, order, i);
                CheckThresholds(m, order, i);
            }
            CheckMatching(m);
            CheckIllegal(m);
            CheckRejectsInvalidWaiting(m);

            int fail = 0;
            foreach (M2Row r in Rows) if (r.verdict != "PASS") fail++;
            Require(fail == 0, "V1 有 " + fail + " 条用例不符（见 score-matrix.csv）");
            // 24 组合 + 9 阈值 + 7 匹配 + 6 非法盘 + 4 非法等待值 = 50；计数写死是为了防"少跑几条也算过"。
            Require(Rows.Count == 50, "V1 用例数应为 50（24+9+7+6+4），实际 " + Rows.Count);
        }

        /// <summary>8 种组合：good / wrong / burnt / wrong+burnt / late / wrong+late / burnt+late / all。</summary>
        static void CheckEightCombos(KitchenModel m, OrderDef order, int orderIndex)
        {
            float ok = 0f;
            float late = order.waitSeconds + 1f;
            // 冻结点①：s0=5-(wrong?2:0)，burnt 封顶 2，late −1，最低 1。
            string[] names = { "good", "wrong", "burnt", "wrong+burnt", "late", "wrong+late", "burnt+late", "all" };
            int[] expect = { 5, 3, 2, 2, 4, 2, 1, 1 };
            for (int k = 0; k < names.Length; k++)
            {
                bool wrong = k == 1 || k == 3 || k == 5 || k == 7;
                bool burnt = k >= 2 && k <= 3 || k >= 6;
                bool isLate = k == 4 || k == 5 || k >= 6;
                Item plate = wrong ? M2Fixture.WrongPlateOf(order, burnt) : M2Fixture.PlateOf(order, burnt);
                RatingFacts facts = m.Evaluate(order, plate, isLate ? late : ok);
                string caseId = "S" + (orderIndex + 1) + "-" + names[k];
                Case("V1", caseId, order.id + " / " + names[k], expect[k].ToString(), facts.stars.ToString());
                Require(facts.wrong == wrong, caseId + " 的 wrong 标志不符");
                Require(facts.burnt == burnt, caseId + " 的 burnt 标志不符");
                Require(facts.late == isLate, caseId + " 的 late 标志不符");

                string review = m.BuildReview(order, facts);
                string expectLine = burnt ? order.burntLine : wrong ? order.wrongLine : isLate ? order.waitLine : order.goodLine;
                Require(review.StartsWith(expectLine), caseId + " 主句应按 焦 > 错 > 等 > 好 取，实际「" + review + "」");
                Require(review.Contains("配菜也和订单没有对上") == (burnt && wrong), caseId + " 焦+错的追加句不符");
                Require(review.Contains("等候时间也比较长") == (isLate && (burnt || wrong)), caseId + " 迟+错的追加句不符");
                Notes.Add(caseId + "\t主句=" + (burnt ? "burntLine" : wrong ? "wrongLine" : isLate ? "waitLine" : "goodLine")
                    + "\t追加焦错=" + (burnt && wrong ? "有" : "无") + "\t追加迟=" + (isLate && (burnt || wrong) ? "有" : "无")
                    + "\t全文=" + review);
            }
        }

        /// <summary>三单阈值各 t−0.01 / t / t+0.01：等于不扣，大于才扣。</summary>
        static void CheckThresholds(KitchenModel m, OrderDef order, int orderIndex)
        {
            Item plate = M2Fixture.PlateOf(order);
            float t = order.waitSeconds;
            float[] waits = { t - 0.01f, t, t + 0.01f };
            int[] expect = { 5, 5, 4 };
            for (int k = 0; k < waits.Length; k++)
            {
                RatingFacts facts = m.Evaluate(order, plate, waits[k]);
                string caseId = "T" + (orderIndex + 1) + "-" + (k == 0 ? "t-0.01" : k == 1 ? "t" : "t+0.01");
                Case("V1", caseId, order.id + " 等待 " + waits[k].ToString("0.00") + " 秒（阈值 " + t + "）",
                    expect[k].ToString(), facts.stars.ToString());
            }
        }

        /// <summary>匹配：两饼互换与料序倒置不影响，缺 / 多 / 重复料必须错配。</summary>
        static void CheckMatching(KitchenModel m)
        {
            OrderDef two = Orders.All[2];
            Require(two.CakeCount == 2, "ORDER-03 应是两饼订单");

            Item straight = M2Fixture.PlateOf(two);
            Require(KitchenModel.Matched(two, straight), "原顺序的两饼盘必须匹配");

            // 两饼互换：旧实现按 order.cakes[i] 逐下标绑定，这里正是回归点。
            var swapped = new Item(Kind.Plate);
            swapped.cakes.Add(M2Fixture.Cake(two.cakes[1]));
            swapped.cakes.Add(M2Fixture.Cake(two.cakes[0]));
            Case("V1", "M-swap", "ORDER-03 两饼位置互换", "true", KitchenModel.Matched(two, swapped).ToString().ToLowerInvariant());
            Require(straight.cakes[0].contents.Count != straight.cakes[1].contents.Count
                    || !SameMultiset(straight.cakes[0].contents, straight.cakes[1].contents),
                "互换用例无效：ORDER-03 两份饼的配料本该不同，否则测不出下标绑定");

            // 料序倒置：同一份饼里把料反过来写。
            Item reversed = M2Fixture.ReverseFillingOrder(two);
            Case("V1", "M-reverse", "饼内料序倒置", "true", KitchenModel.Matched(two, reversed).ToString().ToLowerInvariant());

            // 缺料 / 多料 / 重复料
            Item missing = M2Fixture.PlateOf(two);
            missing.cakes[0].contents.RemoveAt(missing.cakes[0].contents.Count - 1);
            Case("V1", "M-missing", "第一份饼少一种料", "false", KitchenModel.Matched(two, missing).ToString().ToLowerInvariant());

            Item extra = M2Fixture.PlateOf(two);
            extra.cakes[1].contents.Add(Ingredient.Floss);
            Case("V1", "M-extra", "第二份饼多一种料", "false", KitchenModel.Matched(two, extra).ToString().ToLowerInvariant());

            Item dup = new Item(Kind.Plate);
            dup.cakes.Add(M2Fixture.Cake(new[] { Ingredient.Strawberry, Ingredient.Strawberry }));
            dup.cakes.Add(M2Fixture.Cake(new[] { Ingredient.Chocolate, Ingredient.Cream }));
            Case("V1", "M-duplicate", "第一份饼重复同一种料", "false", KitchenModel.Matched(two, dup).ToString().ToLowerInvariant());

            // 两饼都要同一份料时的多重集：ORDER-03 不适用，另造一个同料双饼订单证明"每份只能使用一次"。
            var twin = new OrderDef
            {
                id = "TWIN", price = 100, waitSeconds = 100f,
                cakes = new[] { new[] { Ingredient.Potato }, new[] { Ingredient.Potato } }
            };
            var twinPlate = new Item(Kind.Plate);
            twinPlate.cakes.Add(M2Fixture.Cake(new[] { Ingredient.Potato }));
            twinPlate.cakes.Add(M2Fixture.Cake(new[] { Ingredient.Potato }));
            Case("V1", "M-twin-ok", "两饼同料的双饼订单", "true", KitchenModel.Matched(twin, twinPlate).ToString().ToLowerInvariant());
            twinPlate.cakes[1].contents.Clear();
            Case("V1", "M-twin-once", "两饼同料但只有一份对", "false", KitchenModel.Matched(twin, twinPlate).ToString().ToLowerInvariant());
        }

        static bool SameMultiset(List<Ingredient> a, List<Ingredient> b)
        {
            if (a.Count != b.Count) return false;
            var copy = new List<Ingredient>(b);
            foreach (Ingredient id in a) if (!copy.Remove(id)) return false;
            return copy.Count == 0;
        }

        // ================= V2（B2）：评价快照、平均星、已读命令、重开清空 =================

        /// <summary>
        /// V2（B2）：只判数据与事件。分五块——
        /// ① 有效交付恰追加一条，0/1/2/3 条；
        /// ② 清盘前深拷贝：盘里的饼被清空、换下一单也不影响历史配料；
        /// ③ 稳定 ID、序号、顾客 ID、照片键、正文与星值；
        /// ④ 平均星与一位小数（中点 AwayFromZero），空态“暂无评分”；
        /// ⑤ 已读命令只动指定条目、新评重新亮、重开清空并换回合 ID、收钱与开面板不追加。
        /// 「这条评价玩家到底看没看见」的判定归 U2，这里只造事实。
        /// </summary>
        public static void RunReviews()
        {
            ClearRows();
            CheckReviewGrowth();
            CheckSnapshotDeepCopy();
            CheckReviewIdentity();
            CheckAverageStars();
            CheckReadCommands();
            CheckResetAndNoPhantom();

            int fail = 0;
            foreach (M2Row r in Rows) if (r.verdict != "PASS") fail++;
            Require(fail == 0, "V2 有 " + fail + " 条用例不符（见 V2-cases.csv）");
            // 4 + 5 + 6 + 7 + 7 + 5 = 34；计数写死是为了防“少跑几条也算过”。
            Require(Rows.Count == 34, "V2 用例数应为 34（4+5+6+7+7+5），实际 " + Rows.Count);
        }

        /// <summary>交付当前这一单并把钱收掉、招呼下一位（最后一单不再招呼）。</summary>
        static Item DeliverAndAdvance(KitchenModel m)
        {
            OrderDef order = m.book.Current;
            // 正式模式开局货架是「粉 8 / 土豆 4 / 其余 0」，M1 那条从货架真取料的注入路径会当场失败；
            // 这里要的是「一份合法方盘」，所以正式模式直接按订单造饼（与 V1 的 fixture 同源）。
            Item plate = m.EconomyEnabled ? M2Fixture.PlateOf(order) : M2Fixture.MakeFor(m, order);
            KitchenChecks.Deliver(m, plate);
            Require(m.served, "交付失败：" + order.id);
            KitchenChecks.Cash(m);
            if (!m.book.Done) KitchenChecks.Greet(m);
            return plate;
        }

        /// <summary>只交付、不收钱（V9 要看「交付瞬间」与「末款未收」两态）。</summary>
        static void DeliverOnly(KitchenModel m)
        {
            OrderDef order = m.book.Current;
            Item plate = m.EconomyEnabled ? M2Fixture.PlateOf(order) : M2Fixture.MakeFor(m, order);
            KitchenChecks.Deliver(m, plate);
            Require(m.served, "交付失败：" + order.id);
        }

        static void CheckReviewGrowth()
        {
            var m = M2Fixture.Legacy();
            Case("V2", "E-count-0", "未交付", "0", m.reviews.Count.ToString());
            DeliverAndAdvance(m);
            Case("V2", "E-count-1", "交付第一单后", "1", m.reviews.Count.ToString());
            DeliverAndAdvance(m);
            Case("V2", "E-count-2", "交付第二单后", "2", m.reviews.Count.ToString());
            DeliverAndAdvance(m);
            Case("V2", "E-count-3", "交付第三单后（3 位顾客 3 条，不按 4 张饼给 4 条）", "3", m.reviews.Count.ToString());
        }

        static void CheckSnapshotDeepCopy()
        {
            var m = M2Fixture.Legacy();
            Item first = DeliverAndAdvance(m);
            ReviewEntry e0 = m.reviews.Find(m.reviews.ReviewIdOf("ORDER-01"));
            Require(e0 != null, "第一单交付后应有一条 ORDER-01 评价");
            Case("V2", "D-deep-1", "ORDER-01 快照配料", "Potato", e0.CopiedCakeIngredientsText);
            Case("V2", "D-plate-cleared", "交付后盘内饼数", "0", first.cakes.Count.ToString());

            DeliverAndAdvance(m);
            Case("V2", "D-deep-after-next", "换下一单后第一单快照仍不变", "Potato",
                m.reviews.Find(m.reviews.ReviewIdOf("ORDER-01")).CopiedCakeIngredientsText);
            Case("V2", "D-deep-2", "ORDER-02 三种料快照", "Ham+Potato+Floss",
                m.reviews.Find(m.reviews.ReviewIdOf("ORDER-02")).CopiedCakeIngredientsText);

            DeliverAndAdvance(m);
            Case("V2", "D-deep-3", "ORDER-03 两饼各自配料", "Strawberry+Cream / Chocolate+Cream",
                m.reviews.Find(m.reviews.ReviewIdOf("ORDER-03")).CopiedCakeIngredientsText);

            // 取证材料：review-history.json 一行一条快照（字段与冻结点②一一对应）。
            var json = new List<string>();
            foreach (ReviewEntry e in m.reviews.Entries) json.Add(e.ToJson());
            Artifacts.Add("REVIEW-JSON\t" + string.Join("\n", json.ToArray()));
        }

        static void CheckReviewIdentity()
        {
            var m = M2Fixture.Legacy();
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);

            Case("V2", "S-id", "reviewId = 回合ID + orderId", "true",
                (m.reviews.Latest != null && m.reviews.Latest.reviewId == m.reviews.RoundId + "-ORDER-03").ToString().ToLowerInvariant());

            var seq = new List<string>();
            var cust = new List<string>();
            var photo = new List<string>();
            foreach (ReviewEntry e in m.reviews.Entries) { seq.Add(e.deliveredSequence.ToString()); cust.Add(e.customerId); photo.Add(e.photoKey); }
            Case("V2", "S-seq", "交付序号递增", "1,2,3", string.Join(",", seq));
            Case("V2", "S-customer-id", "顾客 ID 与冻结点⑤同口径", "Customer01,Customer02,Customer03", string.Join(",", cust));
            Case("V2", "S-photo", "照片键由订单号派生", "review/ORDER-01,review/ORDER-02,review/ORDER-03", string.Join(",", photo));

            // 同一个订单号、不同序列、不同盘对象，照片键必须一样：不许依赖实例 id 或盘引用。
            ReviewEntry again = m.reviews.Build(Orders.All[0], m.Evaluate(Orders.All[0], M2Fixture.PlateOf(Orders.All[0]), 0f),
                M2Fixture.PlateOf(Orders.All[0]), 9, "repeat");
            Case("V2", "S-photo-plate-independent", "同订单不同盘对象的照片键", "review/ORDER-01", again.photoKey);

            ReviewEntry e2 = m.reviews.Find(m.reviews.ReviewIdOf("ORDER-02"));
            Case("V2", "S-comment", "正文与星级来自同一份 facts", "5|5",
                e2.stars + "|" + (e2.comment == Orders.All[1].goodLine ? e2.stars : -1));
        }

        static void CheckAverageStars()
        {
            var empty = new ReviewStore();
            Case("V2", "A-empty", "无条目", "暂无评分", empty.AverageStarsText);

            var one = new ReviewStore();
            one.Add(Entry("R1-ORDER-01", "ORDER-01", 5));
            Case("V2", "A-one", "仅一条 5 星", "5.0", one.AverageStarsText);

            var two = new ReviewStore();
            two.Add(Entry("R1-ORDER-01", "ORDER-01", 5));
            two.Add(Entry("R1-ORDER-02", "ORDER-02", 3));
            Case("V2", "A-two", "5 与 3 两条", "4.0", two.AverageStarsText);

            var three = new ReviewStore();
            three.Add(Entry("R1-ORDER-01", "ORDER-01", 5));
            three.Add(Entry("R1-ORDER-02", "ORDER-02", 3));
            three.Add(Entry("R1-ORDER-03", "ORDER-03", 1));
            Case("V2", "A-three", "5 / 3 / 1 三条", "3.0", three.AverageStarsText);

            Case("V2", "A-mid-up", "3.25 中点向上", "3.3", ReviewStore.FormatAverage(3.25));
            Case("V2", "A-below-mid", "2.449 不进位", "2.4", ReviewStore.FormatAverage(2.449));
            Case("V2", "A-exact-mid", "2.5 保持一位", "2.5", ReviewStore.FormatAverage(2.5));

            // 取证材料：average.csv 逐行“条数,平均显示值”，review-history.json 一行一条快照。
            Artifacts.Add("AVERAGE\t0," + empty.AverageStarsText + "\n1," + one.AverageStarsText
                + "\n2," + two.AverageStarsText + "\n3," + three.AverageStarsText);
        }

        static void CheckReadCommands()
        {
            var m = M2Fixture.Legacy();
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            string id1 = m.reviews.ReviewIdOf("ORDER-01");
            string id2 = m.reviews.ReviewIdOf("ORDER-02");
            string id3 = m.reviews.ReviewIdOf("ORDER-03");

            Case("V2", "R-unread-3", "三条全未读", "3", m.reviews.UnreadCount.ToString());
            Case("V2", "R-unknown", "不存在的 reviewId", "false", m.MarkReviewRead("R1-ORDER-99").ToString().ToLowerInvariant());
            Case("V2", "R-other-unchanged", "无效 ID 后未读数不变", "3", m.reviews.UnreadCount.ToString());
            Case("V2", "R-mark-one", "只标第二条", "1,0,1",
                (m.MarkReviewRead(id2) ? 1 : 0) + "," + (m.reviews.Find(id2).isRead ? 0 : 1) + "," + (m.reviews.Find(id3).isRead ? 0 : 1));
            Case("V2", "R-mark-twice", "同一条重复标已读", "false", m.MarkReviewRead(id2).ToString().ToLowerInvariant());

            // 新评到达：旧的都读过，新的一条默认未读 → 红点重新亮（数据层条件）。
            m.MarkReviewRead(id1);
            m.MarkReviewRead(id3);
            bool allRead = !m.HasUnreadReviews;
            m.Reset();
            DeliverAndAdvance(m);
            Case("V2", "R-relight", "全读后再交付一条", "true",
                (allRead && m.HasUnreadReviews).ToString().ToLowerInvariant());

            // M1 兼容属性：交付后为未读；写 true 只清最新一条。
            var c = M2Fixture.Legacy();
            DeliverAndAdvance(c);
            bool before = c.reviewRead;
            c.reviewRead = true;
            Case("V2", "R-legacy-setter", "旧 reviewRead 语义", "false,true", before.ToString().ToLowerInvariant() + "," + c.reviewRead.ToString().ToLowerInvariant());
        }

        static void CheckResetAndNoPhantom()
        {
            var m = M2Fixture.Legacy();
            DeliverAndAdvance(m);
            int afterDelivery = m.reviews.Count;
            int before = m.balance;
            // 收钱已由 DeliverAndAdvance 做过；这里再按一次出餐口（招呼 / 已结算分支）不得追加评价。
            m.Press(Spot.Delivery);
            Case("V2", "X-cash", "收钱 / 招呼不追加评价", afterDelivery.ToString(), m.reviews.Count.ToString());
            Require(m.balance >= before, "收钱不应减少余额");

            ReviewEntry dup = m.reviews.Latest;
            Case("V2", "X-idempotent", "同 reviewId 重复追加", "false,1",
                m.reviews.Add(dup).ToString().ToLowerInvariant() + "," + m.reviews.Count);

            string oldRound = m.reviews.RoundId;
            string oldId = m.reviews.Latest.reviewId;
            m.Reset();
            Case("V2", "X-reset", "重开清空", "0|0|暂无评分",
                m.reviews.Count + "|" + m.reviews.UnreadCount + "|" + m.reviews.AverageStarsText);
            Case("V2", "X-round-id", "重开换回合 ID", "true",
                (m.reviews.RoundId != oldRound && m.reviews.ReviewIdOf("ORDER-01") != oldId).ToString().ToLowerInvariant());

            var shop = new ShopProfile();
            Case("V2", "X-shop", "店铺档案默认值", "我的蛋烘糕店|shop.cover",
                shop.shopName + "|" + shop.coverKey);
        }

        /// <summary>造一条最小可用评价（只给已读与平均星用例用，不参与食品快照判定）。</summary>
        static ReviewEntry Entry(string reviewId, string orderId, int stars)
        {
            return new ReviewEntry(reviewId, orderId, ReviewStore.CustomerIdOf(orderId), "顾客", stars, "", ReviewStore.PhotoKeyOf(orderId),
                false, false, false, 0f, 1, new Ingredient[0][], false);
        }

        /// <summary>非法盘：空盘 / 未折 / 数量不符 / 空引用一律 legal=false，且不产生评论。</summary>
        static void CheckIllegal(KitchenModel m)
        {
            OrderDef order = Orders.All[0];

            var empty = new Item(Kind.Plate);
            RatingFacts f1 = m.Evaluate(order, empty, 0f);
            Case("V1", "L-empty", "空盘交付", "false", f1.legal.ToString().ToLowerInvariant());
            Require(m.BuildReview(order, f1) == "", "非法盘不得生成评论");

            var unfolded = new Item(Kind.Plate);
            unfolded.cakes.Add(new Item(Kind.OpenCake));
            Case("V1", "L-unfolded", "未对折的饼", "false", m.Evaluate(order, unfolded, 0f).legal.ToString().ToLowerInvariant());

            var tooMany = M2Fixture.PlateOf(Orders.All[2]);
            Case("V1", "L-cake-count", "两饼盘交付单饼订单", "false", m.Evaluate(order, tooMany, 0f).legal.ToString().ToLowerInvariant());

            Case("V1", "L-null-order", "order 为 null", "false", m.Evaluate(null, M2Fixture.PlateOf(order), 0f).legal.ToString().ToLowerInvariant());
            Case("V1", "L-null-plate", "plate 为 null", "false", m.Evaluate(order, null, 0f).legal.ToString().ToLowerInvariant());
            Case("V1", "L-separate-cake", "手里拿的是散饼不是盘", "false",
                m.Evaluate(order, new Item(Kind.FoldedCake), 0f).legal.ToString().ToLowerInvariant());

            // 数量与折叠不合法时匹配本身也必须为 false，避免"先看钱再看盘"的漏洞。
            Require(!KitchenModel.IsLegalDelivery(order, unfolded), "未折盘不应通过合法交付判定");
        }

        /// <summary>外部等待时间不能是 NaN / ±Infinity / 负数。</summary>
        static void CheckRejectsInvalidWaiting(KitchenModel m)
        {
            OrderDef order = Orders.All[0];
            Item plate = M2Fixture.PlateOf(order);
            float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f };
            string[] names = { "NaN", "+Infinity", "-Infinity", "-1" };
            for (int i = 0; i < bad.Length; i++)
            {
                bool threw = false;
                try { m.Evaluate(order, plate, bad[i]); }
                catch (ArgumentOutOfRangeException) { threw = true; }
                Case("V1", "W-" + names[i], "等待时间 = " + names[i], "true", threw.ToString().ToLowerInvariant());
            }
        }
        /// <summary>
        /// V4 / U1：只有一处暂停判定，平板五软件可开关返回，四条营业时钟同冻、恢复不补时间。
        /// 数据层用 PauseGate 的同一份公式取证；真实输入（Tab / Esc / 失焦）另由 pause-input.mp4 承载。
        /// 洗碗时钟依赖 W1（`DishSink` 尚未进场景），按 U1 任务行约定在 CP2 补判，此处只在 Notes 里留痕、不预填 PASS。
        /// </summary>
        public static void RunPauseContract()
        {
            ClearRows();
            CheckPauseFormula();
            CheckBusinessDelta();
            CheckTabletNavigation();
            CheckFourClocks();

            int fail = 0;
            foreach (M2Row r in Rows) if (r.verdict != "PASS") fail++;
            Require(fail == 0, "V4 有 " + fail + " 条用例不符（见 V4-cases.csv）");
            // 7（暂停公式含叠加源）+ 6（营业 dt）+ 8（平板导航）+ 10（四条时钟各冻结 / 恢复，含洗碗 4 条）= 31；
            // 计数写死是为了防“少跑几条也算过”。
            Require(Rows.Count == 31, "V4 用例数应为 31（7+6+8+10），实际 " + Rows.Count);
        }

        static PauseInputs Inputs(bool started, bool menu, bool tablet, bool focused, bool automated)
        {
            return new PauseInputs { started = started, menuOpen = menu, tabletOpen = tablet, focused = focused, automated = automated };
        }

        /// <summary>各暂停源单独成立都停；叠加仍停；只解除一部分仍停；全解除才恢复。</summary>
        static void CheckPauseFormula()
        {
            Case("V4", "P-start", "未开始营业", "true", PauseGate.IsPaused(Inputs(false, false, false, true, false)).ToString().ToLowerInvariant());
            Case("V4", "P-menu", "只开暂停菜单", "true", PauseGate.IsPaused(Inputs(true, true, false, true, false)).ToString().ToLowerInvariant());
            Case("V4", "P-tablet", "只开平板", "true", PauseGate.IsPaused(Inputs(true, false, true, true, false)).ToString().ToLowerInvariant());
            Case("V4", "P-focus", "只失去窗口焦点", "true", PauseGate.IsPaused(Inputs(true, false, false, false, false)).ToString().ToLowerInvariant());
            Case("V4", "P-auto", "自动冒烟失去焦点（不得暂停）", "false", PauseGate.IsPaused(Inputs(true, false, false, false, true)).ToString().ToLowerInvariant());
            Case("V4", "P-idle", "全部解除（正常营业）", "false", PauseGate.IsPaused(PauseInputs.Idle).ToString().ToLowerInvariant());

            // 叠加源：只解除其中一路仍须停，全部解除才恢复 —— 这是“唯一 Paused”最容易写错的地方。
            bool both = PauseGate.IsPaused(Inputs(true, true, true, true, false));
            bool partial = PauseGate.IsPaused(Inputs(true, false, true, true, false));
            bool cleared = PauseGate.IsPaused(Inputs(true, false, false, true, false));
            Case("V4", "P-stack", "菜单 + 平板同时开 → 平板关后 → 都关", "true|true|false",
                both.ToString().ToLowerInvariant() + "|" + partial.ToString().ToLowerInvariant() + "|" + cleared.ToString().ToLowerInvariant());
        }

        /// <summary>营业 dt：暂停恒 0；未暂停拒绝 NaN / ±Infinity / 负值，不倒流也不快进。</summary>
        static void CheckBusinessDelta()
        {
            Case("V4", "W-live", "营业中 1.5 秒帧", "1.5", PauseGate.BusinessDelta(1.5f, false).ToString("0.###"));
            Case("V4", "W-paused", "暂停中 60 秒", "0", PauseGate.BusinessDelta(60f, true).ToString("0.###"));
            Case("V4", "W-nan", "dt = NaN", "0", PauseGate.BusinessDelta(float.NaN, false).ToString("0.###"));
            Case("V4", "W-pos-inf", "dt = +Infinity", "0", PauseGate.BusinessDelta(float.PositiveInfinity, false).ToString("0.###"));
            Case("V4", "W-neg-inf", "dt = -Infinity", "0", PauseGate.BusinessDelta(float.NegativeInfinity, false).ToString("0.###"));
            Case("V4", "W-negative", "dt = -0.5", "0", PauseGate.BusinessDelta(-0.5f, false).ToString("0.###"));
        }

        /// <summary>平板：五软件都能开、都能返回桌面，Esc 吃掉的那次不再传给厨房。</summary>
        static void CheckTabletNavigation()
        {
            var t = new TabletState();
            Case("V4", "T-apps", "桌面之外的软件数", "5", TabletState.Apps.Length.ToString());

            bool allOpened = true;
            foreach (TabletApp app in TabletState.Apps)
            {
                var single = new TabletState();
                if (!single.OpenApp(app) || !single.IsOpen || single.Current != app || !single.PausesGame) allOpened = false;
            }
            Case("V4", "T-open-each", "五个软件逐一可开且开平板即暂停", "true", allOpened.ToString().ToLowerInvariant());

            t.Open();
            Case("V4", "T-open-desktop", "Tab 打开落在桌面", "true|桌面", t.IsOpen.ToString().ToLowerInvariant() + "|" + TabletState.Label(t.Current));

            t.OpenApp(TabletApp.Reviews);
            bool escApp = t.Back();
            Case("V4", "T-esc-app", "软件内 Esc 先回桌面（吃掉这次按键，平板仍开）", "true|true|桌面",
                escApp.ToString().ToLowerInvariant() + "|" + t.IsOpen.ToString().ToLowerInvariant() + "|" + TabletState.Label(t.Current));

            bool escDesktop = t.Back();
            Case("V4", "T-esc-desktop", "桌面再 Esc 才关平板", "true|false",
                escDesktop.ToString().ToLowerInvariant() + "|" + t.IsOpen.ToString().ToLowerInvariant());

            bool escClosed = t.Back();
            Case("V4", "T-esc-closed", "平板没开时 Esc 交给厨房", "false", escClosed.ToString().ToLowerInvariant());

            var tab = new TabletState();
            tab.Toggle();
            bool openedOn = tab.IsOpen && tab.Current == TabletApp.Desktop;
            tab.OpenApp(TabletApp.Supply);
            tab.Toggle();
            Case("V4", "T-tab-toggle", "Tab 开 → 软件内再 Tab 直接关", "true|false",
                openedOn.ToString().ToLowerInvariant() + "|" + tab.IsOpen.ToString().ToLowerInvariant());

            // 平板开着时 Paused 为 true，Update 在 F / E 之前就 return —— 软件内 Esc 不可能穿透成厨房操作。
            Case("V4", "T-blocks-keys", "平板开着时 F / E 分支不可达（Paused=true）", "true",
                PauseGate.IsPaused(Inputs(true, false, true, true, false)).ToString().ToLowerInvariant());
        }

        /// <summary>四条营业时钟（待客 / 烘饼 / 加工 / 洗碗）同冻、恢复按实际 dt 不补时间。</summary>
        static void CheckFourClocks()
        {
            // 待客
            var m = M2Fixture.Legacy();
            m.Tick(30f, false);
            float waitBefore = m.waitingTime;
            m.Tick(60f, true);
            Case("V4", "C-wait-frozen", "待客时钟：营业 30 秒后暂停 60 秒", "30", m.waitingTime.ToString("0.###"));
            m.Tick(PauseGate.BusinessDelta(0.5f, false), false);
            Case("V4", "C-wait-resume", "恢复后按实际 dt 推进（不补 60 秒）", "30.5", m.waitingTime.ToString("0.###"));
            Require(waitBefore == 30f, "待客时钟起始值应为 30，实际 " + waitBefore);

            // 烘饼
            m = M2Fixture.Legacy();
            KitchenChecks.Batter(m);
            m.Press(Spot.Pan);
            m.Tick(15.99f, false);
            m.Tick(60f, true);
            Case("V4", "C-bake-frozen", "烘饼时钟：15.99 秒后暂停 60 秒", "15.99", m.bakeTime.ToString("0.###"));
            m.Tick(0.02f, false);
            Case("V4", "C-bake-resume", "恢复 0.02 秒即越过熟饼线（不补 60 秒）", "true",
                (m.bakeTime > 16f && !m.pan.burnt).ToString().ToLowerInvariant());

            // 加工：进度只能吃营业 dt
            m = M2Fixture.Legacy();
            m.Press(Spot.BowlShelf);
            m.Press(Spot.Flour);
            m.Work(Spot.Water, 1f);
            float progressBefore = m.held.progress;
            m.Work(Spot.Water, PauseGate.BusinessDelta(60f, true));
            Case("V4", "C-work-frozen", "加工时钟：1 秒后暂停 60 秒", progressBefore.ToString("0.###"),
                m.held.progress.ToString("0.###"));
            m.Work(Spot.Water, PauseGate.BusinessDelta(0.99f, false));
            m.Work(Spot.Water, PauseGate.BusinessDelta(0.01f, false));
            Case("V4", "C-work-resume", "恢复后 1 秒完成接水且不另扣面粉", "WetBowl|7",
                m.held.kind + "|" + m.flourStock);

            // 洗碗：W1 落地后补齐第四条时钟，进度只能吃营业 dt
            m = M2Fixture.Legacy();
            Require(m.StartWash(), "空手时应能启动洗碗");
            m.Tick(PauseGate.BusinessDelta(0.99f, false), false);
            float washBefore = m.wash.Elapsed;
            m.Tick(PauseGate.BusinessDelta(60f, true), false);
            Case("V4", "C-wash-frozen", "洗碗时钟：0.99 秒后暂停 60 秒", washBefore.ToString("0.###"),
                m.wash.Elapsed.ToString("0.###"));
            Case("V4", "C-wash-resume-not-early", "暂停期间不产盘、恢复前手上仍空", "false|true",
                (m.held != null).ToString().ToLowerInvariant() + "|" + m.wash.Running.ToString().ToLowerInvariant());
            m.Tick(PauseGate.BusinessDelta(0.01f, false), false);
            Case("V4", "C-wash-resume-finish", "恢复后只补 0.01 秒（累计 1.00 秒）不产盘", "1|false|true",
                m.wash.Elapsed.ToString("0.###") + "|" + (m.held != null).ToString().ToLowerInvariant() + "|" + m.wash.Running.ToString().ToLowerInvariant());
            m.Tick(PauseGate.BusinessDelta(1f, false), false);
            Case("V4", "C-wash-finish-once", "再补 1 秒到 2 秒，恰产 1 盘且演出结束", "Plate|false",
                (m.held != null ? m.held.kind.ToString() : "null") + "|" + m.wash.Running.ToString().ToLowerInvariant());

            Notes.Add("V4 四条营业时钟（待客 / 烘饼 / 加工 / 洗碗）均已实现并同冻；洗碗时钟的逐秒演出与烟雾表现另判 V14。");
        }

        /// <summary>
        /// V5 / U1：设置默认 1 / 1 / 60，音量换算唯一口径 percent/100，
        /// 越界拒绝、单键损坏只回该键默认、回合重开不清设置、不动关键 SFX（不跨总线）。
        /// </summary>
        public static void RunSettings()
        {
            ClearRows();
            CheckSettingsDefaults();
            CheckVolumeMapping();
            CheckPersistence();
            CheckCorruption();

            int fail = 0;
            foreach (M2Row r in Rows) if (r.verdict != "PASS") fail++;
            Require(fail == 0, "V5 有 " + fail + " 条用例不符（见 V5-cases.csv）");
            // 1 + 5 + 6 + 4 = 16
            Require(Rows.Count == 16, "V5 用例数应为 16（1+5+6+4），实际 " + Rows.Count);
        }

        static void CheckSettingsDefaults()
        {
            var empty = new MemoryStore();
            var s = new LocalSettings(empty);
            Case("V5", "S-defaults", "首次启动（三键都不存在）", "1|1|60",
                (s.lightsOn ? 1 : 0) + "|" + (s.bgmOn ? 1 : 0) + "|" + s.musicVolume);
            Case("V5", "S-keys-frozen", "三个键名（改动须改文档留痕）",
                "hina.settings.v1.lightsOn|hina.settings.v1.bgmOn|hina.settings.v1.musicVolume",
                LocalSettings.KeyLights + "|" + LocalSettings.KeyBgm + "|" + LocalSettings.KeyVolume);
        }

        /// <summary>0 / 60 / 100 % 对应 0 / 0.6 / 1；越界按默认回退，不产生跨总线写入。</summary>
        static void CheckVolumeMapping()
        {
            Case("V5", "S-vol-0", "音量 0%", "0", LocalSettings.VolumeFromPercent(0).ToString("0.###"));
            Case("V5", "S-vol-60", "音量 60%（默认）", "0.6", LocalSettings.VolumeFromPercent(60).ToString("0.###"));
            Case("V5", "S-vol-100", "音量 100%", "1", LocalSettings.VolumeFromPercent(100).ToString("0.###"));
            Case("V5", "S-vol-invalid", "音量 150%（越界回默认 60%）", "0.6", LocalSettings.VolumeFromPercent(150).ToString("0.###"));

            var store = new MemoryStore();
            var s = new LocalSettings(store);
            bool okHigh = s.SetMusicVolume(101);
            bool okLow = s.SetMusicVolume(-1);
            Case("V5", "S-reject-over", "设 101% 被拒且不改当前值", "false|60",
                okHigh.ToString().ToLowerInvariant() + "|" + s.musicVolume);
            Case("V5", "S-reject-under", "设 -1% 被拒且不改当前值", "false|60",
                okLow.ToString().ToLowerInvariant() + "|" + s.musicVolume);

            // 不跨总线：设置对象只许有这三个字段，不得出现 sfx / 关键音效音量之类的字段。
            var names = new List<string>();
            foreach (System.Reflection.FieldInfo f in typeof(LocalSettings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                names.Add(f.Name);
            names.Sort(StringComparer.Ordinal);
            Case("V5", "S-no-sfx-field", "设置里没有关键 SFX 字段（BGM 开关不控关键音效）", "bgmOn,lightsOn,musicVolume",
                string.Join(",", names.ToArray()));
        }

        /// <summary>改值后重新读同一份存储要复原（对应“退出再启动一次值保留”）。</summary>
        static void CheckPersistence()
        {
            var store = new MemoryStore();
            var s = new LocalSettings(store);
            s.SetLights(false);
            s.SetBgm(false);
            s.SetMusicVolume(30);
            var again = new LocalSettings(store);
            Case("V5", "S-save-reload", "改 0 / 0 / 30 后重新载入", "0|0|30",
                (again.lightsOn ? 1 : 0) + "|" + (again.bgmOn ? 1 : 0) + "|" + again.musicVolume);

            // 回合重开清营业数据，但设置不在模型里，必须原样保留。
            var m = M2Fixture.Legacy();
            m.Reset();
            Case("V5", "S-restart-keeps", "重开回合不清设置", "0|0|30",
                (again.lightsOn ? 1 : 0) + "|" + (again.bgmOn ? 1 : 0) + "|" + again.musicVolume);
            Case("V5", "S-restart-model-untouched", "重开后模型仍从 200 开局（设置与回合解耦）", "200", m.balance.ToString());
        }

        /// <summary>单键缺失 / 损坏 / 越界只回该键默认值，不影响其他键。</summary>
        static void CheckCorruption()
        {
            var flag = new MemoryStore();
            flag.SetInt(LocalSettings.KeyLights, 7);
            Case("V5", "S-corrupt-flag", "灯键 = 7（非 0 / 1）", "1", (new LocalSettings(flag).lightsOn ? 1 : 0).ToString());

            var vol = new MemoryStore();
            vol.SetInt(LocalSettings.KeyVolume, 250);
            Case("V5", "S-corrupt-volume", "音量键 = 250（越界）", "60", new LocalSettings(vol).musicVolume.ToString());

            var iso = new MemoryStore();
            iso.SetInt(LocalSettings.KeyLights, 0);
            iso.SetInt(LocalSettings.KeyVolume, 999);
            Case("V5", "S-corrupt-isolated", "灯键合法 0、音量键损坏 → 只回音量默认", "0|60",
                (new LocalSettings(iso).lightsOn ? 1 : 0) + "|" + new LocalSettings(iso).musicVolume);

            var missing = new MemoryStore();
            missing.SetInt(LocalSettings.KeyBgm, 0);
            Case("V5", "S-corrupt-missing", "只存了 bgm=0，其余键缺失", "1|0|60",
                (new LocalSettings(missing).lightsOn ? 1 : 0) + "|" + (new LocalSettings(missing).bgmOn ? 1 : 0) + "|" + new LocalSettings(missing).musicVolume);
        }

        // ─── V0b：双轨（E1）────────────────────────────────────────────────

        /// <summary>
        /// V0b：旧模式与正式模式必须并存且互不污染。
        /// 旧模式默认构造（第三参数 false）：粉 8 / 六料各 4 / 三单终值 700 / 采购命令一律无效。
        /// 正式模式（第三参数 true）：粉 8 / 土豆 4 / 其余 0 / 开局 200 / 命令可用。
        /// 任何一侧的改动都不得让另一侧的字段或终值漂移。
        /// </summary>
        public static void RunDualTrack()
        {
            ClearRows();
            KitchenModel oldMode = M2Fixture.Legacy();
            KitchenModel formal = M2Fixture.Formal();

            Case("V0b", "D-legacy-off", "默认构造的 EconomyEnabled", "false", oldMode.EconomyEnabled ? "true" : "false");
            Case("V0b", "D-formal-on", "第三参数 true 的 EconomyEnabled", "true", formal.EconomyEnabled ? "true" : "false");

            Case("V0b", "D-legacy-stock", "旧模式六料货架份数",
                Repeat(M2Contract.LegacyShelfEach, 6), ShelfText(oldMode));
            Case("V0b", "D-formal-stock", "正式模式六料货架份数（土豆 4、其余 0）",
                "4|0|0|0|0|0", ShelfText(formal));

            Case("V0b", "D-legacy-flour", "旧模式面粉", M2Contract.LegacyFlour.ToString(), oldMode.flourStock.ToString());
            Case("V0b", "D-formal-flour", "正式模式面粉", M2Contract.FormalFlour.ToString(), formal.flourStock.ToString());

            Case("V0b", "D-legacy-commands", "旧模式下解锁 / 订货 / 收货 / 取货四条命令",
                "false|false|false|false", LegacyCommandText(oldMode));
            Case("V0b", "D-formal-commands", "正式模式下同一组命令（未解锁前取料也应被拒）",
                "true|false|false|false", FormalCommandText(formal));

            var oldPrices = new List<string>();
            var formalPrices = new List<string>();
            for (int i = 0; i < Orders.All.Length; i++)
            {
                oldPrices.Add(Orders.All[i].price.ToString());
                formalPrices.Add(Orders.All[i].price.ToString());
            }
            Case("V0b", "D-orders-same", "两种模式下三单售价一致", "100/160/240", string.Join("/", oldPrices.ToArray()));
            Case("V0b", "D-config-seconds", "两种模式的加工 / 烘饼秒数", "2|8|2|8",
                oldMode.config.processingSeconds + "|" + oldMode.config.bakingStageSeconds +
                "|" + formal.config.processingSeconds + "|" + formal.config.bakingStageSeconds);

            Require(Rows.Count == 10, "V0b 用例数应为 10，实际 " + Rows.Count);
        }

        // ─── V6：五项免费解锁（E1）──────────────────────────────────────────

        /// <summary>
        /// V6（E1 模型层）：五项教学解锁各扣 0、只执行一次、不送料；
        /// 连续点 10 次只产生一次事件；已购仍可付费订货（这里只验"解锁不阻断订货"）。
        /// 灰态 / 勾 / 已购买的界面证据归 U2。
        /// </summary>
        public static void RunUnlocks()
        {
            ClearRows();
            KitchenModel m = M2Fixture.Formal();
            CommerceState c = m.commerce;

            Case("V6", "U-start-unlocked", "开局已会的项数（只有土豆）", "1", c.UnlockedCount.ToString());
            Case("V6", "U-start-locked", "开局仍锁着的项数", "5", c.LockedCount.ToString());

            string why;
            bool potatoAgain = c.TryUnlock(Ingredient.Potato, out why);
            Case("V6", "U-potato-reject", "对土豆再点一次解锁", "false|200",
                (potatoAgain ? "true" : "false") + "|" + m.balance);

            bool allOk = true;
            foreach (IngredientDef def in Ingredients.All)
            {
                if (def.id == Ingredient.Potato) continue;
                if (!c.TryUnlock(def.id, out why)) allOk = false;
            }
            Case("V6", "U-five-ok", "五项逐一解锁是否都成功", "true", allOk ? "true" : "false");
            Case("V6", "U-balance-free", "五项解锁后余额（各扣 0）", "200", m.balance.ToString());
            Case("V6", "U-locked-all", "全部解锁后仍锁着的项数", "0", c.LockedCount.ToString());

            // 连点 10 次：只允许一次解锁事件、余额不动、库存不动。
            KitchenModel r = M2Fixture.Formal();
            int before = r.balance;
            int events0 = CountEvents(r.commerce, ":Floss:");
            for (int i = 0; i < 10; i++) r.commerce.TryUnlock(Ingredient.Floss, out why);
            int events1 = CountEvents(r.commerce, ":Floss:");
            Case("V6", "U-repeat-10-events", "同一项连点 10 次的解锁事件增量", "1", (events1 - events0).ToString());
            Case("V6", "U-repeat-10-balance", "同一项连点 10 次后的余额", before.ToString(), r.balance.ToString());
            Case("V6", "U-no-stock", "解锁不送料（肉松货架份数）", "0", r.commerce.StockOf(SupplySku.Floss).ToString());

            KitchenModel legacy = M2Fixture.Legacy();
            string lw;
            Case("V6", "U-old-mode-reject", "旧模式下解锁命令", "false",
                (legacy.commerce.TryUnlock(Ingredient.Floss, out lw) ? "true" : "false"));

            KitchenModel t = M2Fixture.Formal();
            string tw;
            bool lockedTake = t.commerce.TryTakeStock(SupplySku.Floss, out tw);
            t.commerce.TryUnlock(Ingredient.Floss, out tw);
            bool unlockedTake = t.commerce.TryTakeStock(SupplySku.Floss, out tw);
            Case("V6", "U-take-locked", "未解锁时取料被拒", "false", lockedTake ? "true" : "false");
            Case("V6", "U-take-after-unlock", "解锁但库存为 0 时取料仍被拒（解锁不送料）", "false",
                unlockedTake ? "true" : "false");

            // 已购仍能付费订货：解锁后下单成功，说明解锁没有把这项从商城下架。
            KitchenModel buy = M2Fixture.Formal();
            string bw;
            buy.commerce.TryUnlock(Ingredient.Floss, out bw);
            bool bought = buy.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out bw);
            Case("V6", "U-still-orderable", "已解锁项仍可付费订货", "true|180",
                (bought ? "true" : "false") + "|" + buy.balance);

            PushArtifact("UNLOCK-EVENTS", string.Join(" / ", buy.commerce.events.ToArray()));

            int fail = CountFailures();
            Require(fail == 0, "V6 有 " + fail + " 条用例不符");
            Require(Rows.Count == 13, "V6 用例数应为 13，实际 " + Rows.Count);
        }

        // ─── V7：下单即出箱、补货恰一次（E1）────────────────────────────────

        /// <summary>
        /// V7（E1 模型层）：下单扣款一次并在同一个调用里生成箱子（没有配送时钟）；
        /// 对箱 F 才按份数入库、箱子随即消失；连按 10 次只补一次；已有箱未收时下单被拒且零修改。
        /// 真实箱子的场景表现与按 F 的画面归 E2。
        /// </summary>
        public static void RunSupply()
        {
            ClearRows();
            KitchenModel m = M2Fixture.Formal();
            CommerceState c = m.commerce;
            string why;

            // 先解锁要用到的两项，再下一车混装：面粉 1 包 + 肉松 1 包 = 40。
            c.TryUnlock(Ingredient.Floss, out why);
            var cart = new List<CartLine> { new CartLine(SupplySku.Flour, 1), new CartLine(SupplySku.Floss, 1) };
            bool submitted = c.TrySubmitOrder(cart, out why);
            Case("V7", "B-submit-box", "下单后是否立刻有箱子（无配送时钟）", "true", c.BoxWaiting ? "true" : "false");
            Case("V7", "B-submit-balance", "下单扣款一次（200 − 40）", "160", m.balance.ToString());
            Case("V7", "B-submit-stock", "下单时不入库（肉松仍 0）", "0", c.StockOf(SupplySku.Floss).ToString());
            Case("V7", "B-submit-id", "箱子上带本回合 ID", "R1-BOX1", c.Box == null ? "" : c.Box.boxId);

            Case("V7", "B-receive-stock", "对箱补货后肉松份数（1 包 × 2）", "received|2", ReceiveText(m, out why) + "|" + c.StockOf(SupplySku.Floss));
            Case("V7", "B-receive-flour", "对箱补货后面粉份数（8 + 1 包 × 4）", "12", c.StockOf(SupplySku.Flour).ToString());
            Case("V7", "B-receive-box-gone", "补货后箱子消失", "false", c.BoxWaiting ? "true" : "false");

            bool twice = c.TryReceiveBox(out why);
            Case("V7", "B-receive-twice", "对已收的箱再按一次 F", "false", twice ? "true" : "false");

            // 连按 10 次：只补一次、只消失一次、库存只加一车。
            KitchenModel r = M2Fixture.Formal();
            string rw;
            r.commerce.TryUnlock(Ingredient.Floss, out rw);
            r.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out rw);
            int stock0 = r.commerce.StockOf(SupplySku.Floss);
            int ev0 = CountEvents(r.commerce, "receive:");
            for (int i = 0; i < 10; i++) r.commerce.TryReceiveBox(out rw);
            int stock1 = r.commerce.StockOf(SupplySku.Floss);
            int ev1 = CountEvents(r.commerce, "receive:");
            Case("V7", "B-repeat-10-stock", "连按 10 次 F 的库存增量（只补一车）", "2", (stock1 - stock0).ToString());
            Case("V7", "B-repeat-10-events", "连按 10 次 F 的收货事件数", "1", (ev1 - ev0).ToString());

            // 已有箱未收时再下单：拒绝且四字段零修改。
            KitchenModel s = M2Fixture.Formal();
            string sw;
            s.commerce.TryUnlock(Ingredient.Floss, out sw);
            s.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out sw);
            int bal0 = s.balance;
            string id0 = s.commerce.Box == null ? "" : s.commerce.Box.boxId;
            bool second = s.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Ham), out sw);
            Case("V7", "B-second-submit-rejected", "箱未收时再下单", "false", second ? "true" : "false");
            Case("V7", "B-second-submit-zero", "被拒后余额与箱 ID 不变", bal0 + "|" + id0,
                s.balance + "|" + (s.commerce.Box == null ? "" : s.commerce.Box.boxId));

            // 手不空时对箱按 F：不吞 held、箱仍在。
            KitchenModel h = M2Fixture.Formal();
            string hw;
            h.commerce.TryUnlock(Ingredient.Floss, out hw);
            h.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out hw);
            h.held = new Item(Kind.Bowl);
            bool blocked = h.commerce.TryReceiveBox(out hw);
            Case("V7", "B-held-blocks", "手不空时对箱按 F", "false|true|true",
                (blocked ? "true" : "false") + "|" + (h.commerce.BoxWaiting ? "true" : "false") + "|" + (h.held != null ? "true" : "false"));

            // 非法购物车：空车 / 同 SKU 多行合并 / 单行溢出。
            KitchenModel e = M2Fixture.Formal();
            string ew0;
            Case("V7", "B-empty-cart", "空购物车下单", "false", (e.commerce.TrySubmitOrder(new List<CartLine>(), out ew0) ? "true" : "false"));
            Case("V7", "B-empty-cart-zero", "空车被拒后余额与箱不变", "200|false",
                e.balance + "|" + (e.commerce.BoxWaiting ? "true" : "false"));

            KitchenModel mix = M2Fixture.Formal();
            string mw;
            mix.commerce.TryUnlock(Ingredient.Floss, out mw);
            var twoLines = new List<CartLine> { new CartLine(SupplySku.Floss, 1), new CartLine(SupplySku.Floss, 2) };
            mix.commerce.TrySubmitOrder(twoLines, out mw);
            Case("V7", "B-merge-same-sku", "同 SKU 两行合并后的包数", "3", mix.commerce.Box == null ? "" : mix.commerce.Box.PacksOf(SupplySku.Floss).ToString());
            Case("V7", "B-mix-total", "混装总额（60）", "140", mix.balance.ToString());

            bool overflow = mix.commerce.TrySubmitOrder(new List<CartLine> { new CartLine(SupplySku.Flour, CommerceState.MaxPacksPerLine + 1) }, out mw);
            Case("V7", "B-cart-overflow", "单行包数超上限", "false", overflow ? "true" : "false");

            // 重开清箱子与购物车状态。
            KitchenModel rs = M2Fixture.Formal();
            string xw;
            rs.commerce.TryUnlock(Ingredient.Floss, out xw);
            rs.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out xw);
            rs.Reset();
            Case("V7", "B-reset-clears", "重开后箱子与解锁", "false|1",
                (rs.commerce.BoxWaiting ? "true" : "false") + "|" + rs.commerce.UnlockedCount);

            // ─── E2：正式 active shelf 表、零工序直接就绪、空架提示、奶油 5 份工厂 ───
            // 场景侧落点（三新架 / 补货窗 / 水槽的实体工位与外观）归 E2 取证录像与截图，
            // 本组只判「模型层有没有给这六种原料一条真实取货路径」。

            // 六架逐一实取：每架空手按 F 都要拿到 rawKind，库存各减 1。
            KitchenModel sh = M2Fixture.Formal();
            Spot[] formal = Ingredients.FormalShelfSpots;
            int reachable = 0, kindsOk = 0;
            foreach (Spot spot in formal)
            {
                IngredientDef def;
                Ingredients.TryFromFormalShelf(spot, out def);
                // 正式模式开局只有土豆 4 份、其余五种是 0（V8 要求），
                // 这里补一份库存，测的是「这六架各自是不是真的取货路径」，不掺经济初始值。
                sh.shelfStock[def.id] = 1;
                int before; sh.shelfStock.TryGetValue(def.id, out before);
                bool took = sh.Press(spot);
                bool kindOk = took && sh.held != null && sh.held.kind == def.rawKind;
                int after; sh.shelfStock.TryGetValue(def.id, out after);
                if (took && after == before - 1) reachable++;
                if (kindOk) kindsOk++;
                sh.held = null;
            }
            // M4-I1：正式常温室只剩土豆/肉松/巧克力三架；冷料走冷柜页与厨房冰箱。
            Case("V7", "S-formal-ambient-three", "正式常温室三架各自能否空手取货并扣 1 份", "3|3",
                reachable + "|" + kindsOk);
            IngredientDef coldDef;
            bool coldDirect = Ingredients.TryFromFormalShelf(Spot.HamShelf, out coldDef)
                || Ingredients.TryFromFormalShelf(Spot.StrawberryShelf, out coldDef)
                || Ingredients.TryFromFormalShelf(Spot.CreamShelf, out coldDef);
            Case("V7", "S-formal-cold-not-direct", "M4-I1 冷料三架不再走正式常温室直接取货", "false",
                coldDirect ? "true" : "false");
            Case("V7", "S-legacy-three", "旧静态三架不受影响（E2 边界①）", "3",
                Ingredients.ShelfSpots.Length.ToString());

            // 零工序原料：拿起来就是可直接加料的成品形态，不能读 stepVerbs[0]（E2 边界③）。
            // 同上，正式开局库存是 0，先各补一份再按 F。
            KitchenModel zp = M2Fixture.Formal();
            zp.shelfStock[Ingredient.Floss] = 1;
            zp.Press(Spot.FlossShelf);
            string flossKind = zp.held == null ? "null" : zp.held.kind.ToString();
            // M4-F1：整颗草莓改走冷柜取料 + 厨房冰箱加工；这里只保留仍未改语义的肉松。
            Case("V7", "S-zero-prep-ready", "肉松拿起来即是成品形态（草莓已转 M4-F1）", "FlossJar",
                flossKind);

            // 奶油来源已从 CreamShelf 迁到冷柜（M4-I1/I3）。正式小碗的一盘一份与奶油工厂
            // 在 Q1 才收口，因此 V7 这里只验证新的冷柜取料门槛，不把旧的 5 份工厂当成仍可用。
            KitchenModel cr = M2Fixture.Formal();
            cr.coldStock[Ingredient.Cream] = 1;
            string creamWhy;
            cr.commerce.TryUnlock(Ingredient.Cream, out creamWhy);
            bool noBowlTake = cr.commerce.TryTakeCold(SupplySku.Cream, out creamWhy);
            KitchenModel crBowl = new KitchenModel(M2Fixture.FormalConfigSample(), null, true, true);
            crBowl.SetBusinessOpen(true);
            crBowl.coldStock[Ingredient.Cream] = 1;
            crBowl.commerce.TryUnlock(Ingredient.Cream, out creamWhy);
            crBowl.held = new Item(Kind.SmallBowl, true);
            bool bowlTake = crBowl.commerce.TryTakeCold(SupplySku.Cream, out creamWhy);
            string bowlKind = crBowl.held == null ? "null" : crBowl.held.kind.ToString();
            Case("V7", "S-cream-cold-gate", "M4-I3 淡奶油必须拿空小碗从冷柜取出", "false|true|CreamBottle",
                noBowlTake.ToString().ToLowerInvariant() + "|" + bowlTake.ToString().ToLowerInvariant() + "|" + bowlKind);

            // 空架提示：库存为 0 时拒绝取货，且提示要说出「已用完」而不是静默失败。
            KitchenModel em = M2Fixture.Formal();
            em.shelfStock[Ingredient.Floss] = 0;
            bool emptyTake = em.Press(Spot.FlossShelf);
            Case("V7", "S-empty-shelf", "空架按 F 的返回与提示", "false|true",
                (emptyTake ? "true" : "false") + "|" + (em.message != null && em.message.Contains("已用完") ? "true" : "false"));

            PushArtifact("BOX-EVENTS", string.Join(" / ", r.commerce.events.ToArray()));
            PushArtifact("STOCK-LEDGER", BuildStockLedger(m));
            PushArtifact("SHELF-LEDGER", ShelfText(sh));

            int fail = CountFailures();
            Require(fail == 0, "V7 有 " + fail + " 条用例不符");
            Require(Rows.Count == 25, "V7 用例数应为 25（19 + M4 冷料分流后的六条），实际 " + Rows.Count);
        }

        // ─── V8：禁止负余额与标准账（E1）─────────────────────────────────────

        /// <summary>
        /// V8（E1 模型层）：正式开局 8 / 4 / 其余 0、余额 200；余额不足一律拒绝且失败零修改；
        /// 标准六节点 200→300→300→200→360→600，任何一步都不为负。
        /// 真实键鼠、无注入的三单整局归 Q2 的 full-session 录像，本组只判模型账。
        /// </summary>
        public static void RunEconomy()
        {
            ClearRows();
            KitchenModel m = M2Fixture.Formal();

            Case("V8", "E-balance-200", "正式开局余额", M2Contract.FormalBalance.ToString(), m.balance.ToString());
            Case("V8", "E-flour-8", "正式开局面粉", M2Contract.FormalFlour.ToString(), m.flourStock.ToString());
            Case("V8", "E-potato-4", "正式开局土豆份数", M2Contract.FormalPotato.ToString(), m.commerce.StockOf(SupplySku.Potato).ToString());
            Case("V8", "E-other-zero", "正式开局其余五个货架", "0|0|0|0|0", OtherShelfText(m));

            // 余额 19：解锁仍可（免费），订货必须被拒且零修改。
            KitchenModel poor = M2Fixture.Formal();
            poor.balance = 19;
            string pw;
            bool poorUnlock = poor.commerce.TryUnlock(Ingredient.Floss, out pw);
            int balBefore = poor.balance;
            int stockBefore = poor.commerce.StockOf(SupplySku.Floss);
            bool poorOrder = poor.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out pw);
            Case("V8", "E-insufficient-unlock-ok", "余额 19 时免费解锁仍成功", "true|19",
                (poorUnlock ? "true" : "false") + "|" + (poorUnlock ? poor.balance.ToString() : balBefore.ToString()));
            Case("V8", "E-insufficient-reject", "余额 19 时下 20 的单", "false", poorOrder ? "true" : "false");
            Case("V8", "E-insufficient-zero", "被拒后余额 / 库存 / 箱 / 车全部不变",
                balBefore + "|" + stockBefore + "|false",
                poor.balance + "|" + poor.commerce.StockOf(SupplySku.Floss) + "|" + (poor.commerce.BoxWaiting ? "true" : "false"));

            // 余额恰好 20：成功并归 0（边界上允许，不允许扣成负）。
            KitchenModel exact = M2Fixture.Formal();
            exact.balance = 20;
            string ew;
            exact.commerce.TryUnlock(Ingredient.Floss, out ew);
            bool exactOrder = exact.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out ew);
            Case("V8", "E-exact-20", "余额恰 20 下 20 的单", "true|0",
                (exactOrder ? "true" : "false") + "|" + exact.balance);

            // 标准六节点：200 →（首单收款）300 →（五项免费解锁）300 →（首批订货 100）200 →（次单 360）→（三单 600）
            KitchenModel std = M2Fixture.Formal();
            var nodes = new List<string>();
            nodes.Add(std.balance.ToString());
            M2Fixture.DeliverAndCash(std, M2Fixture.PlateOf(Orders.All[0]));
            nodes.Add(std.balance.ToString());
            string uw;
            foreach (IngredientDef def in Ingredients.All)
                if (def.id != Ingredient.Potato) std.commerce.TryUnlock(def.id, out uw);
            nodes.Add(std.balance.ToString());
            var firstBatch = new List<CartLine>
            {
                new CartLine(SupplySku.Flour, 1), new CartLine(SupplySku.Potato, 1),
                new CartLine(SupplySku.Ham, 1), new CartLine(SupplySku.Floss, 1),
                new CartLine(SupplySku.Strawberry, 1),
            };
            string ow;
            Require(std.commerce.TrySubmitOrder(firstBatch, out ow), "首批订货应成功：" + ow);
            nodes.Add(std.balance.ToString());
            string rw;
            Require(std.commerce.TryReceiveBox(out rw), "首批收货应成功：" + rw);
            M2Fixture.DeliverAndCash(std, M2Fixture.PlateOf(Orders.All[1]));
            nodes.Add(std.balance.ToString());
            M2Fixture.DeliverAndCash(std, M2Fixture.PlateOf(Orders.All[2]));
            nodes.Add(std.balance.ToString());

            string path = string.Join("→", nodes.ToArray());
            Case("V8", "E-six-nodes", "标准经济六节点", "200→300→300→200→360→600", path);

            int min = int.MaxValue;
            foreach (string n in nodes)
            {
                int v;
                if (int.TryParse(n, out v) && v < min) min = v;
            }
            Case("V8", "E-never-negative", "六节点中的最小余额（不得为负）", "200", min.ToString());
            Case("V8", "E-ending-600", "标准路径终值", M2Contract.FormalEnding.ToString(), std.balance.ToString());
            Case("V8", "E-all-orders-done", "三单收完", "true", (std.AllOrdersDone ? "true" : "false"));

            KitchenModel legacy = M2Fixture.Legacy();
            Case("V8", "E-legacy-untouched", "旧模式开局仍是 200 / 8 / 4", "200|8|4",
                legacy.balance + "|" + legacy.flourStock + "|" + legacy.potatoStock);

            // 库存对不上就取不到料：空架一律拒绝，不生成物件。
            KitchenModel empty = M2Fixture.Formal();
            string tw;
            empty.commerce.TryUnlock(Ingredient.Floss, out tw);
            bool takeEmpty = empty.commerce.TryTakeStock(SupplySku.Floss, out tw);
            Case("V8", "E-take-empty", "货架为 0 时取料", "false|true",
                (takeEmpty ? "true" : "false") + "|" + (empty.held == null ? "true" : "false"));

            // 有货时取一份：库存减 1、手上多一件原料；手不空时再取被拒且库存不变。
            KitchenModel take = M2Fixture.Formal();
            string kw;
            take.commerce.TryUnlock(Ingredient.Floss, out kw);
            take.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out kw);
            take.commerce.TryReceiveBox(out kw);
            int takeBefore = take.commerce.StockOf(SupplySku.Floss);
            bool takeOne = take.commerce.TryTakeStock(SupplySku.Floss, out kw);
            Case("V8", "E-take-one", "有货时取一份（库存 −1）", "true|" + (takeBefore - 1),
                (takeOne ? "true" : "false") + "|" + take.commerce.StockOf(SupplySku.Floss));
            int heldStock = take.commerce.StockOf(SupplySku.Floss);
            bool takeHeld = take.commerce.TryTakeStock(SupplySku.Floss, out kw);
            Case("V8", "E-take-held-blocked", "手不空时再取一份", "false|true|" + heldStock,
                (takeHeld ? "true" : "false") + "|" + (take.held != null ? "true" : "false") + "|" + take.commerce.StockOf(SupplySku.Floss));

            PushArtifact("ECONOMY", "start=" + M2Contract.FormalBalance + " path=" + path + " ending=" + std.balance);
            PushArtifact("INSUFFICIENT-BALANCE",
                "balance=19 unlock=ok order=rejected balance_after=" + poor.balance +
                " stock_after=" + poor.commerce.StockOf(SupplySku.Floss) +
                " box=" + (poor.commerce.BoxWaiting ? "waiting" : "none"));

            int fail = CountFailures();
            Require(fail == 0, "V8 有 " + fail + " 条用例不符");
            Require(Rows.Count == 16, "V8 用例数应为 16，实际 " + Rows.Count);
        }

        /// <summary>
        /// M2-W1（判据 V14）：洗碗与无限取盘。
        /// 断言只读模型状态与 WashState，不需要场景；场景侧（4 个脏盘外观、烟雾）归 S1 / 人工验收。
        /// </summary>
        public static void RunWash()
        {
            ClearRows();

            // 1) 空手短按 F：启动、1.99 秒还没出盘、2.00 秒恰好出一盘、再多推不出第二个。
            KitchenModel m = M2Fixture.Formal();
            Case("V14", "W-start", "空手在水槽按 F", "true", (m.StartWash() ? "true" : "false"));
            Case("V14", "W-running", "启动后处于演出中", "true", (m.wash.Running ? "true" : "false"));
            m.Tick(1.99f, false);
            Case("V14", "W-1.99", "1.99 秒时手上还没有盘", "none", m.held == null ? "none" : m.held.kind.ToString());
            Case("V14", "W-1.99-running", "1.99 秒时仍在演出", "true", (m.wash.Running ? "true" : "false"));
            m.Tick(0.01f, false);
            Case("V14", "W-2.00", "2.00 秒时手上恰好一个白方盘", "Plate|0",
                (m.held != null ? m.held.kind.ToString() : "none") + "|" + (m.held != null ? m.held.cakes.Count.ToString() : "-"));
            Case("V14", "W-2.00-stopped", "产出后演出结束", "false", (m.wash.Running ? "true" : "false"));
            m.Tick(5f, false);
            Case("V14", "W-once-only", "再推 5 秒不会出第二个盘", "Plate|1|0",
                (m.held != null ? m.held.kind.ToString() : "none") + "|" + CountHeldSimilar(m) + "|" + (m.held != null ? m.held.cakes.Count.ToString() : "-"));

            // 2) 持物拒绝，且不覆盖手里的东西。
            KitchenModel busy = M2Fixture.Formal();
            busy.held = new Item(Kind.Bowl);
            bool busyStart = busy.StartWash();
            Case("V14", "W-held-rejected", "手上有东西时启动", "false|Bowl",
                (busyStart ? "true" : "false") + "|" + busy.held.kind.ToString());
            Case("V14", "W-held-message", "提示先放下手里的东西", "true",
                (busy.message != null && busy.message.Contains("先放下手里的东西")) ? "true" : "false");
            Case("V14", "W-held-not-running", "被拒时没有开始计时", "false", (busy.wash.Running ? "true" : "false"));

            // 3) 连按 F：演出中再按不叠加、不重置。
            KitchenModel spam = M2Fixture.Formal();
            spam.StartWash();
            spam.Tick(1f, false);
            float before = spam.wash.Elapsed;
            bool second = spam.StartWash();
            Case("V14", "W-spam-second", "演出中再按一次", "false", (second ? "true" : "false"));
            Case("V14", "W-spam-elapsed", "再按不重置已走过的秒数", before.ToString("0.000"), spam.wash.Elapsed.ToString("0.000"));

            // 4) 暂停：营业 dt 为 0（Paused）时整段冻结；恢复后接着完成，不提前产盘。
            KitchenModel paused = M2Fixture.Formal();
            paused.StartWash();
            paused.Tick(0.5f, false);
            Case("V14", "W-remaining", "走 0.5 秒后剩余 1.5 秒", "1.500", paused.wash.Remaining.ToString("0.000"));
            Case("V14", "W-progress", "走 0.5 秒后进度 25%", "0.250", paused.wash.Progress.ToString("0.000"));
            paused.Tick(60f, true);           // 暂停 60 秒
            Case("V14", "W-pause-frozen", "暂停 60 秒后进度仍在 0.5", "0.500", paused.wash.Elapsed.ToString("0.000"));
            Case("V14", "W-pause-no-plate", "暂停期间不产盘", "none", paused.held == null ? "none" : paused.held.kind.ToString());
            paused.Tick(1.4f, false);
            Case("V14", "W-pause-not-early", "恢复后 1.4 秒（合计 1.9）仍不产盘", "none", paused.held == null ? "none" : paused.held.kind.ToString());
            paused.Tick(0.1f, false);
            Case("V14", "W-pause-finish", "合计 2.0 秒时产出一盘", "Plate", paused.held != null ? paused.held.kind.ToString() : "none");

            // 5) 非法 dt：NaN / ±Infinity / 负值都不推进，也不产盘。
            KitchenModel bad = M2Fixture.Formal();
            bad.StartWash();
            bad.Tick(float.NaN, false);
            bad.Tick(float.PositiveInfinity, false);
            bad.Tick(float.NegativeInfinity, false);
            bad.Tick(-1f, false);
            Case("V14", "W-bad-dt", "非法 dt 不推进进度", "0.000|none",
                bad.wash.Elapsed.ToString("0.000") + "|" + (bad.held == null ? "none" : bad.held.kind.ToString()));

            // 6) 无限取盘：连续 10 次「洗完 → 拿走 → 再洗」，每次恰好 1 盘，累计 10 盘。
            KitchenModel loop = M2Fixture.Formal();
            int produced = 0;
            for (int i = 0; i < 10; i++)
            {
                loop.held = null;                       // 玩家把上一只盘放到台面
                if (!loop.StartWash()) break;
                loop.Tick(WashState.Duration + 0.01f, false);
                if (loop.held != null && loop.held.kind == Kind.Plate && loop.held.cakes.Count == 0) produced++;
            }
            Case("V14", "W-loop-10", "连洗 10 次恰好 10 个干净盘", "10", produced.ToString());

            // 7) 4 个脏盘不安放在模型里：洗完 20 次模型侧也不应该多出任何"脏盘"状态。
            KitchenModel many = M2Fixture.Formal();
            for (int i = 0; i < 20; i++)
            {
                many.held = null;
                many.StartWash();
                many.Tick(WashState.Duration + 0.01f, false);
            }
            Case("V14", "W-20-no-dirty", "洗 20 次后模型里没有脏盘计数", "0", CountDirtyPlates(many).ToString());
            Case("V14", "W-20-last-plate", "第 20 次洗完手上仍是一只干净盘", "Plate",
                many.held != null ? many.held.kind.ToString() : "none");

            // 8) 交付盘不回收：正式模式交付后，装盘台不必再出现空盘。
            KitchenModel delivered = M2Fixture.Formal();
            delivered.slots[Spot.PlateShelf] = null;
            delivered.held = M2Fixture.PlateOf(Orders.All[0]);
            Require(delivered.Press(Spot.Delivery), "正式模式交付应成功");
            Case("V14", "W-delivered-no-plate", "正式交付后装盘台不自动补空盘", "none",
                delivered.slots[Spot.PlateShelf] == null ? "none" : delivered.slots[Spot.PlateShelf].kind.ToString());
            Case("V14", "W-delivered-handed-empty", "正式交付后手里也是空的", "none",
                delivered.held == null ? "none" : delivered.held.kind.ToString());

            // 9) 旧模式保持原行为（边界：不动 M0/M1 断言）。
            KitchenModel legacy = M2Fixture.Legacy();
            legacy.slots[Spot.PlateShelf] = null;
            legacy.held = M2Fixture.PlateOf(Orders.All[0]);
            Require(legacy.Press(Spot.Delivery), "旧模式交付应成功");
            Case("V14", "W-legacy-plate-returns", "旧模式交付后空盘仍回到装盘台", "Plate",
                legacy.slots[Spot.PlateShelf] != null ? legacy.slots[Spot.PlateShelf].kind.ToString() : "none");

            // 10) 重开归零：演出中途重开后不应残留进度。
            KitchenModel reset = M2Fixture.Formal();
            reset.StartWash();
            reset.Tick(1f, false);
            reset.Reset();
            Case("V14", "W-reset-clears", "重开后洗碗进度归零", "0.000|false",
                reset.wash.Elapsed.ToString("0.000") + "|" + (reset.wash.Running ? "true" : "false"));

            PushArtifact("WASH-CASES",
                "duration=" + WashState.Duration.ToString("0.0") +
                " loop=" + produced +
                " pause_frozen=0.500" +
                " delivered_plate_returns_legacy=true delivered_plate_returns_economy=false");

            int fail = CountFailures();
            Require(fail == 0, "V14 有 " + fail + " 条用例不符");
            Require(Rows.Count == 26, "V14 用例数应为 26，实际 " + Rows.Count);
        }

        /// <summary>手上是否只有一只盘子（W-once-only 用）。</summary>
        static int CountHeldSimilar(KitchenModel m)
        {
            return m.held != null && m.held.kind == Kind.Plate ? 1 : 0;
        }

        // ─── V3：未读按实际显示清除（U2）────────────────────────────────────

        /// <summary>
        /// V3（U2 可见性收口）：未读数与两级红点一致；打开桌面 / 别的软件不清；
        /// 只有真正画出来的条目才算已读；首条读掉后新交付的红点会重新亮。
        ///
        /// 界面绘制在 <c>KitchenHud.TabletReviews</c>，它把"这一帧画了几条"交给
        /// <see cref="KitchenModel.MarkReadUpTo(int)"/>。这里测的就是这条契约本身：
        /// 不是"打开评价页"清未读，而是"画出来几条清几条"。
        /// </summary>
        public static void RunUnread()
        {
            ClearRows();

            // 1) 未读 0/1/2/3 与红点条件（任一未读即亮）。
            var m = M2Fixture.Legacy();
            Case("V3", "N-unread-0", "未交付时的未读数与红点", "0|false",
                m.reviews.UnreadCount + "|" + m.HasUnreadReviews.ToString().ToLowerInvariant());
            DeliverAndAdvance(m);
            Case("V3", "N-unread-1", "交付一条后的未读数与红点", "1|true",
                m.reviews.UnreadCount + "|" + m.HasUnreadReviews.ToString().ToLowerInvariant());
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            Case("V3", "N-unread-3", "三条全未读", "3|true",
                m.reviews.UnreadCount + "|" + m.HasUnreadReviews.ToString().ToLowerInvariant());

            // 2) 打开桌面 / 打开别的软件都不清未读 —— 界面层不调用 MarkReadUpTo，模型侧就该纹丝不动。
            var d = M2Fixture.Legacy();
            DeliverAndAdvance(d);
            DeliverAndAdvance(d);
            int before = d.reviews.UnreadCount;
            var tab = new TabletState();
            tab.Open();                       // 打开平板 = 桌面页
            tab.OpenApp(TabletApp.Settings);  // 切到别的软件
            tab.OpenApp(TabletApp.Supply);
            tab.Back();
            Case("V3", "N-desktop-keeps", "开平板 / 切到别的软件后未读数", before.ToString(),
                d.reviews.UnreadCount.ToString());

            // 3) 画出来几条就清几条：只画 1 条 → 只剩 1 条已读。
            bool one = d.MarkReadUpTo(1) == 1;
            Case("V3", "N-visible-one", "只画 1 条时清掉的条数", "true|1",
                one.ToString().ToLowerInvariant() + "|" + d.reviews.UnreadCount);
            // 画第 2 条 → 再清 1 条。
            d.MarkReadUpTo(2);
            Case("V3", "N-visible-two", "画 2 条后剩余未读", "0", d.reviews.UnreadCount.ToString());
            // 全部读完后红点必须灭。
            Case("V3", "N-dot-off", "全读后的红点", "false", d.HasUnreadReviews.ToString().ToLowerInvariant());

            // 4) 重复绘制不再增事件：已读条目再画一遍不该有任何副作用。
            Case("V3", "N-repeat-noop", "已读条目重复绘制清掉 0 条", "0", d.MarkReadUpTo(2).ToString());

            // 5) 首条读掉后新交付 → 红点重新亮（这是 M1 的真实缺陷，B2 修的数据层，
            //    这里补的是"读掉之后再交付"这条 U2 路径）。
            var r = M2Fixture.Legacy();
            DeliverAndAdvance(r);
            r.MarkReadUpTo(1);
            bool wasClean = !r.HasUnreadReviews;
            DeliverAndAdvance(r);
            Case("V3", "N-relight", "读完后新交付重新亮红点", "true|1",
                (wasClean && r.HasUnreadReviews).ToString().ToLowerInvariant() + "|" + r.reviews.UnreadCount);

            // 6) 收钱 / 招呼不追加评价、不改变未读（防止"每帧重算"式的假已读）。
            var c = M2Fixture.Legacy();
            DeliverAndAdvance(c);
            int count0 = c.reviews.Count, unread0 = c.reviews.UnreadCount;
            c.Press(Spot.Delivery);
            Case("V3", "N-cash-stable", "收钱 / 招呼后的评价条数与未读", count0 + "|" + unread0,
                c.reviews.Count + "|" + c.reviews.UnreadCount);

            // 7) 非法可见条数：0 与负数都不清任何东西，也不改其他条目。
            var e = M2Fixture.Legacy();
            DeliverAndAdvance(e);
            DeliverAndAdvance(e);
            Case("V3", "N-zero-visible", "画 0 条时清掉的条数", "0", e.MarkReadUpTo(0).ToString());
            Case("V3", "N-negative-visible", "负数可见条数", "0", e.MarkReadUpTo(-3).ToString());
            Case("V3", "N-still-unread", "非法可见条数后仍未读", "2", e.reviews.UnreadCount.ToString());

            // 8) 重开清空未读（设置与照片不归这里）。
            e.Reset();
            Case("V3", "N-reset", "重开后的未读数与红点", "0|false",
                e.reviews.UnreadCount + "|" + e.HasUnreadReviews.ToString().ToLowerInvariant());

            PushArtifact("UNREAD-EVENTS",
                "unread_max=3 visible_one_clears=1 visible_two_clears=1 repeat_clears=0 desktop_clears=0"
                + " relight=true reset_clears=true");

            int fail = CountFailures();
            Require(fail == 0, "V3 有 " + fail + " 条用例不符");
            Require(Rows.Count == 14, "V3 用例数应为 14，实际 " + Rows.Count);
        }

        // ─── V9：排名与终局两态（U2）────────────────────────────────────────

        /// <summary>
        /// V9（U2）：第三单<b>交付瞬间</b>就记 999，不等末款到手；
        /// 末款未收时 `AllOrdersDone` 为 false、收后为 true；两态各重开一次都回初始。
        /// 三条评价在收钱前后都必须保留。
        /// </summary>
        public static void RunRanking()
        {
            ClearRows();

            var m = M2Fixture.Formal();
            Case("V9", "R-before", "未开张时的排名", "0", m.ranking.ToString());

            // 前两单正常走完。
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            Case("V9", "R-two-orders", "交付两单后仍未上榜", "0", m.ranking.ToString());

            // 第三单：只交付，不收钱。
            OrderDef third = m.book.Current;
            Item plate = m.EconomyEnabled ? M2Fixture.PlateOf(third) : M2Fixture.MakeFor(m, third);
            KitchenChecks.Deliver(m, plate);
            Case("V9", "R-deliver-instant", "第三单交付瞬间的排名（不等末款）", "999", m.ranking.ToString());
            Case("V9", "R-deliver-money", "第三单交付后桌上是待收款", third.price.ToString(), m.moneyOnTable.ToString());
            Case("V9", "R-deliver-not-done", "末款未收时的 AllOrdersDone", "false",
                m.AllOrdersDone.ToString().ToLowerInvariant());
            Case("V9", "R-deliver-reviews", "第三单交付后已有三条评价", "3", m.reviews.Count.ToString());

            // 收末款。
            KitchenChecks.Cash(m);
            Case("V9", "R-paid-done", "收完末款后的 AllOrdersDone", "true", m.AllOrdersDone.ToString().ToLowerInvariant());
            Case("V9", "R-paid-ranking", "收末款后排名不变", "999", m.ranking.ToString());
            Case("V9", "R-paid-reviews", "收末款后评价仍是三条", "3", m.reviews.Count.ToString());
            Case("V9", "R-no-next", "没有下一天入口（订单书已到末尾）", "true",
                m.book.Done.ToString().ToLowerInvariant());

            // 两态各重开一次：交付未收 / 已收，都必须回初始。
            var a = M2Fixture.Formal();
            DeliverAndAdvance(a);
            DeliverAndAdvance(a);
            DeliverOnly(a);
            int unpaidRank = a.ranking;
            a.Reset();
            Case("V9", "R-reset-unpaid", "交付未收状态下重开", "999>0|0|200|8|4",
                unpaidRank + ">" + a.ranking + "|" + a.reviews.Count + "|" + a.balance + "|" + a.flourStock + "|" + a.potatoStock);

            var b = M2Fixture.Formal();
            DeliverAndAdvance(b);
            DeliverAndAdvance(b);
            DeliverOnly(b);
            KitchenChecks.Cash(b);
            b.Reset();
            // 重开把订单书也复位了，所以 Done 必为 false——这正是"没有下一天入口"的实现方式。
            Case("V9", "R-reset-paid", "已收尾款状态下重开", "0|0|200|false",
                b.ranking + "|" + b.reviews.Count + "|" + b.balance + "|" + b.book.Done.ToString().ToLowerInvariant());

            var c = M2Fixture.Formal();
            DeliverAndAdvance(c);
            DeliverAndAdvance(c);
            DeliverOnly(c);
            int rankingBeforeRestart = c.ranking;
            c.Reset();
            c.SetBusinessOpen(true);
            DeliverAndAdvance(c);
            Case("V9", "R-ranking-again", "重开后重新走到第三单才再记排名", "true|0",
                (rankingBeforeRestart == 999).ToString().ToLowerInvariant() + "|" + c.ranking);

            PushArtifact("RANKING", "position=" + KitchenModel.TopRankingPosition
                + " deliver_instant=true paid_unchanged=true reset_clears=true");

            int fail = CountFailures();
            Require(fail == 0, "V9 有 " + fail + " 条用例不符");
            Require(Rows.Count == 13, "V9 用例数应为 13，实际 " + Rows.Count);
        }

        // ─── V10：平板布局与空态（U2 / A1b）────────────────────────────────

        /// <summary>
        /// V10（U2 侧可自动化的部分）：桌面与五软件的设计空间矩形不出 1440×900 画布；
        /// 在 1280×720 与 1920×1080 下缩放置中后仍完整落在窗口内（裁切 0）；
        /// 三顾客的姓名 / 顾客 ID / 照片键逐条对应；空态与已购态的条件函数可判。
        ///
        /// 真实像素截图（`unlock-states.png`、`end-state.png`）与两分辨率人工查看仍归 CP2 人工项。
        /// </summary>
        public static void RunLayout()
        {
            ClearRows();

            // 1) 设计空间内不越界。
            Case("V10", "L-canvas", "设计画布 1440×900", "1440|900",
                TabletLayout.DesignWidth.ToString("0") + "|" + TabletLayout.DesignHeight.ToString("0"));
            Case("V10", "L-shell", "平板外框在设计画布内", "true", TabletLayout.Inside(TabletLayout.Shell).ToString().ToLowerInvariant());
            Case("V10", "L-appcard", "软件内容卡在设计画布内", "true", TabletLayout.Inside(TabletLayout.AppCard).ToString().ToLowerInvariant());
            Case("V10", "L-back", "返回按钮在设计画布内", "true", TabletLayout.Inside(TabletLayout.BackButton).ToString().ToLowerInvariant());
            Case("V10", "L-tiles", "五个软件方块都在设计画布内", "true",
                (TabletLayout.Inside(TabletLayout.Tile(0)) && TabletLayout.Inside(TabletLayout.Tile(4))).ToString().ToLowerInvariant());

            // 2) 两个分辨率下缩放置中后不出窗口（裁切遮挡 0）。
            float[] widths = { 1280f, 1920f };
            float[] heights = { 720f, 1080f };
            for (int i = 0; i < widths.Length; i++)
            {
                bool fits = TabletLayout.FitsOnScreen(TabletLayout.Shell, widths[i], heights[i])
                         && TabletLayout.FitsOnScreen(TabletLayout.AppCard, widths[i], heights[i])
                         && TabletLayout.FitsOnScreen(TabletLayout.BackButton, widths[i], heights[i]);
                Case("V10", "L-fit-" + widths[i].ToString("0") + "x" + heights[i].ToString("0"),
                    "该分辨率下外框 / 内容卡 / 返回按钮都不出窗口", "true", fits.ToString().ToLowerInvariant());
            }
            Case("V10", "L-scale-uniform", "缩放取宽高较小者（保持比例）", "0.8|1.2",
                TabletLayout.Scale(1280f, 720f).ToString("0.0") + "|" + TabletLayout.Scale(1920f, 1080f).ToString("0.0"));
            // 1280×720 是 16:9，比设计基准 1.6 更宽 → 左右各有 64px 留白，这正是"居中"的结果。
            Case("V10", "L-offset", "更宽的窗口左右居中", "64.0|0.0",
                TabletLayout.OffsetX(1280f, 720f).ToString("0.0") + "|" + TabletLayout.OffsetY(1280f, 720f).ToString("0.0"));
            Case("V10", "L-scale-invalid", "非法分辨率返回 0 而不是 NaN", "0|0",
                TabletLayout.Scale(0f, 720f).ToString("0") + "|" + TabletLayout.Scale(float.NaN, 720f).ToString("0"));

            // 3) 三顾客逐条对应（姓名 / ID / 照片键）。
            var m = M2Fixture.Formal();
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            DeliverAndAdvance(m);
            var names = new List<string>();
            var custs = new List<string>();
            var photos = new List<string>();
            foreach (ReviewEntry e in m.reviews.Entries) { names.Add(e.customerName); custs.Add(e.customerId); photos.Add(e.photoKey); }
            Case("V10", "L-names", "三条评价的顾客姓名", "周一困,甄会烙,米吃饱", string.Join(",", names.ToArray()));
            Case("V10", "L-ids", "三条评价的顾客 ID", "Customer01,Customer02,Customer03", string.Join(",", custs.ToArray()));
            Case("V10", "L-photos", "三条评价的照片键", "review/ORDER-01,review/ORDER-02,review/ORDER-03", string.Join(",", photos.ToArray()));

            // 4) 空态与已购态的条件（界面据此渲染，不靠截图判断）。
            var empty = M2Fixture.Formal();
            Case("V10", "L-empty-reviews", "无评价时的空态文案条件", "暂无评分", empty.reviews.AverageStarsText);
            Case("V10", "L-empty-unread", "无评价时无红点", "false", empty.HasUnreadReviews.ToString().ToLowerInvariant());
            Case("V10", "L-owned-start", "开局只有土豆算已购", "true|false",
                empty.commerce.Unlocked(Ingredient.Potato).ToString().ToLowerInvariant() + "|" +
                empty.commerce.Unlocked(Ingredient.Ham).ToString().ToLowerInvariant());
            string why;
            empty.commerce.TryUnlock(Ingredient.Ham, out why);
            Case("V10", "L-owned-after", "解锁后火腿显示已购", "true",
                empty.commerce.Unlocked(Ingredient.Ham).ToString().ToLowerInvariant());
            Case("V10", "L-empty-box", "无待收箱时订货按钮可用", "false",
                empty.commerce.BoxWaiting.ToString().ToLowerInvariant());
            Case("V10", "L-cart-empty", "空购物车的合计", "-1", CommerceState.TotalPriceOf(new List<CartLine>(), out why).ToString());

            int fail = CountFailures();
            Require(fail == 0, "V10 有 " + fail + " 条用例不符");
            Require(Rows.Count == 19, "V10 用例数应为 19，实际 " + Rows.Count);
        }

        /// <summary>
        // ─── V13：验收清单与可复测交付（Q1 / Q2 的清单侧）──────────────────

        /// <summary>
        /// V13（Q1 可自动化的部分）：72 组台账自身要"可判"——分段数对、子样本不丢、
        /// 16 条判据每条都有组挂着、缺件被点名、两条 route（18 / 23）分开记。
        ///
        /// 不在本组判：包 SHA256、manifest、commit 绑定——那些由 Milestone2Build.RunCP2Checks
        /// 在拿到真实构件之后写，脚本不得先给自己发一张"已交付"的收据。
        /// </summary>
        public static void RunDelivery()
        {
            ClearRows();

            Case("V13", "D-total", "台账总组数", M2Ledger.TotalCount.ToString(), M2Ledger.Rows().Count.ToString());
            Case("V13", "D-legacy-count", "原 25 组单独保留", M2Ledger.LegacyCount.ToString(),
                M2Ledger.Family(M2LedgerRow.FamilyLegacy).Count.ToString());
            Case("V13", "D-defense-count", "M1 补强 12 组", M2Ledger.DefenseCount.ToString(),
                M2Ledger.Family(M2LedgerRow.FamilyDefense).Count.ToString());
            Case("V13", "D-current-count", "本期 35 组", M2Ledger.CurrentCount.ToString(),
                M2Ledger.Family(M2LedgerRow.FamilyCurrent).Count.ToString());
            Case("V13", "D-sum", "三段相加等于总账", M2Ledger.TotalCount.ToString(),
                (M2Ledger.LegacyCount + M2Ledger.DefenseCount + M2Ledger.CurrentCount).ToString());

            // 子样本：24 个评分格、13 条等待边界……这些数字一旦被"合并成一行"就等于少跑。
            Case("V13", "D-samples-s01", "M2-S01 24 个子样本全列", "24", SamplesOf("M2-S01"));
            Case("V13", "D-samples-s02", "M2-S02 13 条阈值 / 非法等待", "13", SamplesOf("M2-S02"));
            Case("V13", "D-samples-samples", "台账子样本总数（不是组数）", "398", M2Ledger.SampleTotal().ToString());

            // 16 条判据每条都要有组挂着，否则"判据齐"只是纸面齐。
            var judgments = new[] { "V0a", "V0b", "V1", "V2", "V3", "V4", "V5", "V6", "V7",
                                    "V8", "V9", "V10", "V11", "V12", "V13", "V14" };
            var uncovered = new List<string>();
            foreach (string j in judgments) if (!LedgerCovers(j)) uncovered.Add(j);
            Case("V13", "D-coverage", "16 条判据都被台账覆盖", "", string.Join(",", uncovered.ToArray()));

            // 两条 route 分开记：18 是旧模式冻结、23 是追加五张台面之后的结果。
            Case("V13", "D-route-legacy", "旧 18 工位 route 单列", "18", M2Ledger.RouteLegacyStations.ToString());
            Case("V13", "D-route-current", "新 23 工位 route 单列", "23", M2Ledger.RouteCurrentStations.ToString());
            Case("V13", "D-route-split", "R10 同时覆盖两条 route", "2", SamplesOf("M1-R10"));

            // 缺件必须点名：不许用"其余全部通过"含糊过去。
            // 这里的 missing 只统计"证据确实还没做出来"的组（人工项走 manual，另计）。
            var missing = M2Ledger.MissingIds();
            Case("V13", "D-missing", "缺件名单不隐藏", "4", missing.Count.ToString());
            Case("V13", "D-missing-names", "缺件逐条点名", "M2-F03,M2-A02,M2-A03,M2-A04",
                string.Join(",", missing.ToArray()));
            Case("V13", "D-automated", "自动项组数", "65", M2Ledger.CountStatus("automated").ToString());
            Case("V13", "D-manual", "人工项组数", "3", M2Ledger.CountStatus("manual").ToString());

            int fail = CountFailures();
            Require(fail == 0, "V13 有 " + fail + " 条清单不符");
            Require(Rows.Count == 16, "V13 用例数应为 16（5 段数 + 3 子样本 + 1 覆盖 + 3 route + 2 缺件 + 2 状态），实际 " + Rows.Count);
            PushArtifact("LEDGER", "total=" + M2Ledger.TotalCount + " legacy=" + M2Ledger.LegacyCount +
                " defense=" + M2Ledger.DefenseCount + " current=" + M2Ledger.CurrentCount +
                " samples=" + M2Ledger.SampleTotal() + " automated=" + M2Ledger.CountStatus("automated") +
                " manual=" + M2Ledger.CountStatus("manual") + " missing=" + missing.Count);
        }

        static string SamplesOf(string id)
        {
            foreach (M2LedgerRow r in M2Ledger.Rows()) if (r.id == id) return r.samples.ToString();
            return "（台账无此组）";
        }

        static bool LedgerCovers(string judgment)
        {
            foreach (M2LedgerRow r in M2Ledger.Rows()) if (r.group == judgment) return true;
            return false;
        }

        /// <summary>
        /// 模型里是否有任何"脏盘"状态。v1.7 §7.5 明确水槽内 4 个脏盘是固定场景模型、
        /// 不进状态数据；这里用 Kind / slot 扫描证明模型侧确实没有这条数据。
        /// </summary>
        static int CountDirtyPlates(KitchenModel m)
        {
            int n = 0;
            foreach (var pair in m.slots)
                if (pair.Value != null && pair.Value.kind == Kind.Plate && pair.Value.cakes.Count > 0) n++;
            return n;
        }

        static int CountFailures()
        {
            int fail = 0;
            foreach (M2Row r in Rows) if (r.verdict != "PASS") fail++;
            return fail;
        }

        static void PushArtifact(string tag, string text)
        {
            Artifacts.Add(tag + "\t" + text);
        }

        static int CountEvents(CommerceState c, string needle)
        {
            int n = 0;
            foreach (string e in c.events) if (e.Contains(needle)) n++;
            return n;
        }

        static string Repeat(int value, int count)
        {
            var parts = new List<string>(count);
            for (int i = 0; i < count; i++) parts.Add(value.ToString());
            return string.Join("|", parts.ToArray());
        }

        static string ShelfText(KitchenModel m)
        {
            var parts = new List<string>();
            foreach (IngredientDef def in Ingredients.All)
            {
                int n;
                m.shelfStock.TryGetValue(def.id, out n);
                parts.Add(n.ToString());
            }
            return string.Join("|", parts.ToArray());
        }

        static string OtherShelfText(KitchenModel m)
        {
            var parts = new List<string>();
            foreach (IngredientDef def in Ingredients.All)
            {
                if (def.id == Ingredient.Potato) continue;
                int n;
                m.shelfStock.TryGetValue(def.id, out n);
                parts.Add(n.ToString());
            }
            return string.Join("|", parts.ToArray());
        }

        static string LegacyCommandText(KitchenModel m)
        {
            string why;
            bool a = m.commerce.TryUnlock(Ingredient.Floss, out why);
            bool b = m.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Floss), out why);
            bool c = m.commerce.TryReceiveBox(out why);
            bool d = m.commerce.TryTakeStock(SupplySku.Potato, out why);
            return (a ? "true" : "false") + "|" + (b ? "true" : "false") + "|" + (c ? "true" : "false") + "|" + (d ? "true" : "false");
        }

        static string FormalCommandText(KitchenModel m)
        {
            string why;
            bool a = m.commerce.TryUnlock(Ingredient.Floss, out why);
            bool b = m.commerce.TrySubmitOrder(new List<CartLine>(), out why);
            bool c = m.commerce.TryReceiveBox(out why);
            bool d = m.commerce.TryTakeStock(SupplySku.Floss, out why);
            return (a ? "true" : "false") + "|" + (b ? "true" : "false") + "|" + (c ? "true" : "false") + "|" + (d ? "true" : "false");
        }

        /// <summary>对箱按 F 一次，返回 "received"（成功）或 "rejected"（失败），用于和库存一起比对。</summary>
        static string ReceiveText(KitchenModel m, out string why)
        {
            return m.commerce.TryReceiveBox(out why) ? "received" : "rejected";
        }

        static string BuildStockLedger(KitchenModel m)
        {
            var parts = new List<string>();
            foreach (SupplySku sku in (SupplySku[])Enum.GetValues(typeof(SupplySku)))
                parts.Add(sku + "=" + m.commerce.StockOf(sku));
            return string.Join(" ", parts.ToArray());
        }

        /// ① 真的跑一遍原 25 组，要求返回值逐字等于冻结标签；        /// ② 旧模式默认构造仍是 200 / 粉 8 / 六料各 4 / 2 秒 / 8 秒；
        /// ③ 静态货架仍 3 架、Spot 仍 18 个、三单台账售价与久等未变。
        /// </summary>
        static void BaselineLock()
        {
            string[] labels = KitchenChecks.Run();
            Require(labels.Length == M2Contract.LegacyLabels.Length,
                "原 25 组数量变了：期望 " + M2Contract.LegacyLabels.Length + "，实际 " + labels.Length);
            for (int i = 0; i < labels.Length; i++)
                Require(labels[i] == M2Contract.LegacyLabels[i],
                    "原 25 组标签漂移（第 " + (i + 1) + " 条）：冻结「" + M2Contract.LegacyLabels[i] + "」实际「" + labels[i] + "」");

            var m = M2Fixture.Legacy();
            Require(m.config.processingSeconds == M2Contract.ProcessingSeconds, "旧模式加工时长应为 2 秒");
            Require(m.config.bakingStageSeconds == M2Contract.BakingStageSeconds, "旧模式烘饼阶段应为 8 秒");
            Require(m.balance == M2Contract.LegacyBalance, "旧模式开局余额应为 200，实际 " + m.balance);
            Require(m.flourStock == M2Contract.LegacyFlour, "旧模式面粉应为 8，实际 " + m.flourStock);
            Require(m.potatoStock == M2Contract.LegacyShelfEach, "旧模式土豆应为 4，实际 " + m.potatoStock);
            foreach (IngredientDef def in Ingredients.All)
                Require(m.shelfStock[def.id] == M2Contract.LegacyShelfEach,
                    "旧模式货架 " + def.name + " 应为 " + M2Contract.LegacyShelfEach + "，实际 " + m.shelfStock[def.id]);

            Require((int)Spot.Trash + 1 == M2Contract.LegacySpotCount,
                "Spot 枚举应为 18 个（新增交互点只能追加到末尾）");

            Spot[] shelved = Ingredients.ShelfSpots;
            Require(shelved.Length == M2Contract.LegacyShelfCount,
                "旧静态货架应仍为 3 架，实际 " + shelved.Length + " 架");
            Require(Array.IndexOf(shelved, Spot.PotatoShelf) >= 0, "静态货架缺土豆架");
            Require(Array.IndexOf(shelved, Spot.HamShelf) >= 0, "静态货架缺火腿架");
            Require(Array.IndexOf(shelved, Spot.ChocolateShelf) >= 0, "静态货架缺巧克力架");

            Require(Orders.All.Length == 3, "三单台账应为 3 单，实际 " + Orders.All.Length);
            for (int i = 0; i < Orders.All.Length; i++)
            {
                OrderDef o = Orders.All[i];
                Require(o.price == M2Contract.OrderPrices[i], o.id + " 售价漂移：" + o.price);
                Require(Math.Abs(o.waitSeconds - M2Contract.OrderWaits[i]) < 0.0001f, o.id + " 久等阈值漂移：" + o.waitSeconds);
                Require(o.CakeCount == M2Contract.OrderCakeCounts[i], o.id + " 饼数漂移：" + o.CakeCount);
            }
        }
    }
}
