using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>M4-D1：只检查开店前阶段、等待冻结、交付门禁与日运行事实，不启动 Play Mode。</summary>
public static class M4D1Checks
{
    const string PassLine = "M4_D1_CHECKS_PASS";
    const string FailLine = "M4_D1_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/D1 PreOpen Checks")]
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

        Check(rows, ref pass, ref fail, "day-phase-count", "7",
            Enum.GetValues(typeof(DayPhase)).Length.ToString(CultureInfo.InvariantCulture),
            Enum.GetValues(typeof(DayPhase)).Length == 7);
        Check(rows, ref pass, ref fail, "preopen-between-select-and-playing",
            "SelectCat|PreOpen|Playing",
            (int)DayPhase.SelectCat + "|" + (int)DayPhase.PreOpen + "|" + (int)DayPhase.Playing,
            (int)DayPhase.SelectCat + 1 == (int)DayPhase.PreOpen
                && (int)DayPhase.PreOpen + 1 == (int)DayPhase.Playing);

        DayRuntime defaults = default(DayRuntime);
        Check(rows, ref pass, ref fail, "day-runtime-default-closed", "0|false|false|false",
            defaults.dayIndex + "|" + defaults.dayOpen + "|" + defaults.openedOnce + "|" + defaults.nextDayApplied,
            defaults.dayIndex == 0 && !defaults.dayOpen && !defaults.openedOnce && !defaults.nextDayApplied);

        var economy = new KitchenModel(new PrototypeConfig(), null, true);
        economy.BeginPreOpenDay();
        Check(rows, ref pass, ref fail, "economy-confirm-selectcat", "SelectCat",
            DayFlowState.EvaluatePhase(economy, false, economy.DayOpen).ToString(),
            DayFlowState.EvaluatePhase(economy, false, economy.DayOpen) == DayPhase.SelectCat);
        Check(rows, ref pass, ref fail, "economy-confirm-preopen", "PreOpen",
            DayFlowState.EvaluatePhase(economy, true, economy.DayOpen).ToString(),
            DayFlowState.EvaluatePhase(economy, true, economy.DayOpen) == DayPhase.PreOpen);
        Check(rows, ref pass, ref fail, "economy-open-playing", "Playing",
            DayFlowState.EvaluatePhase(economy, true, true).ToString(),
            DayFlowState.EvaluatePhase(economy, true, true) == DayPhase.Playing);

        var legacy = new KitchenModel(new PrototypeConfig(), null, false);
        legacy.Tick(7f, false);
        Check(rows, ref pass, ref fail, "legacy-has-no-preopen", "Playing|7",
            DayFlowState.EvaluatePhase(legacy, true, false) + "|" + legacy.waitingTime.ToString("0.###", CultureInfo.InvariantCulture),
            DayFlowState.EvaluatePhase(legacy, true, false) == DayPhase.Playing
                && Math.Abs(legacy.waitingTime - 7f) < 0.0001f);

        var m = new KitchenModel(new PrototypeConfig(), null, true);
        m.BeginPreOpenDay();
        m.pan = new Item(Kind.OpenCake);
        m.bakeTime = 0f;
        m.Tick(8f, false);
        Check(rows, ref pass, ref fail, "preopen-waiting-frozen", "0",
            m.waitingTime.ToString("0.###", CultureInfo.InvariantCulture),
            m.waitingTime == 0f);
        Check(rows, ref pass, ref fail, "preopen-baking-still-advances", "8",
            m.bakeTime.ToString("0.###", CultureInfo.InvariantCulture),
            Math.Abs(m.bakeTime - 8f) < 0.0001f);

        Check(rows, ref pass, ref fail, "preopen-still-closed-before-delivery", "false|true|false",
            m.DayOpen + "|" + m.EconomyEnabled + "|" + m.DayOpenedOnce,
            !m.DayOpen && m.EconomyEnabled && !m.DayOpenedOnce);
        int balance = m.balance;
        int money = m.moneyOnTable;
        int orderIndex = m.book.index;
        bool rejected = m.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "preopen-delivery-rejected", "false|0|0|0|contains 还没开门营业",
            rejected + "|" + (m.balance - balance) + "|" + (m.moneyOnTable - money) + "|" + (m.book.index - orderIndex)
                + "|" + (m.message == null ? "null" : m.message),
            !rejected && m.balance == balance && m.moneyOnTable == money && m.book.index == orderIndex
                && m.message != null && m.message.Contains("还没开门营业"));

        bool firstOpen = m.TryOpenDay();
        bool secondOpen = m.TryOpenDay();
        Check(rows, ref pass, ref fail, "door-opens-once", "true|false|true|true",
            firstOpen + "|" + secondOpen + "|" + m.DayOpen + "|" + m.DayOpenedOnce,
            firstOpen && !secondOpen && m.DayOpen && m.DayOpenedOnce);

        m.Tick(5f, false);
        Check(rows, ref pass, ref fail, "open-waiting-advances", "5",
            m.waitingTime.ToString("0.###", CultureInfo.InvariantCulture),
            Math.Abs(m.waitingTime - 5f) < 0.0001f);

        bool openDelivery = m.Press(Spot.Delivery);
        Check(rows, ref pass, ref fail, "open-delivery-not-preopen-rejected", "false|no 先开门",
            openDelivery + "|" + (m.message == null ? "" : m.message),
            !openDelivery && (m.message == null || !m.message.Contains("先开门")));

        m.Reset();
        Check(rows, ref pass, ref fail, "model-reset-closes-day", "false|false|0|1",
            m.DayOpen + "|" + m.DayOpenedOnce + "|" + m.waitingTime.ToString("0.###", CultureInfo.InvariantCulture)
                + "|" + m.dayRuntime.dayIndex,
            !m.DayOpen && !m.DayOpenedOnce && m.waitingTime == 0f && m.dayRuntime.dayIndex == 1);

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
        text.AppendLine("criterion=preopen-only; full M2/M3 suites not run by D1");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-d1-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-d1-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-D1");
    }
}
