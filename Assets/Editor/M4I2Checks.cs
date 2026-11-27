using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M4-I2：只检查订货/收箱/库存路由与冷柜容量原子性；不跑 M2/M3 全量，不启动 Play Mode。
/// 运行：Unity.exe -batchmode -quit -projectPath <项目> -executeMethod M4I2Checks.Run -evidence-dir <工程外目录>
/// </summary>
public static class M4I2Checks
{
    const string PassLine = "M4_I2_CHECKS_PASS";
    const string FailLine = "M4_I2_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/I2 Supply Routing Checks")]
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

        var m = new KitchenModel(new PrototypeConfig(), null, true);
        var c = m.commerce;

        Check(rows, ref pass, ref fail, "cold-stock-read-zero", "0",
            c.StockOf(SupplySku.Ham).ToString(CultureInfo.InvariantCulture), c.StockOf(SupplySku.Ham) == 0);
        m.coldStock[Ingredient.Ham] = 8;
        Check(rows, ref pass, ref fail, "cold-stock-routes", "8",
            c.StockOf(SupplySku.Ham).ToString(CultureInfo.InvariantCulture), c.StockOf(SupplySku.Ham) == 8);
        Check(rows, ref pass, ref fail, "cold-stock-does-not-write-shelf", "0",
            m.shelfStock[Ingredient.Ham].ToString(CultureInfo.InvariantCulture), m.shelfStock[Ingredient.Ham] == 0);
        Check(rows, ref pass, ref fail, "ingredient-stock-routes", "8",
            c.StockOfIngredient(Ingredient.Ham).ToString(CultureInfo.InvariantCulture), c.StockOfIngredient(Ingredient.Ham) == 8);

        m.shelfStock[Ingredient.Potato] = 5;
        Check(rows, ref pass, ref fail, "ambient-stock-routes", "5",
            c.StockOf(SupplySku.Potato).ToString(CultureInfo.InvariantCulture), c.StockOf(SupplySku.Potato) == 5);
        m.flourStock = 8;
        Check(rows, ref pass, ref fail, "flour-stock-routes", "8",
            c.StockOf(SupplySku.Flour).ToString(CultureInfo.InvariantCulture), c.StockOf(SupplySku.Flour) == 8);

        SupplySku sku;
        Check(rows, ref pass, ref fail, "try-sku-ham", "Ham",
            CommerceState.TrySkuOf(Ingredient.Ham, out sku) ? sku.ToString() : "false",
            CommerceState.TrySkuOf(Ingredient.Ham, out sku) && sku == SupplySku.Ham);
        Check(rows, ref pass, ref fail, "try-sku-potato", "Potato",
            CommerceState.TrySkuOf(Ingredient.Potato, out sku) ? sku.ToString() : "false",
            CommerceState.TrySkuOf(Ingredient.Potato, out sku) && sku == SupplySku.Potato);

        string why;
        bool unlocked = c.TryUnlock(Ingredient.Ham, out why);
        Check(rows, ref pass, ref fail, "unlock-ham-free", "true",
            unlocked.ToString().ToLowerInvariant(), unlocked);

        m.coldStock[Ingredient.Ham] = 19;
        bool canOne = c.CanSubmit(new[] { new CartLine(SupplySku.Ham, 1) }, out why);
        Check(rows, ref pass, ref fail, "submit-at-cap", "true", canOne.ToString().ToLowerInvariant(), canOne);
        m.coldStock[Ingredient.Ham] = 20;
        bool canOver = c.CanSubmit(new[] { new CartLine(SupplySku.Ham, 1) }, out why);
        Check(rows, ref pass, ref fail, "submit-over-cap", "false", canOver.ToString().ToLowerInvariant(), !canOver);
        m.coldStock[Ingredient.Ham] = 8;
        bool submit = c.TrySubmitOrder(new[] { new CartLine(SupplySku.Ham, 1) }, out why);
        Check(rows, ref pass, ref fail, "submit-creates-box", "true", submit.ToString().ToLowerInvariant(), submit);
        Check(rows, ref pass, ref fail, "reserved-after-submit", "1",
            m.ColdReservedOf(Ingredient.Ham).ToString(CultureInfo.InvariantCulture), m.ColdReservedOf(Ingredient.Ham) == 1);
        bool submitAgain = c.CanSubmit(new[] { new CartLine(SupplySku.Ham, 1) }, out why);
        Check(rows, ref pass, ref fail, "submit-blocked-by-box", "false", submitAgain.ToString().ToLowerInvariant(), !submitAgain);

        bool receive = c.TryReceiveBox(out why);
        Check(rows, ref pass, ref fail, "receive-at-cap", "true|9|false",
            receive + "|" + m.ColdStockOf(Ingredient.Ham) + "|" + c.BoxWaiting,
            receive && m.ColdStockOf(Ingredient.Ham) == 9 && !c.BoxWaiting);

        var over = new KitchenModel(new PrototypeConfig(), null, true);
        var oc = over.commerce;
        oc.TryUnlock(Ingredient.Ham, out why);
        over.coldStock[Ingredient.Ham] = 4;
        bool created = oc.TrySubmitOrder(new[] { new CartLine(SupplySku.Ham, 2) }, out why);
        int balanceBefore = over.balance;
        over.coldStock[Ingredient.Ham] = 19;
        bool blocked = oc.TryReceiveBox(out why);
        Check(rows, ref pass, ref fail, "receive-over-cap-zero-change", "false|19|true|" + balanceBefore,
            blocked + "|" + over.ColdStockOf(Ingredient.Ham) + "|" + oc.BoxWaiting + "|" + over.balance,
            created && !blocked && over.ColdStockOf(Ingredient.Ham) == 19 && oc.BoxWaiting && over.balance == balanceBefore);

        var take = new KitchenModel(new PrototypeConfig(), null, true);
        var tc = take.commerce;
        tc.TryUnlock(Ingredient.Ham, out why);
        take.coldStock[Ingredient.Ham] = 1;
        bool took = tc.TryTakeStock(SupplySku.Ham, out why);
        Check(rows, ref pass, ref fail, "take-cold-decrements", "true|0|Ham",
            took + "|" + take.ColdStockOf(Ingredient.Ham) + "|" + (take.held == null ? "none" : take.held.kind.ToString()),
            took && take.ColdStockOf(Ingredient.Ham) == 0 && take.held != null && take.held.kind == Kind.Ham);

        var legacy = new KitchenModel();
        legacy.shelfStock[Ingredient.Ham] = 3;
        Check(rows, ref pass, ref fail, "legacy-stock-unchanged", "3",
            legacy.commerce.StockOf(SupplySku.Ham).ToString(CultureInfo.InvariantCulture),
            legacy.commerce.StockOf(SupplySku.Ham) == 3);
        Check(rows, ref pass, ref fail, "legacy-cold-empty", "0",
            legacy.coldStock.Count.ToString(CultureInfo.InvariantCulture), legacy.coldStock.Count == 0);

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
        text.AppendLine("criterion=routing-only; full M2/M3 suites not run by I2");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-i2-checks.txt"), text.ToString(), new UTF8Encoding(false));

        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-i2-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal))
                return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-I2");
    }
}
