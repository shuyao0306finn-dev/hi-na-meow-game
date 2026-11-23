using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-Q2：幂等/暂停恢复与本地证据索引；不启动 Play Mode。</summary>
public static class M4Q2Checks
{
    const string PassLine = "M4_Q2_CHECKS_PASS";
    const string FailLine = "M4_Q2_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/Q2 Idempotence and Evidence Checks")]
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

        var door = new KitchenModel(new PrototypeConfig(), null, true);
        door.BeginPreOpenDay();
        int doorHits = 0;
        for (int i = 0; i < 20; i++) if (door.TryOpenDay()) doorHits++;
        Check(rows, ref pass, ref fail, "idempotent-door", "1|true",
            doorHits + "|" + door.DayOpenedOnce,
            doorHits == 1 && door.DayOpenedOnce);

        var cold = new KitchenModel(new PrototypeConfig(), null, true);
        cold.commerce.TryUnlock(Ingredient.Strawberry, out _);
        cold.coldStock[Ingredient.Strawberry] = 1;
        int takeHits = 0;
        for (int i = 0; i < 20; i++) if (cold.commerce.TryTakeCold(Ingredient.Strawberry, out _)) takeHits++;
        int putHits = 0;
        for (int i = 0; i < 20; i++) if (cold.commerce.TryPutBackCold(cold.held, out _)) putHits++;
        Check(rows, ref pass, ref fail, "idempotent-cold-take-putback", "1|1|1|0",
            takeHits + "|" + putHits + "|" + cold.ColdStockOf(Ingredient.Strawberry) + "|" + (cold.held == null ? 0 : 1),
            takeHits == 1 && putHits == 1 && cold.ColdStockOf(Ingredient.Strawberry) == 1 && cold.held == null);

        var supply = new KitchenModel(new PrototypeConfig(), null, true);
        supply.book.index = 1;
        Ingredient[] unlock = { Ingredient.Ham, Ingredient.Floss, Ingredient.Strawberry, Ingredient.Chocolate, Ingredient.Cream };
        for (int i = 0; i < unlock.Length; i++) supply.commerce.TryUnlock(unlock[i], out _);
        var cart = new List<CartLine>
        {
            new CartLine(SupplySku.Ham, 1), new CartLine(SupplySku.Floss, 1),
            new CartLine(SupplySku.Strawberry, 1), new CartLine(SupplySku.Chocolate, 1),
            new CartLine(SupplySku.Cream, 1),
        };
        int submitHits = 0;
        for (int i = 0; i < 20; i++) if (supply.commerce.TrySubmitOrder(cart, out _)) submitHits++;
        int receiveHits = 0;
        for (int i = 0; i < 20; i++) if (supply.commerce.TryReceiveBox(out _)) receiveHits++;
        Check(rows, ref pass, ref fail, "idempotent-submit-receive", "1|1|100|0",
            submitHits + "|" + receiveHits + "|" + supply.TodayPurchases + "|" + (supply.commerce.BoxWaiting ? 1 : 0),
            submitHits == 1 && receiveHits == 1 && supply.TodayPurchases == 100 && !supply.commerce.BoxWaiting);

        var skipModel = new KitchenModel(new PrototypeConfig(), null, true);
        var skip = new FirstDayDirector();
        skip.Begin();
        skip.TryConfirmNames("小明", "小馆", out _);
        skip.ObserveMovement(0.5f, 15f);
        int skipHits = 0;
        for (int i = 0; i < 20; i++) if (skip.RequestSkipPractice()) skipHits++;
        Check(rows, ref pass, ref fail, "idempotent-skip", "1|true|true",
            skipHits + "|" + skip.PracticeClosed + "|" + skip.PracticeSkipped,
            skipHits == 1 && skip.PracticeClosed && skip.PracticeSkipped);

        var next = new KitchenModel(new PrototypeConfig(), null, true, true);
        next.book.index = 3;
        next.dayRuntime.dayOpen = true;
        next.dayRuntime.nextDayApplied = true;
        int nextHits = 0;
        for (int i = 0; i < 20; i++) if (next.BeginNextDay()) nextHits++;
        Check(rows, ref pass, ref fail, "idempotent-next-day", "1|2|0",
            nextHits + "|" + next.dayRuntime.dayIndex + "|" + next.book.index,
            nextHits == 1 && next.dayRuntime.dayIndex == 2 && next.book.index == 0);

        Check(rows, ref pass, ref fail, "pause-no-catchup", "0|60",
            PauseGate.BusinessDelta(60f, true).ToString("0.###", CultureInfo.InvariantCulture) + "|"
                + PauseGate.BusinessDelta(60f, new PauseInputs { started = true, focused = true }).ToString("0.###", CultureInfo.InvariantCulture),
            PauseGate.BusinessDelta(60f, true) == 0f && PauseGate.BusinessDelta(60f, new PauseInputs { started = true, focused = true }) == 60f);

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
        text.AppendLine("criterion=Q2-idempotence-pause-evidence; no Play Mode, full M2/M3 suites not run by Q2");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-q2-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-q2-checks.csv"), csv.ToString(), new UTF8Encoding(false));

        var index = new StringBuilder();
        index.AppendLine("criterion,evidence,exists,note");
        AddIndex(index, "V0", dir, "prototype/m2/opening smoke are in M4-T3T4-prototype, M4-T3T4-m2, M4-T3T4-opening");
        AddIndex(index, "V1-V4", Path.Combine(Path.GetDirectoryName(dir), "M4-I1"), "I1/I2/I3/F1/F2 evidence directories; rerun individually if needed");
        AddIndex(index, "V5", Path.Combine(Path.GetDirectoryName(dir), "M4-D1"), "D1 preopen checks");
        AddIndex(index, "V6-V7", Path.Combine(Path.GetDirectoryName(dir), "M4-T1"), "T1 opening/input; T2 practice is M4-T2");
        AddIndex(index, "V8", Path.Combine(Path.GetDirectoryName(dir), "M4-Q1"), "Q1 two-plate checks");
        AddIndex(index, "V9", Path.Combine(Path.GetDirectoryName(dir), "M4-D3"), "D3 next-day checks; T3 ledger is M4-T3");
        AddIndex(index, "V10", dir, "this Q2 idempotence and pause recovery check");
        AddIndex(index, "V11", dir, "local evidence index; no screenshots or builds added to repository");
        File.WriteAllText(Path.Combine(dir, "evidence-index.csv"), index.ToString(), new UTF8Encoding(false));
    }

    static void AddIndex(StringBuilder index, string criterion, string path, string note)
    {
        index.AppendLine(Csv(criterion) + "," + Csv(path) + "," + (File.Exists(path) || Directory.Exists(path) ? "true" : "false") + "," + Csv(note));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-Q2");
    }
}