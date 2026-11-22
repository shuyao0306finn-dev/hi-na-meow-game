using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-F2：检查神奇冰箱的松键保留、空碗/错误原因、日结清空与空间语义；不跑全量。</summary>
public static class M4F2Checks
{
    const string PassLine = "M4_F2_CHECKS_PASS";
    const string FailLine = "M4_F2_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/F2 Magic Fridge Day Checks")]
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
        string why;

        Check(rows, ref pass, ref fail, "warehouse-freezer", "true",
            KitchenModel.IsColdStorageEntry(Spot.HamShelf).ToString().ToLowerInvariant(),
            KitchenModel.IsColdStorageEntry(Spot.HamShelf));
        Check(rows, ref pass, ref fail, "kitchen-fridge-not-freezer", "false|false|true|true",
            KitchenModel.IsColdStorageEntry(Spot.StrawberryShelf) + "|" + KitchenModel.IsColdStorageEntry(Spot.CreamShelf)
                + "|" + KitchenModel.IsKitchenFridge(Spot.StrawberryShelf) + "|" + KitchenModel.IsKitchenFridge(Spot.CreamShelf),
            !KitchenModel.IsColdStorageEntry(Spot.StrawberryShelf) && !KitchenModel.IsColdStorageEntry(Spot.CreamShelf)
                && KitchenModel.IsKitchenFridge(Spot.StrawberryShelf) && KitchenModel.IsKitchenFridge(Spot.CreamShelf));

        var m = new KitchenModel(new PrototypeConfig(), null, true);
        m.commerce.TryUnlock(Ingredient.Strawberry, out why);
        m.coldStock[Ingredient.Strawberry] = 1;
        m.commerce.TryTakeCold(SupplySku.Strawberry, out why);
        m.Press(Spot.StrawberryShelf);
        m.Work(Spot.StrawberryShelf, 1f);
        float half = m.magicFridge.Progress01(m.config.processingSeconds);
        Check(rows, ref pass, ref fail, "release-keeps-progress", "Working|0.5",
            m.magicFridge.phase + "|" + half.ToString("0.###", CultureInfo.InvariantCulture),
            m.magicFridge.phase == MagicFridgePhase.Working && Math.Abs(half - 0.5f) < 0.0001f);
        Check(rows, ref pass, ref fail, "working-hint", "contains 按住 F",
            m.Hint(Spot.StrawberryShelf), m.Hint(Spot.StrawberryShelf).Contains("按住 F"));
        bool noBowlTake = m.Press(Spot.StrawberryShelf);
        Check(rows, ref pass, ref fail, "no-bowl-take-rejected", "false|Working",
            noBowlTake + "|" + m.magicFridge.phase,
            !noBowlTake && m.magicFridge.phase == MagicFridgePhase.Working);

        m.Work(Spot.CreamShelf, 1f);
        Check(rows, ref pass, ref fail, "resume-via-other-layer", "Done",
            m.magicFridge.phase.ToString(), m.magicFridge.phase == MagicFridgePhase.Done);
        bool doneNoBowl = m.Press(Spot.StrawberryShelf);
        Check(rows, ref pass, ref fail, "done-no-bowl-rejected", "false|Done",
            doneNoBowl + "|" + m.magicFridge.phase,
            !doneNoBowl && m.magicFridge.phase == MagicFridgePhase.Done);
        Check(rows, ref pass, ref fail, "done-no-bowl-hint", "contains 空小碗",
            m.Hint(Spot.StrawberryShelf), m.Hint(Spot.StrawberryShelf).Contains("空小碗"));

        m.held = new Item(Kind.Bowl);
        string takeHint = m.Hint(Spot.CreamShelf);
        bool takeJam = m.Press(Spot.CreamShelf);
        Check(rows, ref pass, ref fail, "take-jam-and-no-double-stock", "true|StrawberryJar|Idle|0",
            takeJam + "|" + (m.held == null ? "none" : m.held.kind.ToString()) + "|" + m.magicFridge.phase
                + "|" + m.ColdStockOf(Ingredient.Strawberry),
            takeJam && m.held != null && m.held.kind == Kind.StrawberryJar
                && m.magicFridge.phase == MagicFridgePhase.Idle && m.ColdStockOf(Ingredient.Strawberry) == 0);
        Check(rows, ref pass, ref fail, "take-hint", "contains 接一份草莓酱",
            takeHint, takeHint.Contains("接一份草莓酱"));

        var state = new MagicFridgeState();
        state.TryInsert(new Item(Kind.Strawberry), out why);
        state.Work(2f, 2f);
        state.ResetDay();
        Check(rows, ref pass, ref fail, "reset-day-clears", "Idle|0",
            state.phase + "|" + state.progress.ToString("0.###", CultureInfo.InvariantCulture),
            state.phase == MagicFridgePhase.Idle && state.progress == 0f);

        var reset = new KitchenModel(new PrototypeConfig(), null, true);
        reset.magicFridge.TryInsert(new Item(Kind.Strawberry), out why);
        reset.Reset();
        Check(rows, ref pass, ref fail, "model-reset-clears-fridge", "Idle",
            reset.magicFridge.phase.ToString(), reset.magicFridge.phase == MagicFridgePhase.Idle);

        var wrong = new MagicFridgeState();
        bool wrongInsert = wrong.TryInsert(new Item(Kind.Ham), out why);
        Check(rows, ref pass, ref fail, "wrong-item-rejected", "false|Idle",
            wrongInsert + "|" + wrong.phase, !wrongInsert && wrong.phase == MagicFridgePhase.Idle);

        WriteEvidence(rows, pass, fail);
        Debug.Log((fail == 0 ? PassLine : FailLine) + " " + pass + "/" + fail);
        return fail;
    }

    static void Check(List<string> rows, ref int pass, ref int fail, string name, string expected, string actual, bool ok)
    {
        if (ok) pass++; else fail++;
        rows.Add(name + "," + Csv(expected) + "," + Csv(actual) + "," + (ok ? "PASS" : "FAIL"));
    }

    static string Csv(string value) { return value == null ? "" : "\"" + value.Replace("\"", "\"\"") + "\""; }

    static void WriteEvidence(List<string> rows, int pass, int fail)
    {
        string dir = EvidenceDirectory();
        Directory.CreateDirectory(dir);
        var text = new StringBuilder();
        text.AppendLine(fail == 0 ? PassLine : FailLine);
        text.AppendLine("pass=" + pass + " fail=" + fail);
        text.AppendLine("criterion=magic-fridge-day-only; full M2/M3 suites not run by F2");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-f2-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-f2-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-F2");
    }
}
