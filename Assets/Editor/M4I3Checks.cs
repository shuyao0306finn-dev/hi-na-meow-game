using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M4-I3：只检查冷柜取放命令、空手/空碗、同种未加工、预留容量与失败零修改。
/// 不接 UI，不跑 M2/M3 全量，不启动 Play Mode。
/// </summary>
public static class M4I3Checks
{
    const string PassLine = "M4_I3_CHECKS_PASS";
    const string FailLine = "M4_I3_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/I3 Cold Take/Putback Checks")]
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
        m.coldStock[Ingredient.Ham] = 1;
        int balance0 = m.balance;
        bool takeHam = c.TryTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "take-ham", "true|0|Ham|true|" + balance0,
            takeHam + "|" + m.ColdStockOf(Ingredient.Ham) + "|" + (m.held == null ? "none" : m.held.kind.ToString()) + "|" + (m.held != null && m.held.coldRaw) + "|" + m.balance,
            takeHam && m.ColdStockOf(Ingredient.Ham) == 0 && m.held != null && m.held.kind == Kind.Ham && m.held.coldRaw && m.balance == balance0);
        bool putHam = c.TryPutBackCold(m.held, out why);
        Check(rows, ref pass, ref fail, "putback-ham", "true|1|none|true",
            putHam + "|" + m.ColdStockOf(Ingredient.Ham) + "|" + (m.held == null ? "none" : "held") + "|" + c.events.Contains("putback:Ham:left=1"),
            putHam && m.ColdStockOf(Ingredient.Ham) == 1 && m.held == null && c.events.Contains("putback:Ham:left=1"));

        var cream = new KitchenModel(new PrototypeConfig(), null, true);
        var cc = cream.commerce;
        cc.TryUnlock(Ingredient.Cream, out why);
        cream.coldStock[Ingredient.Cream] = 1;
        cream.held = new Item(Kind.SmallBowl, true);
        bool takeCream = cc.TryTakeCold(SupplySku.Cream, out why);
        Check(rows, ref pass, ref fail, "take-cream-bowl", "true|0|CreamBottle|true|true",
            takeCream + "|" + cream.ColdStockOf(Ingredient.Cream) + "|" + (cream.held == null ? "none" : cream.held.kind.ToString()) + "|" + (cream.held != null && cream.held.sharedBowl) + "|" + (cream.held != null && cream.held.coldRaw),
            takeCream && cream.ColdStockOf(Ingredient.Cream) == 0 && cream.held != null && cream.held.kind == Kind.CreamBottle && cream.held.sharedBowl && cream.held.coldRaw);
        bool putCream = cc.TryPutBackCold(cream.held, out why);
        Check(rows, ref pass, ref fail, "putback-cream-keeps-bowl", "true|1|SmallBowl|true|false",
            putCream + "|" + cream.ColdStockOf(Ingredient.Cream) + "|" + (cream.held == null ? "none" : cream.held.kind.ToString()) + "|" + (cream.held != null && cream.held.sharedBowl) + "|" + (cream.held != null && cream.held.coldRaw),
            putCream && cream.ColdStockOf(Ingredient.Cream) == 1 && cream.held != null && cream.held.kind == Kind.SmallBowl && cream.held.sharedBowl && !cream.held.coldRaw);

        var noBowl = new KitchenModel(new PrototypeConfig(), null, true);
        noBowl.commerce.TryUnlock(Ingredient.Cream, out why);
        noBowl.coldStock[Ingredient.Cream] = 1;
        noBowl.held = null;
        bool noBowlTake = noBowl.commerce.TryTakeCold(SupplySku.Cream, out why);
        Check(rows, ref pass, ref fail, "cream-needs-bowl", "false|1|true",
            noBowlTake + "|" + noBowl.ColdStockOf(Ingredient.Cream) + "|" + (noBowl.held == null),
            !noBowlTake && noBowl.ColdStockOf(Ingredient.Cream) == 1 && noBowl.held == null);

        var wrongBowl = new KitchenModel(new PrototypeConfig(), null, true);
        wrongBowl.commerce.TryUnlock(Ingredient.Cream, out why);
        wrongBowl.coldStock[Ingredient.Cream] = 1;
        wrongBowl.held = new Item(Kind.Bowl);
        bool wrongBowlTake = wrongBowl.commerce.TryTakeCold(SupplySku.Cream, out why);
        Check(rows, ref pass, ref fail, "cream-rejects-plain-bowl", "false|1",
            wrongBowlTake + "|" + wrongBowl.ColdStockOf(Ingredient.Cream),
            !wrongBowlTake && wrongBowl.ColdStockOf(Ingredient.Cream) == 1);

        var fullHands = new KitchenModel(new PrototypeConfig(), null, true);
        fullHands.commerce.TryUnlock(Ingredient.Ham, out why);
        fullHands.coldStock[Ingredient.Ham] = 1;
        fullHands.held = new Item(Kind.Ham);
        bool fullHandsTake = fullHands.commerce.TryTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "ham-needs-empty-hands", "false|1",
            fullHandsTake + "|" + fullHands.ColdStockOf(Ingredient.Ham),
            !fullHandsTake && fullHands.ColdStockOf(Ingredient.Ham) == 1);

        var locked = new KitchenModel(new PrototypeConfig(), null, true);
        locked.coldStock[Ingredient.Ham] = 1;
        bool lockedTake = locked.commerce.TryTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "locked-rejected", "false|1",
            lockedTake + "|" + locked.ColdStockOf(Ingredient.Ham),
            !lockedTake && locked.ColdStockOf(Ingredient.Ham) == 1);

        bool nonColdTake = m.commerce.TryTakeCold(SupplySku.Potato, out why);
        Check(rows, ref pass, ref fail, "noncold-rejected", "false",
            nonColdTake.ToString().ToLowerInvariant(), !nonColdTake);

        var wrongItem = new KitchenModel(new PrototypeConfig(), null, true);
        wrongItem.commerce.TryUnlock(Ingredient.Ham, out why);
        wrongItem.coldStock[Ingredient.Ham] = 1;
        wrongItem.held = new Item(Kind.ChoppedHam) { coldRaw = true };
        bool wrongItemPut = wrongItem.commerce.TryPutBackCold(wrongItem.held, out why);
        Check(rows, ref pass, ref fail, "processed-rejected", "false|1",
            wrongItemPut + "|" + wrongItem.ColdStockOf(Ingredient.Ham),
            !wrongItemPut && wrongItem.ColdStockOf(Ingredient.Ham) == 1);

        var noProvenance = new KitchenModel(new PrototypeConfig(), null, true);
        noProvenance.commerce.TryUnlock(Ingredient.Ham, out why);
        noProvenance.coldStock[Ingredient.Ham] = 1;
        noProvenance.held = new Item(Kind.Ham) { coldRaw = false };
        bool noProvPut = noProvenance.commerce.TryPutBackCold(noProvenance.held, out why);
        Check(rows, ref pass, ref fail, "no-provenance-rejected", "false|1",
            noProvPut + "|" + noProvenance.ColdStockOf(Ingredient.Ham),
            !noProvPut && noProvenance.ColdStockOf(Ingredient.Ham) == 1);

        var strawberry = new KitchenModel(new PrototypeConfig(), null, true);
        strawberry.commerce.TryUnlock(Ingredient.Strawberry, out why);
        strawberry.coldStock[Ingredient.Strawberry] = 1;
        bool takeStrawberry = strawberry.commerce.TryTakeCold(SupplySku.Strawberry, out why);
        bool putStrawberry = takeStrawberry && strawberry.commerce.TryPutBackCold(strawberry.held, out why);
        Check(rows, ref pass, ref fail, "strawberry-roundtrip", "true|true|1|none",
            takeStrawberry + "|" + putStrawberry + "|" + strawberry.ColdStockOf(Ingredient.Strawberry) + "|" + (strawberry.held == null ? "none" : "held"),
            takeStrawberry && putStrawberry && strawberry.ColdStockOf(Ingredient.Strawberry) == 1 && strawberry.held == null);

        var full = new KitchenModel(new PrototypeConfig(), null, true);
        full.commerce.TryUnlock(Ingredient.Ham, out why);
        full.coldStock[Ingredient.Ham] = 10;
        full.held = new Item(Kind.Ham) { coldRaw = true };
        int eventsBefore = full.commerce.events.Count;
        bool fullPut = full.commerce.TryPutBackCold(full.held, out why);
        Check(rows, ref pass, ref fail, "capacity-full-rejected-zero-change", "false|10|true|" + eventsBefore,
            fullPut + "|" + full.ColdStockOf(Ingredient.Ham) + "|" + (full.held != null) + "|" + full.commerce.events.Count,
            !fullPut && full.ColdStockOf(Ingredient.Ham) == 10 && full.held != null && full.commerce.events.Count == eventsBefore);

        var reserved = new KitchenModel(new PrototypeConfig(), null, true);
        reserved.commerce.TryUnlock(Ingredient.Ham, out why);
        reserved.coldStock[Ingredient.Ham] = 4;
        bool boxMade = reserved.commerce.TrySubmitOrder(new[] { new CartLine(SupplySku.Ham, 1) }, out why);
        reserved.coldStock[Ingredient.Ham] = 8;
        reserved.held = new Item(Kind.Ham) { coldRaw = true };
        bool reservedPut = reserved.commerce.TryPutBackCold(reserved.held, out why);
        Check(rows, ref pass, ref fail, "reserved-capacity-rejected", "true|false|8|2",
            boxMade + "|" + reservedPut + "|" + reserved.ColdStockOf(Ingredient.Ham) + "|" + reserved.ColdReservedOf(Ingredient.Ham),
            boxMade && !reservedPut && reserved.ColdStockOf(Ingredient.Ham) == 8 && reserved.ColdReservedOf(Ingredient.Ham) == 2);

        var legacy = new KitchenModel();
        bool legacyTake = legacy.commerce.TryTakeCold(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "legacy-rejected", "false|0",
            legacyTake + "|" + legacy.coldStock.Count,
            !legacyTake && legacy.coldStock.Count == 0);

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
        text.AppendLine("criterion=take-putback-only; full M2/M3 suites not run by I3");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-i3-checks.txt"), text.ToString(), new UTF8Encoding(false));

        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-i3-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal))
                return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-I3");
    }
}
