using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-Q1：正式一盘一份与两盘交付的模型级检查；不启动 Play Mode。</summary>
public static class M4Q1Checks
{
    const string PassLine = "M4_Q1_CHECKS_PASS";
    const string FailLine = "M4_Q1_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/Q1 Two Plate Delivery Checks")]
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

        var formal = new KitchenModel(new PrototypeConfig(), null, true, true);
        formal.BeginPreOpenDay();
        formal.TryOpenDay();
        formal.book.index = 2;
        Check(rows, ref pass, ref fail, "formal-single-plate", "true|true|0",
            formal.MustWashPlates + "|" + formal.EconomyEnabled + "|" + formal.PendingDeliveredPlateCount,
            formal.MustWashPlates && formal.EconomyEnabled && formal.PendingDeliveredPlateCount == 0);

        int reviews0 = formal.reviews.Count;
        Item first = Order3Plate(false, false);
        formal.held = first;
        bool firstAccepted = formal.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "formal-first-plate-partial", "true|0|false|1|0|contains 已交 1 / 2",
            firstAccepted + "|" + formal.moneyOnTable + "|" + formal.served + "|" +
            formal.PendingDeliveredPlateCount + "|" + (formal.reviews.Count - reviews0) + "|" + formal.message,
            firstAccepted && formal.moneyOnTable == 0 && !formal.served
                && formal.PendingDeliveredPlateCount == 1 && formal.reviews.Count == reviews0
                && formal.message.Contains("已交 1 / 2"));

        Item second = Order3Plate(true, false);
        formal.held = second;
        bool secondAccepted = formal.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "formal-second-plate-complete", "true|true|240|1|0",
            secondAccepted + "|" + formal.served + "|" + formal.moneyOnTable + "|" +
            (formal.reviews.Count - reviews0) + "|" + formal.PendingDeliveredPlateCount,
            secondAccepted && formal.served && formal.moneyOnTable == 240
                && formal.reviews.Count == reviews0 + 1 && formal.PendingDeliveredPlateCount == 0);

        int reviewCount = formal.reviews.Count;
        int balanceBeforePay = formal.balance;
        bool pay = formal.Press(Spot.Delivery);
        bool repeat = formal.Press(Spot.Delivery);
        // 收最后一单会同时结束营业日：进账 240、扣当日房租水电 100，余额净增 140。
        Check(rows, ref pass, ref fail, "formal-payment-idempotent", "true|false|140|3|1",
            pay + "|" + repeat + "|" + (formal.balance - balanceBeforePay) + "|" + formal.book.index + "|" +
            formal.reviews.Count,
            pay && !repeat && formal.balance - balanceBeforePay == 240 - BusinessRules.DailyFee && formal.book.index == 3
                && formal.reviews.Count == reviewCount);

        var wrong = new KitchenModel(new PrototypeConfig(), null, true, true);
        wrong.BeginPreOpenDay(); wrong.TryOpenDay(); wrong.book.index = 2;
        wrong.held = WrongPlate(false);
        bool wrongAccepted = wrong.Press(Spot.Delivery);
        wrong.held = Order3Plate(true, false);
        bool wrongSecond = wrong.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "formal-wrong-still-accepted", "true|true|true",
            wrongAccepted + "|" + wrongSecond + "|" + (wrong.reviews.Latest != null && wrong.reviews.Latest.wrong),
            wrongAccepted && wrongSecond && wrong.reviews.Latest != null && wrong.reviews.Latest.wrong);

        var burnt = new KitchenModel(new PrototypeConfig(), null, true, true);
        burnt.BeginPreOpenDay(); burnt.TryOpenDay(); burnt.book.index = 2;
        burnt.held = Order3Plate(false, true);
        bool burntFirst = burnt.Press(Spot.Delivery);
        burnt.held = Order3Plate(true, false);
        bool burntSecond = burnt.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "formal-burnt-still-accepted", "true|true|true",
            burntFirst + "|" + burntSecond + "|" + (burnt.reviews.Latest != null && burnt.reviews.Latest.burnt),
            burntFirst && burntSecond && burnt.reviews.Latest != null && burnt.reviews.Latest.burnt);

        var legacy = new KitchenModel(new PrototypeConfig(), null, true, false);
        legacy.BeginPreOpenDay(); legacy.TryOpenDay(); legacy.book.index = 2;
        legacy.held = Order3Plate(false, false);
        legacy.held.cakes.Add(SecondCake());
        bool legacyAccepted = legacy.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "legacy-two-cake-plate", "true|true|240|1",
            legacyAccepted + "|" + legacy.served + "|" + legacy.moneyOnTable + "|" + legacy.reviews.Count,
            legacyAccepted && legacy.served && legacy.moneyOnTable == 240 && legacy.reviews.Count == 1);

        WriteEvidence(rows, pass, fail);
        Debug.Log((failLine(fail)) + " " + pass + "/" + fail);
        return fail;
    }

    static string failLine(int fail) { return fail == 0 ? PassLine : FailLine; }

    static Item Order3Plate(bool chocolate, bool burnt)
    {
        var plate = new Item(Kind.Plate);
        var cake = new Item(Kind.FoldedCake);
        cake.burnt = burnt;
        cake.contents.Add(chocolate ? Ingredient.Chocolate : Ingredient.Strawberry);
        cake.contents.Add(Ingredient.Cream);
        plate.cakes.Add(cake);
        return plate;
    }

    static Item WrongPlate(bool burnt)
    {
        var plate = new Item(Kind.Plate);
        var cake = new Item(Kind.FoldedCake);
        cake.burnt = burnt;
        cake.contents.Add(Ingredient.Potato);
        plate.cakes.Add(cake);
        return plate;
    }

    static Item SecondCake()
    {
        var cake = new Item(Kind.FoldedCake);
        cake.contents.Add(Ingredient.Chocolate);
        cake.contents.Add(Ingredient.Cream);
        return cake;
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
        text.AppendLine("criterion=Q1-formal-single-plate-partial-delivery; no Play Mode, full M2/M3 suites not run by Q1");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-q1-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-q1-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-Q1");
    }
}