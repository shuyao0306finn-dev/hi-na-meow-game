using System;
using System.Globalization;
using System.IO;
using System.Collections.Generic;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M4-I1：只检查冷柜库存字段、容量、正式货架收窄；不跑 M2/M3 全量，不启动 Play Mode。
/// 运行：Unity.exe -batchmode -quit -projectPath <项目> -executeMethod M4I1Checks.Run -evidence-dir <工程外目录>
/// </summary>
public static class M4I1Checks
{
    const string PassLine = "M4_I1_CHECKS_PASS";
    const string FailLine = "M4_I1_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/I1 Cold Stock Checks")]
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

        var formal = new KitchenModel(new PrototypeConfig(), null, true);
        var legacy = new KitchenModel();

        Check(rows, ref pass, ref fail, "formal-cold-key-count", "3",
            formal.coldStock.Count.ToString(CultureInfo.InvariantCulture), formal.coldStock.Count == 3);
        Check(rows, ref pass, ref fail, "formal-cold-ham-zero", "0",
            formal.ColdStockOf(Ingredient.Ham).ToString(CultureInfo.InvariantCulture), formal.ColdStockOf(Ingredient.Ham) == 0);
        Check(rows, ref pass, ref fail, "formal-cold-strawberry-zero", "0",
            formal.ColdStockOf(Ingredient.Strawberry).ToString(CultureInfo.InvariantCulture), formal.ColdStockOf(Ingredient.Strawberry) == 0);
        Check(rows, ref pass, ref fail, "formal-cold-cream-zero", "0",
            formal.ColdStockOf(Ingredient.Cream).ToString(CultureInfo.InvariantCulture), formal.ColdStockOf(Ingredient.Cream) == 0);
        Check(rows, ref pass, ref fail, "cold-capacity", "10",
            KitchenModel.ColdCapacityPerItem.ToString(CultureInfo.InvariantCulture), KitchenModel.ColdCapacityPerItem == 10);

        formal.coldStock[Ingredient.Ham] = 10;
        Check(rows, ref pass, ref fail, "cold-stock-set-10", "10",
            formal.ColdStockOf(Ingredient.Ham).ToString(CultureInfo.InvariantCulture), formal.ColdStockOf(Ingredient.Ham) == 10);
        Check(rows, ref pass, ref fail, "cold-stock-noncold-zero", "0",
            formal.ColdStockOf(Ingredient.Potato).ToString(CultureInfo.InvariantCulture), formal.ColdStockOf(Ingredient.Potato) == 0);
        Check(rows, ref pass, ref fail, "legacy-cold-empty", "0",
            legacy.coldStock.Count.ToString(CultureInfo.InvariantCulture), legacy.coldStock.Count == 0);
        Check(rows, ref pass, ref fail, "legacy-cold-read-zero", "0",
            legacy.ColdStockOf(Ingredient.Strawberry).ToString(CultureInfo.InvariantCulture), legacy.ColdStockOf(Ingredient.Strawberry) == 0);

        Check(rows, ref pass, ref fail, "formal-shelf-ham-removed", "false",
            Ingredients.TryFromFormalShelf(Spot.HamShelf, out _).ToString().ToLowerInvariant(),
            !Ingredients.TryFromFormalShelf(Spot.HamShelf, out _));
        Check(rows, ref pass, ref fail, "formal-shelf-strawberry-removed", "false",
            Ingredients.TryFromFormalShelf(Spot.StrawberryShelf, out _).ToString().ToLowerInvariant(),
            !Ingredients.TryFromFormalShelf(Spot.StrawberryShelf, out _));
        Check(rows, ref pass, ref fail, "formal-shelf-cream-removed", "false",
            Ingredients.TryFromFormalShelf(Spot.CreamShelf, out _).ToString().ToLowerInvariant(),
            !Ingredients.TryFromFormalShelf(Spot.CreamShelf, out _));
        Check(rows, ref pass, ref fail, "formal-shelf-potato-present", "true",
            Ingredients.TryFromFormalShelf(Spot.PotatoShelf, out _).ToString().ToLowerInvariant(),
            Ingredients.TryFromFormalShelf(Spot.PotatoShelf, out _));
        Check(rows, ref pass, ref fail, "formal-shelf-floss-present", "true",
            Ingredients.TryFromFormalShelf(Spot.FlossShelf, out _).ToString().ToLowerInvariant(),
            Ingredients.TryFromFormalShelf(Spot.FlossShelf, out _));
        Check(rows, ref pass, ref fail, "formal-shelf-chocolate-present", "true",
            Ingredients.TryFromFormalShelf(Spot.ChocolateShelf, out _).ToString().ToLowerInvariant(),
            Ingredients.TryFromFormalShelf(Spot.ChocolateShelf, out _));
        Check(rows, ref pass, ref fail, "formal-shelf-count", "3",
            Ingredients.FormalShelfSpots.Length.ToString(CultureInfo.InvariantCulture), Ingredients.FormalShelfSpots.Length == 3);
        Check(rows, ref pass, ref fail, "legacy-shelf-count", "3",
            Ingredients.ShelfSpots.Length.ToString(CultureInfo.InvariantCulture), Ingredients.ShelfSpots.Length == 3);

        Spot spot;
        Check(rows, ref pass, ref fail, "formal-shelf-of-ham-false", "false",
            Ingredients.FormalShelfOf(Ingredient.Ham, out spot).ToString().ToLowerInvariant(),
            !Ingredients.FormalShelfOf(Ingredient.Ham, out spot));
        Check(rows, ref pass, ref fail, "formal-shelf-of-potato-true", "PotatoShelf",
            Ingredients.FormalShelfOf(Ingredient.Potato, out spot) ? spot.ToString() : "false",
            Ingredients.FormalShelfOf(Ingredient.Potato, out spot) && spot == Spot.PotatoShelf);

        Check(rows, ref pass, ref fail, "cold-reserved-no-box", "0",
            formal.ColdReservedOf(Ingredient.Ham).ToString(CultureInfo.InvariantCulture), formal.ColdReservedOf(Ingredient.Ham) == 0);
        Check(rows, ref pass, ref fail, "cold-reserved-noncold", "0",
            formal.ColdReservedOf(Ingredient.Potato).ToString(CultureInfo.InvariantCulture), formal.ColdReservedOf(Ingredient.Potato) == 0);
        Check(rows, ref pass, ref fail, "shelf-stock-ham-compat-zero", "0",
            formal.shelfStock[Ingredient.Ham].ToString(CultureInfo.InvariantCulture), formal.shelfStock[Ingredient.Ham] == 0);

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
        text.AppendLine("criterion=stock-only; formal shelf narrowed; full M2/M3 suites not run by I1");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-i1-checks.txt"), text.ToString(), new UTF8Encoding(false));

        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-i1-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal))
                return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-I1");
    }
}
