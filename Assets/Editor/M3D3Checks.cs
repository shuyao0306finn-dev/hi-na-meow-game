using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// M3-D3 唯一的 EditMode 纯模型/合同检查入口（不进入 Play Mode）。
///
/// 覆盖两块：
///   1. DayFlow 纯模型事实：前两单交付仍 Playing、第三单交付未收 AwaitFinalMoney、
///      收完末款 EndOptions、结算前 ranking=0（显示层映射 999）、没有第四位客人、重复收款拒收、
///      不同订单 / 旧回合 / 未知订单 / 重复订单负例，以及不按 Finished 或四饼数推断。
///   2. A2 结束页交付合同：配置缺件合法 notReady、共享
///      M3EndAssets.ValidateFormalPage(GameObject, out string[]) 的正例与
///      缺节点 / 重名 / 嵌套 / Collider / Canvas / 按钮结构 / 预绑 OnClick 负例。
///
/// 所有临时 GameObject 只在内存里 new / Instantiate，逐例 finally DestroyImmediate。
/// 这里不调用 KitchenGame.Replay（运行时重开由 D3 Play 检查覆盖），
/// 不写场景、不写正式资源，也不把合同 fixture 当作 V5/V6/V7 或正式美术证据。
/// </summary>
public static class M3D3Checks
{
    public const string EndAssetsAssetPath = "Assets/Resources/M3/end-assets.json";
    const string ButtonPrefabPath = "Assets/Resources/UI/Button.prefab";
    const string ButtonAnimPath = "Assets/Resources/UI/ButtonAnim.controller";

    const string S1StartedKey = "MeowKitchen.S1";
    const string S1FinishedKey = "MeowKitchen.S1Finished";
    const string S1PassedKey = "MeowKitchen.S1Passed";

    [Serializable]
    public sealed class CaseRow
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    /// <summary>
    /// 证据根对象。cases 必须是可序列化的 public 字段，不加 readonly；
    /// 证据里逐例写 caseId/input/expect/actual/verdict。
    /// </summary>
    [Serializable]
    public sealed class CheckResult
    {
        public string status = "FAIL";
        public string checkType = "CONTRACT_FIXTURE";
        public bool synthetic_prerequisites = true;
        public string v5 = "NOT_EXECUTED";
        public string v6 = "NOT_EXECUTED";
        public string v7 = "NOT_EXECUTED";
        public string unity = "";
        public string startedAt = "";
        public string evidenceDirectory = "";
        public string a2FormalPageResource = "";
        public bool a2FormalPageDelivered;
        public int pass;
        public int fail;
        public List<CaseRow> cases = new List<CaseRow>();
        public List<string> issues = new List<string>();
    }

    // ------------------------------------------------------------------ 入口

    public static void Run()
    {
        CheckResult result = new CheckResult
        {
            startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            evidenceDirectory = EvidenceDirectory,
            unity = Application.unityVersion,
        };

        int exitCode = 1;
        try
        {
            Directory.CreateDirectory(result.evidenceDirectory);
            RunDayFlowCases(result);
            RunEndAssetsCases(result);
            RunApiShapeCases(result);

            foreach (CaseRow row in result.cases)
            {
                if (row.verdict == "PASS") result.pass++;
                else result.fail++;
            }

            result.status = result.cases.Count > 0 && result.fail == 0 ? "PASS" : "FAIL";
            WriteAll(result);
            exitCode = result.status == "PASS" ? 0 : 1;
        }
        catch (Exception error)
        {
            result.issues.Add(error.GetType().Name + ": " + error.Message);
            result.status = "FAIL";
            result.fail++;
            TryWriteAll(result);
            exitCode = 1;
        }

        Debug.Log("M3_D3_CHECK_" + (exitCode == 0 ? "PASS" : "FAIL")
            + " type=CONTRACT_FIXTURE synthetic_prerequisites=true"
            + " cases=" + result.cases.Count + " pass=" + result.pass + " fail=" + result.fail
            + " A2=" + (result.a2FormalPageDelivered ? "DELIVERED" : "NOT_READY")
            + " V5=NOT_EXECUTED V6=NOT_EXECUTED V7=NOT_EXECUTED"
            + " -> " + result.evidenceDirectory);

        if (Application.isBatchMode) EditorApplication.Exit(exitCode);
    }

    [MenuItem("Meow Kitchen/M3-D3/Run Contract Checks")]
    static void RunMenu() { Run(); }

    // ------------------------------------------------------------------ DayFlow

    static void RunDayFlowCases(CheckResult result)
    {
        // D3 主三单按正式经济模型验：交付盘随餐离开，不会因 PlateShelf 已有默认盘
        // 而在旧 ReturnItem 路径里把手持盘退回，后续“空手收款”才是真实正式行为。
        KitchenModel model = new KitchenModel(new PrototypeConfig(), null, true);
        model.SetBusinessOpen(true); // D1/D2 之后交付需显式开门；本组保留旧同盘语义作 legacy-only
        OrderBook book = model.book;

        Add(result, "D3-DF-01", "new KitchenModel(settings, null, true).book", "index=0，三单 ORDER-01/02/03",
            book != null && book.orders != null && book.orders.Length == 3
                && book.orders[0].id == "ORDER-01" && book.orders[1].id == "ORDER-02"
                && book.orders[2].id == "ORDER-03" && book.index == 0,
            OrdersText(book));

        Add(result, "D3-DF-02", "开局未交付", "Playing，有效交付 0/3",
            DayFlowState.EvaluateDayPhase(model) == DayPhase.Playing
                && DayFlowState.CountDeliveredFirstDayOrders(model) == 0,
            Snapshot(model));

        // ---- 第一单：交付 → Playing；收款 → 推进到第二单
        model.held = BuildPlate(book.orders[0]);
        bool delivered1 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-03", "交付 ORDER-01 合法盘", "served=true，moneyOnTable=100，reviews=1，held=null，phase=Playing",
            delivered1 && model.served && model.moneyOnTable == book.orders[0].price
                && model.reviews.Count == 1 && model.held == null
                && DayFlowState.EvaluateDayPhase(model) == DayPhase.Playing,
            Snapshot(model));

