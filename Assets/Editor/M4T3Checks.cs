using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-T3：检查三单提示、第二单供给步骤、冷冻/冰箱提示与最小日账本，不启动 Play Mode。</summary>
public static class M4T3Checks
{
    const string PassLine = "M4_T3_CHECKS_PASS";
    const string FailLine = "M4_T3_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/T3 Supply Cold and Ledger Checks")]
    public static void RunMenu()
    {
        int failures = Execute();
        Debug.Log((failures == 0 ? PassLine : FailLine) + " failures=" + failures);
    }

    public static void Run()
    {
        int failures = Execute();
        if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static int Execute()
    {
        var rows = new List<string>();
        int pass = 0, fail = 0;

        var model = new KitchenModel(new PrototypeConfig(), null, true);
        model.BeginPreOpenDay();
        model.book.index = 1;
        var tablet = new TabletState();
        Check(rows, ref pass, ref fail, "supply-open-unlocks", "OpenUnlocks",
            SupplyGuideState.Evaluate(model, tablet).ToString(),
            SupplyGuideState.Evaluate(model, tablet) == SupplyGuideStep.OpenUnlocks);

        tablet.OpenApp(TabletApp.Unlocks);
        Check(rows, ref pass, ref fail, "supply-confirm-unlocks", "ConfirmUnlocks",
            SupplyGuideState.Evaluate(model, tablet).ToString(),
            SupplyGuideState.Evaluate(model, tablet) == SupplyGuideStep.ConfirmUnlocks);

        Ingredient[] five = { Ingredient.Ham, Ingredient.Floss, Ingredient.Strawberry, Ingredient.Chocolate, Ingredient.Cream };
        string why = string.Empty;
        for (int i = 0; i < five.Length; i++) model.commerce.TryUnlock(five[i], out why);
        Check(rows, ref pass, ref fail, "five-unlocked", "true",
            SupplyGuideState.AllFiveUnlocked(model).ToString().ToLowerInvariant(),
            SupplyGuideState.AllFiveUnlocked(model));

        tablet.OpenApp(TabletApp.Supply);
        Check(rows, ref pass, ref fail, "supply-order-step", "OrderSupply",
            SupplyGuideState.Evaluate(model, tablet).ToString(),
            SupplyGuideState.Evaluate(model, tablet) == SupplyGuideStep.OrderSupply);

        var cart = new List<CartLine>
        {
            new CartLine(SupplySku.Ham, 1), new CartLine(SupplySku.Floss, 1),
            new CartLine(SupplySku.Strawberry, 1), new CartLine(SupplySku.Chocolate, 1),
            new CartLine(SupplySku.Cream, 1),
        };
        bool submitted = model.commerce.TrySubmitOrder(cart, out why);
        Check(rows, ref pass, ref fail, "supply-box-waiting", "true|100|100",
            submitted + "|" + model.balance + "|" + model.TodayPurchases,
            submitted && model.commerce.BoxWaiting && model.balance == 100 && model.TodayPurchases == 100);
        Check(rows, ref pass, ref fail, "supply-close-tablet", "CloseTablet",
            SupplyGuideState.Evaluate(model, tablet).ToString(),
            SupplyGuideState.Evaluate(model, tablet) == SupplyGuideStep.CloseTablet);

        tablet.Close();
        Check(rows, ref pass, ref fail, "supply-receive-box", "ReceiveBox",
            SupplyGuideState.Evaluate(model, tablet).ToString(),
            SupplyGuideState.Evaluate(model, tablet) == SupplyGuideStep.ReceiveBox);
        bool received = model.commerce.TryReceiveBox(out why);
        Check(rows, ref pass, ref fail, "supply-ready", "true|Ready",
            received + "|" + SupplyGuideState.Evaluate(model, tablet),
            received && SupplyGuideState.Evaluate(model, tablet) == SupplyGuideStep.Ready);

        Check(rows, ref pass, ref fail, "supply-cards", "true|true|true",
            (TutorialPresentationCatalog.Find("TXT-SUP-01") != null) + "|" +
            (TutorialPresentationCatalog.Find("TXT-SUP-04") != null) + "|" +
            (TutorialPresentationCatalog.Find("TXT-SUP-06") != null),
            TutorialPresentationCatalog.Find("TXT-SUP-01") != null
                && TutorialPresentationCatalog.Find("TXT-SUP-04") != null
                && TutorialPresentationCatalog.Find("TXT-SUP-06") != null);

        var cold = new KitchenModel(new PrototypeConfig(), null, true);
        cold.book.index = 2;
        var tutorial = new TutorialState();
        Check(rows, ref pass, ref fail, "cold01-trigger", "true|false",
            tutorial.IsTriggered("TUT-COLD-01", cold) + "|" + tutorial.IsCompleted("TUT-COLD-01", cold),
            tutorial.IsTriggered("TUT-COLD-01", cold) && !tutorial.IsCompleted("TUT-COLD-01", cold));
        cold.held = new Item(Kind.Strawberry);
        Check(rows, ref pass, ref fail, "cold01-complete-cold02-start", "true|true|true",
            tutorial.IsCompleted("TUT-COLD-01", cold) + "|" +
            tutorial.IsTriggered("TUT-COLD-02", cold) + "|" +
            tutorial.IsActiveRelevant("TUT-COLD-02", cold),
            tutorial.IsCompleted("TUT-COLD-01", cold)
                && tutorial.IsTriggered("TUT-COLD-02", cold)
                && tutorial.IsActiveRelevant("TUT-COLD-02", cold));
        cold.magicFridge.phase = MagicFridgePhase.Loaded;
        cold.held = new Item(Kind.StrawberryJar);
        Check(rows, ref pass, ref fail, "cold02-complete", "true|false",
            tutorial.IsCompleted("TUT-COLD-02", cold) + "|" + tutorial.IsTriggered("TUT-COLD-02", cold),
            tutorial.IsCompleted("TUT-COLD-02", cold) && !tutorial.IsTriggered("TUT-COLD-02", cold));

        var order = new KitchenModel(new PrototypeConfig(), null, true);
        var plate = new Item(Kind.Plate);
        var cake = new Item(Kind.FoldedCake);
        cake.contents.Add(Ingredient.Potato);
        plate.cakes.Add(cake);
        order.held = plate;
        var orderTutorial = new TutorialState();
        Check(rows, ref pass, ref fail, "tut07-trigger", "true|false",
            orderTutorial.IsTriggered("TUT-07", order) + "|" + orderTutorial.IsCompleted("TUT-07", order),
            orderTutorial.IsTriggered("TUT-07", order) && !orderTutorial.IsCompleted("TUT-07", order));
        order.served = true;
        order.moneyOnTable = 100;
        Check(rows, ref pass, ref fail, "tut08-trigger", "true|true|false",
            orderTutorial.IsCompleted("TUT-07", order) + "|" +
            orderTutorial.IsTriggered("TUT-08", order) + "|" +
            orderTutorial.IsCompleted("TUT-08", order),
            orderTutorial.IsCompleted("TUT-07", order)
                && orderTutorial.IsTriggered("TUT-08", order)
                && !orderTutorial.IsCompleted("TUT-08", order));
        order.moneyOnTable = 0;
        Check(rows, ref pass, ref fail, "tut08-complete", "true",
            orderTutorial.IsCompleted("TUT-08", order).ToString().ToLowerInvariant(),
            orderTutorial.IsCompleted("TUT-08", order));

        var facts = new RatingFacts { legal = true, stars = 5, waitingSeconds = 2f };
        ReviewEntry review = order.reviews.Build(order.Order, facts, plate, 1, "test");
        order.reviews.Add(review);
        Check(rows, ref pass, ref fail, "tut09-trigger", "true",
            orderTutorial.IsTriggered("TUT-09", order).ToString().ToLowerInvariant(),
            orderTutorial.IsTriggered("TUT-09", order));

        var ledger = new KitchenModel(new PrototypeConfig(), null, true);
        ledger.RecordPurchase(100);
        ledger.RecordTeachingCost(15);
        ledger.RecordIncome(500);
        ledger.balance = 600;
        Check(rows, ref pass, ref fail, "day-ledger-standard", "100|15|500|385|600",
            ledger.TodayPurchases + "|" + ledger.TeachingCost + "|" + ledger.TodayReceipts + "|"
                + ledger.TodayProfit + "|" + ledger.balance,
            ledger.TodayPurchases == 100 && ledger.TeachingCost == 15 && ledger.TodayReceipts == 500
                && ledger.TodayProfit == 385 && ledger.balance == 600);

        var bubble = new TutorialBubbleState();
        bubble.Set("TXT-SUP-04", SupplyGuideState.Sup04Text);
        string first = bubble.CurrentText;
        bool firstAdvance = bubble.Advance();
        string second = bubble.CurrentText;
        bool secondAdvance = bubble.Advance();
        Check(rows, ref pass, ref fail, "supply-bubble-split", "2|true|true|false",
            bubble.Count + "|" + firstAdvance + "|" + (first != second) + "|" + secondAdvance,
            bubble.Count == 2 && firstAdvance && first != second && !secondAdvance);
        bubble.Set("TUT-07", "第一句／第二句");
        Check(rows, ref pass, ref fail, "bubble-reset-on-id", "2|0",
            bubble.Count + "|" + bubble.Index,
            bubble.Count == 2 && bubble.Index == 0);

        WriteEvidence(rows, pass, fail);
        Debug.Log((fail == 0 ? PassLine : FailLine) + " " + pass + "/" + fail);
        return fail;
    }

    static void Check(List<string> rows, ref int pass, ref int fail, string name, string expected, string actual, bool ok)
    {
        if (ok) pass++; else fail++;
        rows.Add(name + "," + Csv(expected) + "," + Csv(actual) + "," + (ok ? "PASS" : "FAIL"));
    }

    static string Csv(string value)
    {
        if (value == null) return "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    static void WriteEvidence(List<string> rows, int pass, int fail)
    {
        string dir = EvidenceDirectory();
        Directory.CreateDirectory(dir);
        var text = new StringBuilder();
        text.AppendLine(fail == 0 ? PassLine : FailLine);
        text.AppendLine("pass=" + pass + " fail=" + fail);
        text.AppendLine("criterion=T3-supply-cold-tut07to09-ledger; no Play Mode, full M2/M3 suites not run by T3");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t3-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t3-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-T3");
    }
}