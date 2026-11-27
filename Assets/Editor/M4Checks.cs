using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M4-C1：只检查冻结契约本身，不跑 M2/M3 全量回归，不启动 Play Mode。
/// 运行：Unity.exe -batchmode -quit -projectPath <项目> -executeMethod M4Checks.Run -evidence-dir <工程外目录>
/// </summary>
public static class M4Checks
{
    const string PassLine = "M4_C1_CHECKS_PASS";
    const string FailLine = "M4_C1_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/C1 Contract Checks")]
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

        Check(rows, ref pass, ref fail, "cold-sku-count", "3",
            Enum.GetValues(typeof(ColdSku)).Length.ToString(CultureInfo.InvariantCulture),
            Enum.GetValues(typeof(ColdSku)).Length == IntroduceAndFridgeContract.ColdSkuCount);

        Ingredient ham, chocolate, cream;
        Check(rows, ref pass, ref fail, "cold-sku-ham", "Ham",
            IntroduceAndFridgeContract.TryIngredientOf(ColdSku.Ham, out ham) ? ham.ToString() : "false",
            IntroduceAndFridgeContract.TryIngredientOf(ColdSku.Ham, out ham) && ham == Ingredient.Ham);
        Check(rows, ref pass, ref fail, "cold-sku-chocolate", "Chocolate",
            IntroduceAndFridgeContract.TryIngredientOf(ColdSku.Chocolate, out chocolate) ? chocolate.ToString() : "false",
            IntroduceAndFridgeContract.TryIngredientOf(ColdSku.Chocolate, out chocolate) && chocolate == Ingredient.Chocolate);
        Check(rows, ref pass, ref fail, "cold-sku-cream", "Cream",
            IntroduceAndFridgeContract.TryIngredientOf(ColdSku.Cream, out cream) ? cream.ToString() : "false",
            IntroduceAndFridgeContract.TryIngredientOf(ColdSku.Cream, out cream) && cream == Ingredient.Cream);

        Check(rows, ref pass, ref fail, "cold-capacity", IntroduceAndFridgeContract.ColdCapacityPerItem.ToString(CultureInfo.InvariantCulture),
            IntroduceAndFridgeContract.ColdCapacityPerItem.ToString(CultureInfo.InvariantCulture),
            IntroduceAndFridgeContract.ColdCapacityPerItem == 20);

        Check(rows, ref pass, ref fail, "submit-at-cap", "true",
            IntroduceAndFridgeContract.CanSubmit(19, 1, 0).ToString().ToLowerInvariant(),
            IntroduceAndFridgeContract.CanSubmit(19, 1, 0));
        Check(rows, ref pass, ref fail, "submit-over-cap", "false",
            IntroduceAndFridgeContract.CanSubmit(20, 1, 0).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.CanSubmit(20, 1, 0));
        Check(rows, ref pass, ref fail, "submit-reserved-over-cap", "false",
            IntroduceAndFridgeContract.CanSubmit(19, 1, 1).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.CanSubmit(19, 1, 1));
        Check(rows, ref pass, ref fail, "submit-nonpositive-packs", "false",
            IntroduceAndFridgeContract.CanSubmit(0, 0, 0).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.CanSubmit(0, 0, 0));

        Check(rows, ref pass, ref fail, "putback-at-cap", "true",
            IntroduceAndFridgeContract.CanPutBack(19, 0, true).ToString().ToLowerInvariant(),
            IntroduceAndFridgeContract.CanPutBack(19, 0, true));
        Check(rows, ref pass, ref fail, "putback-reserved-over-cap", "false",
            IntroduceAndFridgeContract.CanPutBack(19, 1, true).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.CanPutBack(19, 1, true));
        Check(rows, ref pass, ref fail, "putback-wrong-kind", "false",
            IntroduceAndFridgeContract.CanPutBack(9, 0, false).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.CanPutBack(9, 0, false));

        Check(rows, ref pass, ref fail, "transition-idle-loaded", "true",
            IntroduceAndFridgeContract.CanTransition(MagicFridgePhase.Idle, MagicFridgePhase.Loaded).ToString().ToLowerInvariant(),
            IntroduceAndFridgeContract.CanTransition(MagicFridgePhase.Idle, MagicFridgePhase.Loaded));
        Check(rows, ref pass, ref fail, "transition-working-done", "true",
            IntroduceAndFridgeContract.CanTransition(MagicFridgePhase.Working, MagicFridgePhase.Done).ToString().ToLowerInvariant(),
            IntroduceAndFridgeContract.CanTransition(MagicFridgePhase.Working, MagicFridgePhase.Done));
        Check(rows, ref pass, ref fail, "transition-loaded-idle", "false",
            IntroduceAndFridgeContract.CanTransition(MagicFridgePhase.Loaded, MagicFridgePhase.Idle).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.CanTransition(MagicFridgePhase.Loaded, MagicFridgePhase.Idle));

        Check(rows, ref pass, ref fail, "move-at-threshold", "true",
            IntroduceAndFridgeContract.MoveDone(0.5f, 15f).ToString().ToLowerInvariant(),
            IntroduceAndFridgeContract.MoveDone(0.5f, 15f));
        Check(rows, ref pass, ref fail, "move-under-distance", "false",
            IntroduceAndFridgeContract.MoveDone(0.49f, 15f).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.MoveDone(0.49f, 15f));
        Check(rows, ref pass, ref fail, "move-nan", "false",
            IntroduceAndFridgeContract.MoveDone(float.NaN, 15f).ToString().ToLowerInvariant(),
            !IntroduceAndFridgeContract.MoveDone(float.NaN, 15f));

        Check(rows, ref pass, ref fail, "preopen-stage-count", "5",
            Enum.GetValues(typeof(PreOpenStage)).Length.ToString(CultureInfo.InvariantCulture),
            Enum.GetValues(typeof(PreOpenStage)).Length == 5);
        Check(rows, ref pass, ref fail, "practice-step-count", "5",
            Enum.GetValues(typeof(PracticeStep)).Length.ToString(CultureInfo.InvariantCulture),
            Enum.GetValues(typeof(PracticeStep)).Length == 5);

        DayRuntime day = default(DayRuntime);
        Check(rows, ref pass, ref fail, "day-runtime-default-closed", "false|false|false",
            day.dayOpen + "|" + day.openedOnce + "|" + day.nextDayApplied,
            !day.dayOpen && !day.openedOnce && !day.nextDayApplied);

        var fridge = new MagicFridgeState { phase = MagicFridgePhase.Done, progress = 1.5f };
        fridge.Reset();
        Check(rows, ref pass, ref fail, "magic-fridge-reset", "Idle|0",
            fridge.phase + "|" + fridge.progress.ToString("0.###", CultureInfo.InvariantCulture),
            fridge.phase == MagicFridgePhase.Idle && fridge.progress == 0f);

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
        text.AppendLine("criterion=contract-only; full M2/M3 suites not run by C1");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-c1-checks.txt"), text.ToString(), new UTF8Encoding(false));

        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-c1-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal))
                return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-C1");
    }
}
