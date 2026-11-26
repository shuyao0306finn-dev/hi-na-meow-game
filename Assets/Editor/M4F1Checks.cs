using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-F1：检查整颗草莓、MagicFridgeState 四态与厨房冰箱接线；不启动 Play Mode。</summary>
public static class M4F1Checks
{
    const string PassLine = "M4_F1_CHECKS_PASS";
    const string FailLine = "M4_F1_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/F1 Magic Fridge Checks")]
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

        IngredientDef def = Ingredients.Of(Ingredient.Strawberry);
        Check(rows, ref pass, ref fail, "strawberry-raw-kind", "Strawberry",
            def.rawKind.ToString(), def.rawKind == Kind.Strawberry);
        Check(rows, ref pass, ref fail, "strawberry-ready-kind", "StrawberryJar",
            def.readyKind.ToString(), def.readyKind == Kind.StrawberryJar);
        Check(rows, ref pass, ref fail, "strawberry-all-kinds", "Strawberry|StrawberryJar",
            string.Join("|", def.AllKinds), def.AllKinds.Length == 2
                && Array.IndexOf(def.AllKinds, Kind.Strawberry) >= 0
                && Array.IndexOf(def.AllKinds, Kind.StrawberryJar) >= 0);
        Ingredient raw, jam;
        bool hasRaw = Ingredients.TryFromKind(Kind.Strawberry, out raw);
        bool hasJam = Ingredients.TryFromKind(Kind.StrawberryJar, out jam);
        Check(rows, ref pass, ref fail, "strawberry-kind-map", "Strawberry|Strawberry",
            raw + "|" + jam, hasRaw && hasJam && raw == Ingredient.Strawberry && jam == Ingredient.Strawberry);
        Check(rows, ref pass, ref fail, "strawberry-name", "整颗草莓",
            new Item(Kind.Strawberry).Name, new Item(Kind.Strawberry).Name == "整颗草莓");

        var fridge = new MagicFridgeState();
        bool wrong = fridge.TryInsert(new Item(Kind.Ham), out why);
        Check(rows, ref pass, ref fail, "magic-reject-wrong", "false|Idle",
            wrong + "|" + fridge.phase, !wrong && fridge.phase == MagicFridgePhase.Idle);
        bool insert = fridge.TryInsert(new Item(Kind.Strawberry), out why);
        Check(rows, ref pass, ref fail, "magic-insert", "true|Loaded",
            insert + "|" + fridge.phase, insert && fridge.phase == MagicFridgePhase.Loaded);
        bool insertAgain = fridge.TryInsert(new Item(Kind.Strawberry), out why);
        Check(rows, ref pass, ref fail, "magic-no-double-insert", "false|Loaded",
            insertAgain + "|" + fridge.phase, !insertAgain && fridge.phase == MagicFridgePhase.Loaded);
        fridge.Work(1f, 2f);
        Check(rows, ref pass, ref fail, "magic-half-progress", "Working|0.5",
            fridge.phase + "|" + fridge.Progress01(2f).ToString("0.###", CultureInfo.InvariantCulture),
            fridge.phase == MagicFridgePhase.Working && Math.Abs(fridge.Progress01(2f) - 0.5f) < 0.0001f);
        fridge.Work(1f, 2f);
        Check(rows, ref pass, ref fail, "magic-done", "Done|1",
            fridge.phase + "|" + fridge.Progress01(2f).ToString("0.###", CultureInfo.InvariantCulture),
            fridge.phase == MagicFridgePhase.Done && fridge.Progress01(2f) == 1f);
        Item jamItem;
        bool take = fridge.TryTake(out jamItem, out why);
        Check(rows, ref pass, ref fail, "magic-take", "true|StrawberryJar|Idle",
            take + "|" + (jamItem == null ? "none" : jamItem.kind.ToString()) + "|" + fridge.phase,
            take && jamItem != null && jamItem.kind == Kind.StrawberryJar && fridge.phase == MagicFridgePhase.Idle);

        var m = new KitchenModel(new PrototypeConfig(), null, true);
        m.commerce.TryUnlock(Ingredient.Strawberry, out why);
        m.coldStock[Ingredient.Strawberry] = 1;
        bool coldTake = m.commerce.TryTakeCold(SupplySku.Strawberry, out why);
        Check(rows, ref pass, ref fail, "cold-take-whole-strawberry", "true|Strawberry|0",
            coldTake + "|" + (m.held == null ? "none" : m.held.kind.ToString()) + "|" + m.ColdStockOf(Ingredient.Strawberry),
            coldTake && m.held != null && m.held.kind == Kind.Strawberry && m.ColdStockOf(Ingredient.Strawberry) == 0);

        bool inserted = m.Press(Spot.StrawberryShelf);
        Check(rows, ref pass, ref fail, "model-insert", "true|Loaded|none",
            inserted + "|" + m.magicFridge.phase + "|" + (m.held == null ? "none" : m.held.kind.ToString()),
            inserted && m.magicFridge.phase == MagicFridgePhase.Loaded && m.held == null);
        Check(rows, ref pass, ref fail, "model-both-layers-hold", "true|true",
            m.CanHold(Spot.StrawberryShelf) + "|" + m.CanHold(Spot.CreamShelf),
            m.CanHold(Spot.StrawberryShelf) && m.CanHold(Spot.CreamShelf));

        m.Work(Spot.StrawberryShelf, 1f);
        m.Work(Spot.CreamShelf, 1f);
        Check(rows, ref pass, ref fail, "model-done-via-both-layers", "Done",
            m.magicFridge.phase.ToString(), m.magicFridge.phase == MagicFridgePhase.Done);
        string noBowlHint = m.Hint(Spot.StrawberryShelf);
        Check(rows, ref pass, ref fail, "model-needs-bowl-hint", "contains 空小碗",
            noBowlHint, noBowlHint.Contains("空小碗"));
        m.held = new Item(Kind.Bowl);
        string bowlHint = m.Hint(Spot.CreamShelf);
        Check(rows, ref pass, ref fail, "model-take-hint", "contains 接一份草莓酱",
            bowlHint, bowlHint.Contains("接一份草莓酱"));
        bool tookJam = m.Press(Spot.CreamShelf);
        Check(rows, ref pass, ref fail, "model-take-jam", "true|StrawberryJar|Idle|0",
            tookJam + "|" + (m.held == null ? "none" : m.held.kind.ToString()) + "|" + m.magicFridge.phase + "|" + m.ColdStockOf(Ingredient.Strawberry),
            tookJam && m.held != null && m.held.kind == Kind.StrawberryJar
                && m.magicFridge.phase == MagicFridgePhase.Idle && m.ColdStockOf(Ingredient.Strawberry) == 0);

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
        text.AppendLine("criterion=fridge-only; full M2/M3 suites not run by F1");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-f1-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-f1-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-F1");
    }
}