        int balanceBefore1 = model.balance;
        bool collected1 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-04", "空手收 ORDER-01 的钱", "balance+100，moneyOnTable=0，book.index=1，phase=Playing",
            collected1 && model.balance == balanceBefore1 + book.orders[0].price
                && model.moneyOnTable == 0 && book.index == 1
                && DayFlowState.EvaluateDayPhase(model) == DayPhase.Playing,
            Snapshot(model));

        bool greeted2 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-05", "settled 状态按 F 接待下一位", "served=false，settled=false，book.index=1",
            greeted2 && !model.served && !model.settled && book.index == 1,
            Snapshot(model));

        // ---- 第二单
        model.held = BuildPlate(book.orders[1]);
        bool delivered2 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-06", "交付 ORDER-02 合法盘", "served=true，moneyOnTable=160，reviews=2，phase=Playing",
            delivered2 && model.served && model.moneyOnTable == book.orders[1].price
                && model.reviews.Count == 2
                && DayFlowState.EvaluateDayPhase(model) == DayPhase.Playing,
            Snapshot(model));

        int balanceBefore2 = model.balance;
        bool collected2 = model.Press(Spot.Delivery);
        bool greeted3 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-07", "收 ORDER-02 的钱并接待下一位", "balance+160，book.index=2，served=false，phase=Playing",
            collected2 && greeted3 && model.balance == balanceBefore2 + book.orders[1].price
                && book.index == 2 && !model.served && model.moneyOnTable == 0
                && DayFlowState.EvaluateDayPhase(model) == DayPhase.Playing,
            Snapshot(model));

        // ---- 第三单：交付未收 = AwaitFinalMoney
        int balanceBefore3 = model.balance;
        model.held = BuildPlate(book.orders[2]);
        bool delivered3 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-08", "交付 ORDER-03 合法盘", "served=true，moneyOnTable=240，reviews=3，phase=AwaitFinalMoney",
            delivered3 && model.served && model.moneyOnTable == book.orders[2].price
                && model.reviews.Count == 3
                && DayFlowState.EvaluateDayPhase(model) == DayPhase.AwaitFinalMoney
                && DayFlowState.CountDeliveredFirstDayOrders(model) == 3,
            Snapshot(model));

        Add(result, "D3-DF-09", "第三单交付瞬间", "ranking=0（未结算，显示层映射 999），book 未 Done",
            model.ranking == 0 && !book.Done && book.index == 2,
            Snapshot(model));

        Add(result, "D3-DF-10", "AwaitFinalMoney 不制造订单完成", "属日末两态但还不是 EndOptions，钱仍在出餐口",
            DayFlowState.IsEndPhase(DayFlowState.EvaluateDayPhase(model))
                && DayFlowState.EvaluateDayPhase(model) != DayPhase.EndOptions
                && model.moneyOnTable > 0,
            Snapshot(model));

        // ---- 收末款 = EndOptions
        // 收最后一单会自动 FinishBusinessDay：TryCloseDay 扣掉当日房租（DailyFee），
        // 所以余额净增 = 末单价格 - DailyFee，不是整单价格。
        bool collected3 = model.Press(Spot.Delivery);
        Add(result, "D3-DF-11", "空手收末款", "balance+240-房租，moneyOnTable=0，book.Done，phase=EndOptions",
            collected3 && model.balance == balanceBefore3 + book.orders[2].price - BusinessRules.DailyFee
                && model.moneyOnTable == 0 && book.Done
                && DayFlowState.EvaluateDayPhase(model) == DayPhase.EndOptions,
            Snapshot(model));

        Add(result, "D3-DF-12", "末款收完", "EndOptions 且 IsEndPhase=true，ranking 仍 999",
            DayFlowState.EvaluateDayPhase(model) == DayPhase.EndOptions
                && DayFlowState.IsEndPhase(DayPhase.EndOptions)
                && model.ranking == KitchenModel.TopRankingPosition,
            Snapshot(model));

        int balanceAfter3 = model.balance;
        bool duplicatePayment = model.Press(Spot.Delivery);
        Add(result, "D3-DF-13", "末款收完后再次按出餐口", "拒绝重复收款；balance 不变、moneyOnTable=0、book 仍 Done",
            !duplicatePayment && model.balance == balanceAfter3 && model.moneyOnTable == 0
                && book.Done && model.settled,
            "press=" + duplicatePayment + "; " + Snapshot(model));

        Add(result, "D3-DF-14", "末款收完后查看订单台账", "没有第四位客人：book.index=3、Done=true、Current 仍为最后一单",
            book.index == book.orders.Length && book.Done && book.Current == book.orders[2],
            OrdersText(book));

        Add(result, "D3-DF-15", "TXT-END-01 原文", "与 _docx_dump_v17.txt 529 行完全一致（不包引号）",
            DayFlowState.EndUnpaidText == "今天的客人都收到餐啦，出餐口还有小鱼干没收。",
            DayFlowState.EndUnpaidText);

        string paidText = DayFlowState.FormatPaidText("测试店");
        Add(result, "D3-DF-16", "TXT-END-02 店名替换", "输出冻结原文并把 {店名} 换成“测试店”，不残留占位符",
            paidText == "看看客人留下的话，再去店铺排行榜看看测试店吧。"
                && paidText.IndexOf("{店名}", StringComparison.Ordinal) < 0,
            paidText);

        string rankText = DayFlowState.FormatRankText(999, "测试店");
        Add(result, "D3-DF-17", "TXT-END-03 排名文案", "第999名。重新亮灯的第一天，已经有人记住了这家小店。",
            rankText == "第999名。重新亮灯的第一天，已经有人记住了这家小店。",
            rankText);

        Add(result, "D3-DF-18", "空店名格式化 TXT-END-02", "回落到商店默认名，不留下 {店名} 占位符",
            DayFlowState.FormatPaidText(string.Empty)
                == "看看客人留下的话，再去店铺排行榜看看" + ShopProfile.DefaultName + "吧。",
            DayFlowState.FormatPaidText(string.Empty));

        RunDayFlowNegativeCases(result);
    }

    static void RunDayFlowNegativeCases(CheckResult result)
    {
        // 下面都是纯 reviews 负例：不交付盘、不进入正式经济交付路径，所以用 legacy 模型即可；
        // 交付路径的正式经济事实由上面主三单（new KitchenModel(settings, null, true)）覆盖。
        // 不同订单号不能冒充前三单：按 02→01→03 的顺序只有 1 条命中第 1 位。
        KitchenModel different = new KitchenModel();
        different.reviews.Add(Entry(different.reviews, "ORDER-02", 5, false, false));
        different.reviews.Add(Entry(different.reviews, "ORDER-01", 5, false, false));
        different.reviews.Add(Entry(different.reviews, "ORDER-03", 5, false, false));
        Add(result, "D3-DF-20", "三条有效 orderId，但顺序 02/01/03", "只命中 1/3，phase=Playing",
            DayFlowState.CountDeliveredFirstDayOrders(different) == 1
                && DayFlowState.EvaluateDayPhase(different) == DayPhase.Playing,
            Snapshot(different));

        // 旧回合快照：reviewId 属于 R1，当前回合已是 R2。
        KitchenModel stale = new KitchenModel();
        stale.reviews.Reset("R2");
        stale.reviews.Add(new ReviewEntry("R1-ORDER-01", "ORDER-01", ReviewStore.CustomerIdOf("ORDER-01"),
            "旧回合顾客", 5, "", ReviewStore.PhotoKeyOf("ORDER-01"), false, false, false, 0f, 1,
            new Ingredient[0][], false));
        stale.reviews.Add(new ReviewEntry("R1-ORDER-02", "ORDER-02", ReviewStore.CustomerIdOf("ORDER-02"),
            "旧回合顾客", 5, "", ReviewStore.PhotoKeyOf("ORDER-02"), false, false, false, 0f, 2,
            new Ingredient[0][], false));
        stale.reviews.Add(new ReviewEntry("R1-ORDER-03", "ORDER-03", ReviewStore.CustomerIdOf("ORDER-03"),
            "旧回合顾客", 5, "", ReviewStore.PhotoKeyOf("ORDER-03"), false, false, false, 0f, 3,
            new Ingredient[0][], false));
        Add(result, "D3-DF-21", "当前回合 R2，三条快照的 reviewId 仍是 R1", "旧回合 0/3，phase=Playing",
            DayFlowState.CountDeliveredFirstDayOrders(stale) == 0
                && DayFlowState.EvaluateDayPhase(stale) == DayPhase.Playing,
            Snapshot(stale));

        // 未知订单：三条 reviewId 与本回合一致，但 orderId 不在三单台账里。
        KitchenModel unknown = new KitchenModel();
        unknown.reviews.Add(Entry(unknown.reviews, "ORDER-98", 5, false, false));
        unknown.reviews.Add(Entry(unknown.reviews, "ORDER-99", 5, false, false));
        unknown.reviews.Add(Entry(unknown.reviews, "ORDER-97", 5, false, false));
        Add(result, "D3-DF-22", "三条未知 orderId", "0/3，phase=Playing",
            DayFlowState.CountDeliveredFirstDayOrders(unknown) == 0
                && DayFlowState.EvaluateDayPhase(unknown) == DayPhase.Playing,
            Snapshot(unknown));

        // 重复订单：01、02 有效，再补一条旧回合的 01；仍只有 2 条。
        KitchenModel duplicate = new KitchenModel();
        duplicate.reviews.Add(Entry(duplicate.reviews, "ORDER-01", 5, false, false));
        duplicate.reviews.Add(Entry(duplicate.reviews, "ORDER-02", 5, false, false));
        duplicate.reviews.Add(new ReviewEntry("R0-ORDER-01", "ORDER-01", ReviewStore.CustomerIdOf("ORDER-01"),
            "重复顾客", 5, "", ReviewStore.PhotoKeyOf("ORDER-01"), false, false, false, 0f, 3,
            new Ingredient[0][], false));
        Add(result, "D3-DF-23", "01、02 有效 + 一条重复 01（旧回合 ID）", "仍 2/3，phase=Playing",
            DayFlowState.CountDeliveredFirstDayOrders(duplicate) == 2
                && DayFlowState.EvaluateDayPhase(duplicate) == DayPhase.Playing,
            Snapshot(duplicate));

        // 不按四饼数 / 不按 Finished：served=true 且 moneyOnTable=0（旧义 Finished=true），
        // 手里一块盘装了 4 份对折饼，但没有任何有效交付。
        KitchenModel fourCakes = new KitchenModel();
        fourCakes.served = true;
        fourCakes.moneyOnTable = 0;
        fourCakes.held = new Item(Kind.Plate);
        for (int i = 0; i < 4; i++) fourCakes.held.cakes.Add(new Item(Kind.FoldedCake));
        Add(result, "D3-DF-24", "Finished=true 且盘内 4 份对折饼，但无有效交付",
            "phase=Playing，有效交付 0/3（四饼数与 Finished 都不推进日末）",
            fourCakes.Finished && fourCakes.held.cakes.Count == 4
                && DayFlowState.CountDeliveredFirstDayOrders(fourCakes) == 0
                && DayFlowState.EvaluateDayPhase(fourCakes) == DayPhase.Playing,
            Snapshot(fourCakes));

        // 同一交付重入：同 reviewId 第二次 Add 幂等。
        KitchenModel idempotent = new KitchenModel();
        bool firstAdd = idempotent.reviews.Add(Entry(idempotent.reviews, "ORDER-01", 5, false, false));
        bool secondAdd = idempotent.reviews.Add(Entry(idempotent.reviews, "ORDER-01", 5, false, false));
        Add(result, "D3-DF-25", "同一 ORDER-01 连续入账两次", "Add 幂等：第二次 false，reviews=1，1/3",
            firstAdd && !secondAdd && idempotent.reviews.Count == 1
                && DayFlowState.CountDeliveredFirstDayOrders(idempotent) == 1,
            "first=" + firstAdd + "; second=" + secondAdd + "; " + Snapshot(idempotent));

        // 差评仍是有效交付：只看 orderId / reviewId，不按星级或失误筛选。
        KitchenModel poor = new KitchenModel();
        poor.reviews.Add(Entry(poor.reviews, "ORDER-01", 1, true, true));
        Add(result, "D3-DF-26", "ORDER-01 的 1 星差评（wrong+burnt）", "仍计 1/3（评价内容不参与阶段判定）",
            DayFlowState.CountDeliveredFirstDayOrders(poor) == 1,
            Snapshot(poor));
    }

    static Item BuildPlate(OrderDef order)
    {
        Item plate = new Item(Kind.Plate);
        if (order == null || order.cakes == null) return plate;
        for (int i = 0; i < order.cakes.Length; i++)
        {
            Item cake = new Item(Kind.FoldedCake);
            Ingredient[] spec = order.cakes[i];
            if (spec != null)
                for (int k = 0; k < spec.Length; k++) cake.contents.Add(spec[k]);
            plate.cakes.Add(cake);
        }
        return plate;
    }

    static ReviewEntry Entry(ReviewStore store, string orderId, int stars, bool wrong, bool burnt)
    {
        return new ReviewEntry(
            store.ReviewIdOf(orderId), orderId, ReviewStore.CustomerIdOf(orderId), "合同顾客",
            stars, "", ReviewStore.PhotoKeyOf(orderId), wrong, burnt, false, 0f, 1,
            new Ingredient[0][], false);
    }

    static string OrdersText(OrderBook book)
    {
        if (book == null || book.orders == null) return "orders=<null>; index=-1";
        var sb = new StringBuilder("orders=");
        for (int i = 0; i < book.orders.Length; i++)
        {
            if (i > 0) sb.Append('/');
            sb.Append(book.orders[i] == null ? "<null>" : book.orders[i].id);
        }
        sb.Append("; index=").Append(book.index);
        return sb.ToString();
    }

    static string Snapshot(KitchenModel model)
    {
        if (model == null) return "model=<null>";
        return "phase=" + DayFlowState.EvaluateDayPhase(model)
            + "; matched=" + DayFlowState.CountDeliveredFirstDayOrders(model)
            + "; reviews=" + model.reviews.Count
            + "; served=" + (model.served ? "1" : "0")
            + "; settled=" + (model.settled ? "1" : "0")
            + "; moneyOnTable=" + model.moneyOnTable
            + "; balance=" + model.balance
            + "; ranking=" + model.ranking
            + "; bookIndex=" + (model.book == null ? -1 : model.book.index)
            + "; bookDone=" + (model.book != null && model.book.Done ? "1" : "0")
            + "; held=" + (model.held == null ? "<null>" : model.held.kind.ToString());
    }
    // ------------------------------------------------------------ A2 配置与共享合同

    static void RunEndAssetsCases(CheckResult result)
    {
        M3EndAssets assets = null;
        string[] loadIssues = Array.Empty<string>();
        bool loaded = false;
        try
        {
            loaded = M3EndAssets.TryLoad(out assets, out loadIssues);
        }
        catch (Exception error)
        {
            loadIssues = new[] { error.GetType().Name + ": " + error.Message };
        }

        result.a2FormalPageDelivered = loaded && assets != null && assets.formalPageDelivered;
        result.a2FormalPageResource = assets != null ? assets.formalPageResource : string.Empty;

        Add(result, "D3-A2-01", "Resources/M3/end-assets.json",
            "TryLoad=true；version=1、contract=A2、issues=0",
            loaded && assets != null && assets.version == M3EndAssets.RequiredVersion
                && assets.contract == M3EndAssets.RequiredContract
                && loadIssues.Length == 0,
            "loaded=" + loaded + "; version=" + (assets == null ? "<null>" : assets.version)
                + "; contract=" + (assets == null ? "<null>" : assets.contract)
                + "; issues=" + IssuesText(loadIssues));

        string pageIssue = string.Empty;
        GameObject formal = null;
        if (loaded && assets != null) formal = assets.LoadFormalPage(out pageIssue);
        bool prefabMissing;
        try
        {
            prefabMissing = Resources.Load<GameObject>("M3/EndShiftPage") == null;
        }
        catch (Exception error)
        {
            prefabMissing = false;
            pageIssue = pageIssue + " Resources.Load error: " + error.Message;
        }
        // 未交付 → 合法 notReady；将来置 true 时 → prefab 必须可加载并通过同一份共享校验。
        // 两种状态都自洽才算 PASS，不把“当前缺件”写死成唯一合法结果。
        string deliveredIssues = string.Empty;
        bool deliveredOk = false;
        if (loaded && assets != null && assets.formalPageDelivered)
        {
            string[] pageIssues = null;
            deliveredOk = formal != null
                && M3EndAssets.ValidateFormalPage(formal, out pageIssues)
                && string.IsNullOrEmpty(pageIssue);
            deliveredIssues = pageIssues == null ? "<null>" : IssuesText(pageIssues);
        }
        bool notReadyOk = loaded && assets != null && !assets.formalPageDelivered
            && formal == null && prefabMissing
            && !string.IsNullOrEmpty(pageIssue) && pageIssue.Contains("未交付");
        Add(result, "D3-A2-02", "A2 资源交付状态自洽",
            "未交付：formalPageDelivered=false 且 LoadFormalPage=null 的合法 notReady；已交付：prefab 可加载且 ValidateFormalPage=true",
            notReadyOk || deliveredOk,
            "delivered=" + (assets != null && assets.formalPageDelivered)
                + "; formal=" + (formal == null ? "<null>" : formal.name)
                + "; prefabMissing=" + prefabMissing
                + "; notReadyOk=" + notReadyOk
                + "; deliveredOk=" + deliveredOk
                + "; pageIssues=" + deliveredIssues
                + "; issue=" + pageIssue);

        bool jsonHasFlag = TryReadExplicitBoolField(EndAssetsAssetPath, "formalPageDelivered", out bool jsonDelivered);
        bool assetsDeliveredFlag = assets != null && assets.formalPageDelivered;
        Add(result, "D3-A2-03", EndAssetsAssetPath + " 原文",
            "显式写出布尔 formalPageDelivered（true/false 均可），且与 TryLoad 得到的 assets.formalPageDelivered 一致",
            jsonHasFlag && assets != null && jsonDelivered == assetsDeliveredFlag,
            "explicit=" + (jsonHasFlag ? jsonDelivered.ToString() : "<missing>")
                + "; TryLoad=" + (assets == null ? "<null>" : assets.formalPageDelivered.ToString())
                + "; loaded=" + loaded);

        // 即使当前没有正式 prefab，也要验共享 validator 本身能识别完整合同和各类坏件。
        RunA2PageCases(result);
    }

    static void RunA2PageCases(CheckResult result)
    {
        GameObject buttonPrefab = Resources.Load<GameObject>("UI/Button");
        RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("UI/ButtonAnim");
        Add(result, "D3-A2-10", "Resources/UI/Button.prefab + ButtonAnim.controller",
            "均可加载；fixture 只用内存实例，不写 prefab",
            buttonPrefab != null && controller != null,
            "buttonPrefab=" + (buttonPrefab != null) + "; controller=" + (controller != null));

        RunPageCase(result, "D3-A2-11", "完整 A2 合同页（两态兄弟面板 + 四按钮）",
            null, true, null);
        RunPageCase(result, "D3-A2-12", "缺少 AwaitPanel",
            page => DestroyNode(page.transform, "AwaitPanel"), false, "缺少唯一节点 AwaitPanel");
        RunPageCase(result, "D3-A2-13", "缺少 EndOptionsPanel",
            page => DestroyNode(page.transform, "EndOptionsPanel"), false, "缺少唯一节点 EndOptionsPanel");
        RunPageCase(result, "D3-A2-14", "AwaitMessage 重名",
            page => AddText(page.transform, "AwaitMessage"), false, "重名");
        RunPageCase(result, "D3-A2-15", "AwaitPanel 嵌进 EndOptionsPanel",
            page => FindNode(page.transform, "AwaitPanel").SetParent(
                FindNode(page.transform, "EndOptionsPanel"), false),
            false, "不得互为祖先/后代");
        RunPageCase(result, "D3-A2-16", "页面根下含 BoxCollider",
            page => page.AddComponent<BoxCollider>(), false, "Collider");
        RunPageCase(result, "D3-A2-17", "页面子节点自带 Canvas",
            page => FindNode(page.transform, "EndOptionsPanel").gameObject.AddComponent<Canvas>(),
            false, "自带 Canvas");
        RunPageCase(result, "D3-A2-18", "页面根自带 CanvasScaler",
            page => page.AddComponent<CanvasScaler>(), false, "CanvasScaler");
        RunPageCase(result, "D3-A2-19", "ReviewsButton 缺 Animator controller",
            page => UnityEngine.Object.DestroyImmediate(
                FindNode(page.transform, "ReviewsButton").GetComponent<Animator>()),
            false, "缺 Animator controller");
        RunPageCase(result, "D3-A2-20", "ReviewsButton 预绑持久 OnClick",
            page =>
            {
                Button button = FindNode(page.transform, "ReviewsButton").GetComponent<Button>();
                UnityEventTools.AddPersistentListener(button.onClick, new UnityAction(button.Select));
            },
            false, "预绑了持久 OnClick");
        RunPageCase(result, "D3-A2-21", "ReviewsButton.targetGraphic 指向别处",
            page =>
            {
                Button button = FindNode(page.transform, "ReviewsButton").GetComponent<Button>();
                GameObject other = new GameObject("OtherGraphic", typeof(RectTransform));
                other.transform.SetParent(page.transform, false);
                Image image = other.AddComponent<Image>();
                button.targetGraphic = image;
            },
            false, "targetGraphic 必须指向同节点 Image");
        RunPageCase(result, "D3-A2-22", "ReviewsButton 缺同节点 Image",
            page => UnityEngine.Object.DestroyImmediate(
                FindNode(page.transform, "ReviewsButton").GetComponent<Image>()),
            false, "缺同节点 Image");
        RunPageCase(result, "D3-A2-23", "页面根不是 RectTransform",
            null, false, "根节点缺少 RectTransform", false);
        RunPageCase(result, "D3-A2-24", "缺少 ReplayButton",
            page => DestroyNode(page.transform, "ReplayButton"), false, "缺少唯一节点 ReplayButton");
        RunPageCase(result, "D3-A2-25", "QuitButton 缺 Button 组件",
            page => UnityEngine.Object.DestroyImmediate(
                FindNode(page.transform, "QuitButton").GetComponent<Button>()),
            false, "缺 Button");
        RunPageCase(result, "D3-A2-26", "AwaitRank 缺 Text 组件",
            page => UnityEngine.Object.DestroyImmediate(
                FindNode(page.transform, "AwaitRank").GetComponent<Text>()),
            false, "缺 Text");
    }

    static void RunPageCase(CheckResult result, string caseId, string input,
        Action<GameObject> mutate, bool expectValid, string issueFragment, bool rectRoot = true)
    {
        GameObject page = null;
        bool ok = false;
        string actual = string.Empty;
        try
        {
            page = BuildFormalPageFixture(rectRoot);
            if (mutate != null) mutate(page);

            string[] issues;
            bool valid = M3EndAssets.ValidateFormalPage(page, out issues);
            bool fragmentOk = string.IsNullOrEmpty(issueFragment)
                || IssuesContain(issues, issueFragment);
            ok = valid == expectValid && fragmentOk;
            actual = "valid=" + valid + "; issues=" + IssuesText(issues);
        }
        catch (Exception error)
        {
            actual = error.GetType().Name + ": " + error.Message;
        }
        finally
        {
            if (page != null) UnityEngine.Object.DestroyImmediate(page);
        }

        Add(result, caseId, input,
            expectValid
                ? "valid=true，issues=0"
                : "valid=false，且问题清单包含「" + issueFragment + "」",
            ok, actual);
    }

    static GameObject BuildFormalPageFixture(bool rectRoot = true)
    {
        GameObject page = rectRoot
            ? new GameObject("A2 Formal Page Fixture", typeof(RectTransform))
            : new GameObject("A2 Formal Page Fixture");
        GameObject host = new GameObject("StateHost", typeof(RectTransform));
        host.transform.SetParent(page.transform, false);

        Transform awaitPanel = NewRect("AwaitPanel", host.transform);
        AddText(awaitPanel, "AwaitMessage");
        AddText(awaitPanel, "AwaitRank");

        Transform optionsPanel = NewRect("EndOptionsPanel", host.transform);
        AddText(optionsPanel, "DayMessage");
        AddText(optionsPanel, "ShopName");
        AddText(optionsPanel, "RankMessage");
        AddButton(optionsPanel, "ReviewsButton");
        AddButton(optionsPanel, "RankingButton");
        AddButton(optionsPanel, "ReplayButton");
        AddButton(optionsPanel, "QuitButton");
        return page;
    }

    static Transform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static Text AddText(Transform parent, string name)
    {
        Transform node = NewRect(name, parent);
        Text text = node.gameObject.AddComponent<Text>();
        text.supportRichText = false;
        text.raycastTarget = false;
        return text;
    }

    static Button AddButton(Transform parent, string name)
    {
        GameObject prefab = Resources.Load<GameObject>("UI/Button");
        GameObject go = prefab != null
            ? UnityEngine.Object.Instantiate(prefab, parent, false)
            : new GameObject(name, typeof(RectTransform));
        go.name = name;
        if (go.transform.parent != parent) go.transform.SetParent(parent, false);

        Button button = go.GetComponent<Button>();
        if (button == null) button = go.AddComponent<Button>();
        Image image = go.GetComponent<Image>();
        if (image == null) image = go.AddComponent<Image>();
        button.targetGraphic = image;

        Animator animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        if (animator.runtimeAnimatorController == null)
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("UI/ButtonAnim");
        return button;
    }

    static Transform FindNode(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindNode(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    static void DestroyNode(Transform root, string name)
    {
        Transform node = FindNode(root, name);
        if (node != null) UnityEngine.Object.DestroyImmediate(node.gameObject);
    }

    /// <summary>只读 JSON 里显式写出的布尔字段；缺字段或值不是 true/false 时返回 false。</summary>
    static bool TryReadExplicitBoolField(string path, string field, out bool value)
    {
        value = false;
        if (!File.Exists(path)) return false;
        string raw = File.ReadAllText(path, Encoding.UTF8);
        int key = raw.IndexOf("\"" + field + "\"", StringComparison.Ordinal);
        if (key < 0) return false;
        int colon = raw.IndexOf(':', key + field.Length + 2);
        if (colon < 0) return false;

        int i = colon + 1;
        while (i < raw.Length && char.IsWhiteSpace(raw[i])) i++;
        if (TokenAt(raw, i, "true")) { value = true; return true; }
        if (TokenAt(raw, i, "false")) { value = false; return true; }
        return false;
    }

    static bool TokenAt(string raw, int index, string token)
    {
        if (index < 0 || index + token.Length > raw.Length) return false;
        if (string.Compare(raw, index, token, 0, token.Length, StringComparison.OrdinalIgnoreCase) != 0)
            return false;
        int next = index + token.Length;
        if (next >= raw.Length) return true;
        char c = raw[next];
        return char.IsWhiteSpace(c) || c == ',' || c == '}';
    }
    // ------------------------------------------------------------ API 形状

    static void RunApiShapeCases(CheckResult result)
    {
        Type gameType = typeof(KitchenGame);
        Add(result, "D3-API-01", "KitchenGame.CurrentDayPhase",
            "public instance property，类型 DayPhase",
            IsReadableProperty(gameType, "CurrentDayPhase", typeof(DayPhase)),
            DescribeProperty(gameType, "CurrentDayPhase"));
        Add(result, "D3-API-02", "KitchenGame.DayEndMessage / DayRankMessage",
            "两者都是 public instance string property，不是方法",
            IsReadableProperty(gameType, "DayEndMessage", typeof(string))
                && IsReadableProperty(gameType, "DayRankMessage", typeof(string)),
            DescribeProperty(gameType, "DayEndMessage") + "; " + DescribeProperty(gameType, "DayRankMessage"));
        Add(result, "D3-API-03", "KitchenGame.M3ModalOpen / EndStateVisible",
            "均为 public instance bool property",
            IsReadableProperty(gameType, "M3ModalOpen", typeof(bool))
                && IsReadableProperty(gameType, "EndStateVisible", typeof(bool)),
            DescribeProperty(gameType, "M3ModalOpen") + "; " + DescribeProperty(gameType, "EndStateVisible"));
        Add(result, "D3-API-04", "KitchenGame 导航与重开方法",
            "Replay():bool；ResetRoundAndReturnToSelection():void；OpenEndReviews():bool；OpenEndRanking():bool",
            HasMethod(gameType, "Replay", typeof(bool))
                && HasMethod(gameType, "ResetRoundAndReturnToSelection", typeof(void))
                && HasMethod(gameType, "OpenEndReviews", typeof(bool))
                && HasMethod(gameType, "OpenEndRanking", typeof(bool)),
            DescribeMethod(gameType, "Replay") + "; "
                + DescribeMethod(gameType, "ResetRoundAndReturnToSelection") + "; "
                + DescribeMethod(gameType, "OpenEndReviews") + "; "
                + DescribeMethod(gameType, "OpenEndRanking"));
        EventInfo resetEvent = gameType.GetEvent("RoundResetCompleted",
            BindingFlags.Public | BindingFlags.Instance);
        Add(result, "D3-API-05", "KitchenGame.RoundResetCompleted",
            "public event Action<RoundResetFacts>（D4/D5 参与接口，未实现 D4/D5）",
            resetEvent != null && resetEvent.EventHandlerType == typeof(Action<RoundResetFacts>),
            resetEvent == null ? "<missing>" : resetEvent.EventHandlerType.ToString());

        MethodInfo eval = typeof(DayFlowState).GetMethod(
            "EvaluateDayPhase", BindingFlags.Public | BindingFlags.Static,
            null, new[] { typeof(KitchenModel) }, null);
        Add(result, "D3-API-06", "DayFlowState.EvaluateDayPhase(KitchenModel)",
            "public static DayPhase，只读模型",
            eval != null && eval.ReturnType == typeof(DayPhase),
            eval == null ? "<missing>" : eval.ToString());
        string[] phaseNames = Enum.GetNames(typeof(DayPhase));
        Add(result, "D3-API-07", "DayPhase 成员",
            "SelectCat / PreOpen / Playing / AwaitFinalMoney / EndOptions / Bankrupt / Closing，顺序固定",
            phaseNames.Length == 7 && phaseNames[0] == "SelectCat"
                && phaseNames[1] == "PreOpen" && phaseNames[2] == "Playing"
                && phaseNames[3] == "AwaitFinalMoney" && phaseNames[4] == "EndOptions"
                && phaseNames[5] == "Bankrupt" && phaseNames[6] == "Closing",
            string.Join(",", phaseNames));

        MethodInfo validate = typeof(M3EndAssets).GetMethod(
            "ValidateFormalPage", BindingFlags.Public | BindingFlags.Static,
            null, new[] { typeof(GameObject), typeof(string[]).MakeByRefType() }, null);
        Add(result, "D3-API-08", "M3EndAssets.ValidateFormalPage",
            "public static bool ValidateFormalPage(GameObject, out string[])",
            validate != null && validate.ReturnType == typeof(bool),
            validate == null ? "<missing>" : validate.ToString());

        MethodInfo tryLoad = typeof(M3EndAssets).GetMethod(
            "TryLoad", BindingFlags.Public | BindingFlags.Static, null,
            new[] { typeof(M3EndAssets).MakeByRefType(), typeof(string[]).MakeByRefType() }, null);
        Add(result, "D3-API-09", "M3EndAssets.TryLoad",
            "public static bool TryLoad(out M3EndAssets, out string[])",
            tryLoad != null && tryLoad.ReturnType == typeof(bool),
            tryLoad == null ? "<missing>" : tryLoad.ToString());

        Add(result, "D3-API-10", "EndShiftView 只读检查接口",
            "Owner / PresentationReady 可读，Refresh():void 公开",
            IsReadableProperty(typeof(EndShiftView), "Owner", typeof(KitchenGame))
                && IsReadableProperty(typeof(EndShiftView), "PresentationReady", typeof(bool))
                && HasMethod(typeof(EndShiftView), "Refresh", typeof(void)),
            DescribeProperty(typeof(EndShiftView), "Owner") + "; "
                + DescribeProperty(typeof(EndShiftView), "PresentationReady") + "; "
                + DescribeMethod(typeof(EndShiftView), "Refresh"));
        Add(result, "D3-API-11", "EndShiftView.DeliveryIssues",
            "public IReadOnlyList<string> 可读，只报告缺件诊断",
            IsReadableProperty(typeof(EndShiftView), "DeliveryIssues",
                typeof(IReadOnlyList<string>)),
            DescribeProperty(typeof(EndShiftView), "DeliveryIssues"));
    }

    static bool IsReadableProperty(Type owner, string name, Type expected)
    {
        PropertyInfo property = owner.GetProperty(name,
            BindingFlags.Public | BindingFlags.Instance);
        return property != null && property.PropertyType == expected && property.CanRead
            && property.GetGetMethod(false) != null;
    }

    static bool HasMethod(Type owner, string name, Type returnType, params Type[] arguments)
    {
        MethodInfo method = owner.GetMethod(name,
            BindingFlags.Public | BindingFlags.Instance, null,
            arguments.Length == 0 ? Type.EmptyTypes : arguments, null);
        return method != null && method.ReturnType == returnType;
    }

    static string DescribeProperty(Type owner, string name)
    {
        PropertyInfo property = owner.GetProperty(name,
            BindingFlags.Public | BindingFlags.Instance);
        return property == null ? name + "=<missing>" : name + ":" + property.PropertyType.Name;
    }

    static string DescribeMethod(Type owner, string name)
    {
        MethodInfo method = owner.GetMethod(name,
            BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        return method == null ? name + "=<missing>" : name + "():" + method.ReturnType.Name;
    }

    // ------------------------------------------------------------ 旧 S1 安全包装 / 已退役 S2

    /// <summary>
    /// 与旧 S1UiChecks.Run 使用同一 SessionState 键和既有 InitializeOnLoad 退出钩子，
    /// 但绝不调用 PrototypeBuild.Prepare 或 S1UiChecks.Run；场景只在内存里新建且不保存。
    /// </summary>
    public static void RunLegacyS1()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("M3D3Checks 旧回归包装只能在 EditMode 启动；当前已在 Play 或切换中。");
            return;
        }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject probe = new GameObject("S1 Probe");
        probe.AddComponent<S1UiProbe>();

        SessionState.SetBool(S1StartedKey, true);
        SessionState.SetBool(S1FinishedKey, false);
        SessionState.SetBool(S1PassedKey, false);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>
    /// 旧 S2 包装已退役：S2UiProbe 在 2026-11-25 集成提交后引用的旧平板页面节点
    /// 已被交付 prefab 整页取代，页面级验收改由 -ordering-buttons-only、
    /// -reviews-ui-only、-rankings-ui-only、-new-items-ui-only、-pause-ui-only、
    /// -cooking-hud-check 与 -opening-ui-smoke 承担。
    /// </summary>
    public static void RunLegacyS2()
    {
        Debug.Log("M3_S2_CHECKS_RETIRED legacy S2 wrapper removed; tablet pages are covered by the focused smokes");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    // ------------------------------------------------------------ 证据

    static string EvidenceDirectory
    {
        get
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-evidence-dir", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrEmpty(args[i + 1]))
                    return Path.GetFullPath(args[i + 1]);
            }
            return Path.GetFullPath(Path.Combine(
                Directory.GetCurrentDirectory(), "outputs", "M3-D3", "checks"));
        }
    }

    static void Add(CheckResult result, string caseId, string input, string expect,
        bool passed, string actual)
    {
        result.cases.Add(new CaseRow
        {
            caseId = caseId,
            input = input,
            expect = expect,
            actual = actual ?? string.Empty,
            verdict = passed ? "PASS" : "FAIL",
        });
        if (!passed) result.issues.Add(caseId + ": " + actual);
    }

    static bool IssuesContain(string[] issues, string fragment)
    {
        if (issues == null || string.IsNullOrEmpty(fragment)) return false;
        for (int i = 0; i < issues.Length; i++)
            if (issues[i] != null && issues[i].IndexOf(fragment, StringComparison.Ordinal) >= 0)
                return true;
        return false;
    }

    static string IssuesText(string[] issues)
    {
        if (issues == null || issues.Length == 0) return "0";
        var text = new StringBuilder();
        for (int i = 0; i < issues.Length; i++)
        {
            if (i > 0) text.Append(" | ");
            text.Append(issues[i]);
        }
        return text.ToString();
    }

    static void WriteAll(CheckResult result)
    {
        Directory.CreateDirectory(result.evidenceDirectory);
        string basePath = Path.Combine(result.evidenceDirectory, "m3d3-checks");
        File.WriteAllText(basePath + ".json", JsonUtility.ToJson(result, true), Utf8);
        File.WriteAllText(basePath + ".csv", BuildCsv(result), Utf8);
        File.WriteAllText(basePath + ".txt", BuildText(result), Utf8);
    }

    static void TryWriteAll(CheckResult result)
    {
        try
        {
            WriteAll(result);
        }
        catch (Exception error)
        {
            Debug.LogError("M3D3Checks 证据写入失败：" + error);
        }
    }

    static string BuildCsv(CheckResult result)
    {
        var csv = new StringBuilder();
        csv.AppendLine("caseId,input,expect,actual,verdict");
        foreach (CaseRow row in result.cases)
        {
            csv.Append(Csv(row.caseId)).Append(',')
                .Append(Csv(row.input)).Append(',')
                .Append(Csv(row.expect)).Append(',')
                .Append(Csv(row.actual)).Append(',')
                .Append(Csv(row.verdict)).AppendLine();
        }
        return csv.ToString();
    }

    static string Csv(string value)
    {
        return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
    }

    static string BuildText(CheckResult result)
    {
        var text = new StringBuilder();
        text.AppendLine("M3-D3 checks");
        text.AppendLine("status=" + result.status);
        text.AppendLine("checkType=" + result.checkType);
        text.AppendLine("synthetic_prerequisites=" + result.synthetic_prerequisites);
        text.AppendLine("a2FormalPageResource=" + result.a2FormalPageResource);
        text.AppendLine("a2FormalPageDelivered=" + result.a2FormalPageDelivered);
        text.AppendLine("V5=" + result.v5 + " V6=" + result.v6 + " V7=" + result.v7);
        text.AppendLine("cases=" + result.cases.Count + " pass=" + result.pass + " fail=" + result.fail);
        text.AppendLine();
        foreach (CaseRow row in result.cases)
        {
            text.AppendLine("[" + row.verdict + "] " + row.caseId);
            text.AppendLine("  input: " + row.input);
            text.AppendLine("  expect: " + row.expect);
            text.AppendLine("  actual: " + row.actual);
        }
        return text.ToString();
    }

    static readonly Encoding Utf8 = new UTF8Encoding(false);
}