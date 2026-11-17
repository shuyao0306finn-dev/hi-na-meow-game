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
                new M2Group("V0b", "双轨：旧模式与正式模式的字段/终值差异", "E1", "V0b", null),
                new M2Group("V1", "评分：8 组合、9 边界、两饼一一匹配", "B1", "V1", RunScores),
                new M2Group("V2", "评价快照：清盘前深拷贝、历史字段、平均星（含 V3 数据层与 V9 重开清空）", "B2", "V2", RunReviews),
                new M2Group("V3", "已读：逐条实际显示才清、两层红点（可见性收口归 U2）", "B2", "V3", null),
                new M2Group("V4", "暂停：唯一 Paused、四钟同冻、失焦与叠加源", "U1", "V4", null),
                new M2Group("V5", "设置：灯/BGM/音量默认值与跨启动保留", "U1", "V5", null),
                new M2Group("V6", "解锁：五项教学免费各扣 0、只解锁一次、已购不再扣", "E1", "V6", null),
                new M2Group("V7", "真实货架与订货箱：七原料实取、下单即出箱、对箱 F 补货恰一次", "E2", "V7", null),
                new M2Group("V8", "经济：禁负余额、失败零修改、开局 200、标准账六节点", "E1", "V8", null),
                new M2Group("V9", "排名：第三单交付瞬间固定 999、Reset 清空", "U2", "V9", null),
                new M2Group("V10", "界面：1440×900 布局、素材 ID、空态与灰态", "A1b", "V10", null),
                new M2Group("V11", "角色：HandAnchor、七件握持、碰撞拆分", "C3", "V11", null),
                new M2Group("V12", "资产：饼六态、料罐余量、保底光与火情反馈", "S2", "V12", null),
                new M2Group("V13", "交付：manifest、缺件点名单、commit/包 hash", "Q2", "V13", null),
            };
            return groups;
        }

        public static M2Group Find(string id)
        {
            foreach (M2Group g in Groups()) if (g.id == id) return g;
            return null;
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
            Item plate = M2Fixture.MakeFor(m, order);
            KitchenChecks.Deliver(m, plate);
            Require(m.served, "交付失败：" + order.id);
            KitchenChecks.Cash(m);
            if (!m.book.Done) KitchenChecks.Greet(m);
            return plate;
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
        /// ① 真的跑一遍原 25 组，要求返回值逐字等于冻结标签；
        /// ② 旧模式默认构造仍是 200 / 粉 8 / 六料各 4 / 2 秒 / 8 秒；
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
