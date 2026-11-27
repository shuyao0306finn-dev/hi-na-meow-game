using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-D3：检查内存跨日结转、保留/清空字段、次日 PreOpen 与重复调用，不启动 Play Mode。</summary>
public static class M4D3Checks
{
    const string PassLine = "M4_D3_CHECKS_PASS";
    const string FailLine = "M4_D3_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/D3 Next Day Checks")]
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

        var model = new KitchenModel(new PrototypeConfig(), null, true, true);
        model.book.index = 3;
        model.dayRuntime.dayOpen = true;
        model.dayRuntime.openedOnce = true;
        model.dayRuntime.nextDayApplied = true;
        model.balance = 600;
        model.flourStock = 3;
        model.potatoStock = 1;
        model.coldStock[Ingredient.Ham] = 2;
        model.RecordIncome(500);
        model.RecordPurchase(100);
        model.RecordTeachingCost(15);
        model.ranking = 1;
        model.shop.shopName = "跨日小店";
        model.commerce.TryUnlock(Ingredient.Ham, out _);
        model.slots[Spot.Spare] = new Item(Kind.Batter);
        model.held = new Item(Kind.Bowl);
        model.pan = new Item(Kind.OpenCake);
        model.wash.Start();
        var review = new ReviewEntry("R1-ORDER-01", "ORDER-01", "Customer01", "测试客人", 5, "好",
            "review/ORDER-01", false, false, false, 1f, 1, new[] { new[] { Ingredient.Potato } }, true);
        model.reviews.Add(review);

        model.Business.data.closed = true;
        bool carried = model.BeginNextDay();
        Check(rows, ref pass, ref fail, "next-day-accepted", "true|2|false|false|PreOpen",
            carried + "|" + model.dayRuntime.dayIndex + "|" + model.DayOpen + "|" + model.dayRuntime.openedOnce
                + "|" + DayFlowState.EvaluatePhase(model, true, model.DayOpen),
            carried && model.dayRuntime.dayIndex == 2 && !model.DayOpen && !model.dayRuntime.openedOnce
                && DayFlowState.EvaluatePhase(model, true, model.DayOpen) == DayPhase.PreOpen);

        Check(rows, ref pass, ref fail, "next-day-keeps-assets", "600|3|1|2|1|跨日小店|1|1",
            model.balance + "|" + model.flourStock + "|" + model.potatoStock + "|" + model.ColdStockOf(Ingredient.Ham)
                + "|" + model.reviews.Count + "|" + model.shop.shopName + "|" + model.ranking
                + "|" + (model.commerce.Unlocked(Ingredient.Ham) ? 1 : 0),
            model.balance == 600 && model.flourStock == 3 && model.potatoStock == 1
                && model.ColdStockOf(Ingredient.Ham) == 2 && model.reviews.Count == 1
                && model.shop.shopName == "跨日小店" && model.ranking == 1
                && model.commerce.Unlocked(Ingredient.Ham));

        Check(rows, ref pass, ref fail, "next-day-clears-daily", "0|0|0|0|0|0|0|0|0|0|0|0",
            model.book.index + "|" + model.TodayReceipts + "|" + model.TodayPurchases + "|" + model.TeachingCost
                + "|" + model.moneyOnTable + "|" + (model.held == null ? 0 : 1) + "|" + (model.pan == null ? 0 : 1)
                + "|" + (model.CakeInPan(Spot.Pan2) == null ? 0 : 1) + "|" + (model.wash.Running ? 1 : 0)
                + "|" + (model.served ? 1 : 0) + "|" + (model.settled ? 1 : 0) + "|" + model.PendingDeliveredPlateCount,
            model.book.index == 0 && model.TodayReceipts == 0 && model.TodayPurchases == 0
                && model.TeachingCost == 0 && model.moneyOnTable == 0 && model.held == null
                && model.pan == null && model.CakeInPan(Spot.Pan2) == null && !model.wash.Running
                && !model.served && !model.settled && model.PendingDeliveredPlateCount == 0);

        Check(rows, ref pass, ref fail, "next-day-restores-stations", "true|true|true|true",
            IsKind(model.At(Spot.BowlShelf), Kind.SmallBowl) + "|" + IsKind(model.At(Spot.ToolShelf), Kind.Mixer)
                + "|" + IsKind(model.At(Spot.ExtinguisherShelf), Kind.Extinguisher) + "|" + (model.At(Spot.PlateShelf) == null),
            IsKind(model.At(Spot.BowlShelf), Kind.SmallBowl) && IsKind(model.At(Spot.ToolShelf), Kind.Mixer)
                && IsKind(model.At(Spot.ExtinguisherShelf), Kind.Extinguisher) && model.At(Spot.PlateShelf) == null);

        bool repeated = model.BeginNextDay();
        Check(rows, ref pass, ref fail, "next-day-idempotent", "false|2|0",
            repeated + "|" + model.dayRuntime.dayIndex + "|" + model.book.index,
            !repeated && model.dayRuntime.dayIndex == 2 && model.book.index == 0);

        WriteEvidence(rows, pass, fail);
        Debug.Log((fail == 0 ? PassLine : FailLine) + " " + pass + "/" + fail);
        return fail;
    }

    static bool IsKind(Item item, Kind kind) { return item != null && item.kind == kind; }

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
        text.AppendLine("criterion=D3-next-day-carryover; no Play Mode, full M2/M3 suites not run by D3");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-d3-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-d3-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-D3");
    }
}