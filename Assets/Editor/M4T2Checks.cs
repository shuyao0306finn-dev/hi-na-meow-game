using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M4-T2：检查练习 1/3–3/3、事实超前、回收、跳过二次确认、清理与开门门禁，不启动 Play Mode。
/// 运行：Unity.exe -batchmode -quit -projectPath <项目> -executeMethod M4T2Checks.Run -evidence-dir <工程外目录>
/// </summary>
public static class M4T2Checks
{
    const string PassLine = "M4_T2_CHECKS_PASS";
    const string FailLine = "M4_T2_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/T2 Practice and Door Checks")]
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
        var d = new FirstDayDirector();
        d.Begin();
        d.TryConfirmNames("小明", "小馆", out _);
        Check(rows, ref pass, ref fail, "starts-move", "Move|Batter|false",
            d.Stage + "|" + d.Step + "|" + d.CanOpenDoor,
            d.Stage == PreOpenStage.Move && d.Step == PracticeStep.Batter && !d.CanOpenDoor);
        Check(rows, ref pass, ref fail, "door-blocked-before-practice", "false|contains 练习",
            d.CanOpenDoor + "|" + (d.Stage == PreOpenStage.Move ? "练习" : ""),
            !d.CanOpenDoor);

        bool shortMove = d.ObserveMovement(0.49f, 15f);
        bool completeMove = d.ObserveMovement(0.01f, 0f);
        Check(rows, ref pass, ref fail, "move-threshold", "false|true|Practice|1 / 3",
            shortMove + "|" + completeMove + "|" + d.Stage + "|" + d.ProgressLabel,
            !shortMove && completeMove && d.Stage == PreOpenStage.Practice && d.ProgressLabel == "1 / 3");

        var batter = new Item(Kind.Batter);
        model.slots[Spot.Spare] = batter;
        d.Tick(model);
        Check(rows, ref pass, ref fail, "step-batter-to-bake", "Bake|2 / 3",
            d.Step + "|" + d.ProgressLabel,
            d.Step == PracticeStep.Bake && d.ProgressLabel == "2 / 3");

        model.pan = new Item(Kind.OpenCake);
        model.bakeTime = 2f * model.config.bakingStageSeconds;
        d.Tick(model);
        Check(rows, ref pass, ref fail, "step-bake-to-platefold", "PlateFold|3 / 3",
            d.Step + "|" + d.ProgressLabel,
            d.Step == PracticeStep.PlateFold && d.ProgressLabel == "3 / 3");

        Item practicePlate = MakeFoldedPotatoPlate();
        model.slots[Spot.Spare] = practicePlate;
        d.Tick(model);
        Check(rows, ref pass, ref fail, "step-platefold-to-recycle", "Recycle|3 / 3",
            d.Step + "|" + d.ProgressLabel,
            d.Step == PracticeStep.Recycle && d.ProgressLabel == "3 / 3");

        int balanceBefore = model.balance;
        int reviewBefore = model.reviews.Count;
        model.held = practicePlate;
        model.slots[Spot.Spare] = null;
        bool trashed = model.Press(Spot.Trash);
        d.Tick(model);
        Check(rows, ref pass, ref fail, "recycle-closes-practice", "true|true|ReadyToOpen|true",
            trashed + "|" + d.PracticeClosed + "|" + d.Stage + "|" + d.NeedsPracticeCleanup,
            trashed && d.PracticeClosed && d.Stage == PreOpenStage.ReadyToOpen && d.NeedsPracticeCleanup);
        Check(rows, ref pass, ref fail, "practice-not-order", "0|0|false|false|0",
            model.book.index + "|" + (model.reviews.Count - reviewBefore) + "|" + model.served + "|" + model.settled
                + "|" + (model.balance - balanceBefore),
            model.book.index == 0 && model.reviews.Count == reviewBefore && !model.served && !model.settled
                && model.balance == balanceBefore);
        Check(rows, ref pass, ref fail, "door-blocked-until-cleanup", "false",
            d.CanOpenDoor.ToString().ToLowerInvariant(), !d.CanOpenDoor);

        model.ClearPracticeItems();
        d.MarkPracticeCleanupApplied();
        Check(rows, ref pass, ref fail, "cleanup-restores-stations", "true|true|true|true|true|true|true",
            (model.held == null) + "|" + (model.pan == null) + "|" + (model.CakeInPan(Spot.Pan2) == null)
                + "|" + IsKind(model.At(Spot.BowlShelf), Kind.Bowl) + "|" + IsKind(model.At(Spot.ToolShelf), Kind.Mixer)
                + "|" + IsKind(model.At(Spot.PlateShelf), Kind.Plate) + "|" + IsKind(model.At(Spot.ExtinguisherShelf), Kind.Extinguisher),
            model.held == null && model.pan == null && model.CakeInPan(Spot.Pan2) == null
                && IsKind(model.At(Spot.BowlShelf), Kind.Bowl) && IsKind(model.At(Spot.ToolShelf), Kind.Mixer)
                && IsKind(model.At(Spot.PlateShelf), Kind.Plate) && IsKind(model.At(Spot.ExtinguisherShelf), Kind.Extinguisher));
        Check(rows, ref pass, ref fail, "door-allowed-after-cleanup", "true|empty-progress",
            d.CanOpenDoor + "|" + d.ProgressLabel,
            d.CanOpenDoor && d.ProgressLabel == string.Empty);

        var consumed = new KitchenModel(new PrototypeConfig(), null, true);
        int flour0 = consumed.flourStock;
        int potato0 = consumed.potatoStock;
        consumed.Press(Spot.BowlShelf);
        consumed.Press(Spot.Flour);
        consumed.Press(Spot.Spare);
        consumed.Press(Spot.PotatoShelf);
        int flourAfterTake = consumed.flourStock;
        int potatoAfterTake = consumed.potatoStock;
        consumed.ClearPracticeItems();
        Check(rows, ref pass, ref fail, "consumed-materials-not-refunded", "7|3|7|3",
            flourAfterTake + "|" + potatoAfterTake + "|" + consumed.flourStock + "|" + consumed.potatoStock,
            flour0 == 8 && potato0 == 4 && flourAfterTake == 7 && potatoAfterTake == 3
                && consumed.flourStock == 7 && consumed.potatoStock == 3);

        var skipModel = new KitchenModel(new PrototypeConfig(), null, true);
        skipModel.BeginPreOpenDay();
        var skip = new FirstDayDirector();
        skip.Begin();
        skip.TryConfirmNames("小明", "小馆", out _);
        skip.ObserveMovement(0.5f, 15f);
        bool firstSkip = skip.RequestSkipPractice();
        bool secondSkip = skip.RequestSkipPractice();
        bool thirdSkip = skip.RequestSkipPractice();
        Check(rows, ref pass, ref fail, "skip-double-confirm", "false|true|false|true|true",
            firstSkip + "|" + secondSkip + "|" + thirdSkip + "|" + skip.PracticeSkipped + "|" + skip.NeedsPracticeCleanup,
            !firstSkip && secondSkip && !thirdSkip && skip.PracticeSkipped && skip.NeedsPracticeCleanup);
        skipModel.ClearPracticeItems();
        skip.MarkPracticeCleanupApplied();
        Check(rows, ref pass, ref fail, "skip-ready-once", "ReadyToOpen|true|false",
            skip.Stage + "|" + skip.CanOpenDoor + "|" + skip.NeedsPracticeCleanup,
            skip.Stage == PreOpenStage.ReadyToOpen && skip.CanOpenDoor && !skip.NeedsPracticeCleanup);

        var aheadModel = new KitchenModel(new PrototypeConfig(), null, true);
        aheadModel.BeginPreOpenDay();
        var ahead = new FirstDayDirector();
        ahead.Begin();
        ahead.TryConfirmNames("小明", "小馆", out _);
        ahead.ObserveMovement(0.5f, 15f);
        aheadModel.slots[Spot.Spare] = MakeFoldedPotatoPlate();
        ahead.Tick(aheadModel);
        Check(rows, ref pass, ref fail, "fact-ahead-jumps-to-recycle", "Recycle|3 / 3",
            ahead.Step + "|" + ahead.ProgressLabel,
            ahead.Step == PracticeStep.Recycle && ahead.ProgressLabel == "3 / 3");

        var priority = new FirstDayDirector();
        priority.Begin();
        priority.TryConfirmNames("小明", "小馆", out _);
        priority.ObserveMovement(0.5f, 15f);
        var pm = new KitchenModel(new PrototypeConfig(), null, true);
        pm.BeginPreOpenDay();
        pm.pan = new Item(Kind.OpenCake);
        pm.bakeTime = 2f * pm.config.bakingStageSeconds;
        string cooked = priority.FocusOf(pm).ToString();
        pm.bakeTime = 3f * pm.config.bakingStageSeconds;
        string burnt = priority.FocusOf(pm).ToString();
        pm.bakeTime = 4f * pm.config.bakingStageSeconds;
        string fire = priority.FocusOf(pm).ToString();
        Check(rows, ref pass, ref fail, "hint-priority", "Cooked|Burnt|Fire",
            cooked + "|" + burnt + "|" + fire,
            cooked == "Cooked" && burnt == "Burnt" && fire == "Fire");

        var moveOnly = new FirstDayDirector();
        moveOnly.Begin();
        moveOnly.TryConfirmNames("小明", "小馆", out _);
        moveOnly.ObserveMovement(0.5f, 14.99f);
        Check(rows, ref pass, ref fail, "yaw-threshold", "Move|false",
            moveOnly.Stage + "|" + moveOnly.MoveDone,
            moveOnly.Stage == PreOpenStage.Move && !moveOnly.MoveDone);

        WriteEvidence(rows, pass, fail);
        Debug.Log((fail == 0 ? PassLine : FailLine) + " " + pass + "/" + fail);
        return fail;
    }

    static Item MakeFoldedPotatoPlate()
    {
        var plate = new Item(Kind.Plate);
        var cake = new Item(Kind.FoldedCake);
        cake.contents.Add(Ingredient.Potato);
        plate.cakes.Add(cake);
        return plate;
    }

    static bool IsKind(Item item, Kind kind)
    {
        return item != null && item.kind == kind;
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
        text.AppendLine("criterion=T2-practice-recycle-skip-door; no Play Mode, full M2/M3 suites not run by T2");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t2-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t2-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-T2");
    }
}