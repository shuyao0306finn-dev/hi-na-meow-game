using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-S2：只检查按钮门禁的只读性与拒绝原因，不启动 Play Mode。</summary>
public static class M4S2Checks
{
    const string PassLine = "M4_S2_CHECKS_PASS";
    const string FailLine = "M4_S2_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/S2 Cold Button Gate Checks")]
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

        var m = new KitchenModel(new PrototypeConfig(), null, true);
        var c = m.commerce;
        c.TryUnlock(Ingredient.Ham, out why);
        c.TryUnlock(Ingredient.Cream, out why);

        Check(rows, ref pass, ref fail, "cold-entry-ham", "true",
            KitchenModel.IsColdStorageEntry(Spot.HamShelf).ToString().ToLowerInvariant(), KitchenModel.IsColdStorageEntry(Spot.HamShelf));
        Check(rows, ref pass, ref fail, "cold-entry-strawberry-false", "false",
            KitchenModel.IsColdStorageEntry(Spot.StrawberryShelf).ToString().ToLowerInvariant(), !KitchenModel.IsColdStorageEntry(Spot.StrawberryShelf));
        Check(rows, ref pass, ref fail, "cold-entry-cream-false", "false",
            KitchenModel.IsColdStorageEntry(Spot.CreamShelf).ToString().ToLowerInvariant(), !KitchenModel.IsColdStorageEntry(Spot.CreamShelf));
        Check(rows, ref pass, ref fail, "kitchen-fridge-strawberry", "true",
            KitchenModel.IsKitchenFridge(Spot.StrawberryShelf).ToString().ToLowerInvariant(), KitchenModel.IsKitchenFridge(Spot.StrawberryShelf));
        Check(rows, ref pass, ref fail, "kitchen-fridge-cream", "true",
            KitchenModel.IsKitchenFridge(Spot.CreamShelf).ToString().ToLowerInvariant(), KitchenModel.IsKitchenFridge(Spot.CreamShelf));
        Check(rows, ref pass, ref fail, "cold-entry-potato-false", "false",
            KitchenModel.IsColdStorageEntry(Spot.PotatoShelf).ToString().ToLowerInvariant(), !KitchenModel.IsColdStorageEntry(Spot.PotatoShelf));
        Check(rows, ref pass, ref fail, "kitchen-hint-strawberry", "contains 先拿一颗整颗草莓",
            m.Hint(Spot.StrawberryShelf), m.Hint(Spot.StrawberryShelf).Contains("先拿一颗整颗草莓"));
        Check(rows, ref pass, ref fail, "kitchen-hint-cream", "contains 先拿一颗整颗草莓",
            m.Hint(Spot.CreamShelf), m.Hint(Spot.CreamShelf).Contains("先拿一颗整颗草莓"));

        bool emptyTake = c.CanTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "can-take-empty-stock", "false", emptyTake.ToString().ToLowerInvariant(), !emptyTake);

        m.coldStock[Ingredient.Ham] = 1;
        int events0 = c.events.Count;
        bool hamTake = c.CanTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "can-take-ham", "true|0|1|1",
            hamTake + "|" + events0 + "|" + c.events.Count + "|" + m.ColdStockOf(Ingredient.Ham),
            hamTake && c.events.Count == events0 && m.ColdStockOf(Ingredient.Ham) == 1);

        m.held = new Item(Kind.Ham);
        bool fullHand = c.CanTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "can-take-full-hands", "false", fullHand.ToString().ToLowerInvariant(), !fullHand);
        m.held = null;

        m.coldStock[Ingredient.Cream] = 1;
        bool creamNoBowl = c.CanTakeCold(SupplySku.Cream, out why);
        Check(rows, ref pass, ref fail, "can-take-cream-no-bowl", "false", creamNoBowl.ToString().ToLowerInvariant(), !creamNoBowl);
        m.held = new Item(Kind.SmallBowl, true);
        bool creamBowl = c.CanTakeCold(SupplySku.Cream, out why);
        Check(rows, ref pass, ref fail, "can-take-cream-bowl", "true", creamBowl.ToString().ToLowerInvariant(), creamBowl);
        m.held = null;

        m.held = new Item(Kind.Ham) { coldRaw = true };
        int events1 = c.events.Count;
        bool hamPut = c.CanPutBackCold(m.held, out why);
        Check(rows, ref pass, ref fail, "can-put-ham", "true|1|" + events1,
            hamPut + "|" + m.ColdStockOf(Ingredient.Ham) + "|" + c.events.Count,
            hamPut && m.ColdStockOf(Ingredient.Ham) == 1 && c.events.Count == events1);

        m.held = new Item(Kind.ChoppedHam) { coldRaw = true };
        bool processed = c.CanPutBackCold(m.held, out why);
        Check(rows, ref pass, ref fail, "can-put-processed", "false", processed.ToString().ToLowerInvariant(), !processed);

        m.held = new Item(Kind.Ham) { coldRaw = false };
        bool noSource = c.CanPutBackCold(m.held, out why);
        Check(rows, ref pass, ref fail, "can-put-no-source", "false", noSource.ToString().ToLowerInvariant(), !noSource);

        m.coldStock[Ingredient.Ham] = 20;
        m.held = new Item(Kind.Ham) { coldRaw = true };
        bool full = c.CanPutBackCold(m.held, out why);
        Check(rows, ref pass, ref fail, "can-put-full", "false", full.ToString().ToLowerInvariant(), !full);

        var reserved = new KitchenModel(new PrototypeConfig(), null, true);
        reserved.commerce.TryUnlock(Ingredient.Ham, out why);
        reserved.coldStock[Ingredient.Ham] = 4;
        reserved.commerce.TrySubmitOrder(new[] { new CartLine(SupplySku.Ham, 1) }, out why);
        reserved.coldStock[Ingredient.Ham] = 19;
        reserved.held = new Item(Kind.Ham) { coldRaw = true };
        bool reservedPut = reserved.commerce.CanPutBackCold(reserved.held, out why);
        Check(rows, ref pass, ref fail, "can-put-reserved", "false", reservedPut.ToString().ToLowerInvariant(), !reservedPut);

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
        text.AppendLine("criterion=button-gates-only; full M2/M3 suites not run by S2");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-s2-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-s2-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-S2");
    }
}
