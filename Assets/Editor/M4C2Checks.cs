using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M4-C2：只检查教程 ID/文本/优先级合同，不接 HUD，不写模型，不跑 M2/M3 全量。
/// 运行：Unity.exe -batchmode -quit -projectPath <项目> -executeMethod M4C2Checks.Run -evidence-dir <工程外目录>
/// </summary>
public static class M4C2Checks
{
    const string PassLine = "M4_C2_CHECKS_PASS";
    const string FailLine = "M4_C2_CHECKS_FAIL";

    static readonly string[] ExpectedTutorialIds = {
        "TUT-01", "TUT-02", "TUT-03", "TUT-04", "TUT-05",
        "TUT-07A", "TUT-05B", "TUT-06", "TUT-07", "TUT-08", "TUT-09",
    };

    static readonly string[] ExpectedChapterIds = {
        "TUT-00A", "TUT-00B", "TUT-00C", "TUT-00D", "TUT-COLD-01", "TUT-COLD-02",
    };

    static readonly string[] ExpectedChapterPriority = {
        "TUT-00D", "TUT-00C", "TUT-00B", "TUT-00A", "TUT-COLD-02", "TUT-COLD-01",
    };

    [MenuItem("MeowKitchen/M4/C2 Tutorial Contract Checks")]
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

        Check(rows, ref pass, ref fail, "tutorial-id-count", "11",
            TutorialState.TutorialIdCount.ToString(CultureInfo.InvariantCulture),
            TutorialState.TutorialIdCount == 11);
        Check(rows, ref pass, ref fail, "chapter-id-count", "6",
            TutorialState.ChapterIdCount.ToString(CultureInfo.InvariantCulture),
            TutorialState.ChapterIdCount == 6);
        Check(rows, ref pass, ref fail, "all-id-count", "17",
            TutorialState.AllIdCount.ToString(CultureInfo.InvariantCulture),
            TutorialState.AllIdCount == 17);

        Check(rows, ref pass, ref fail, "tutorial-array-length", "11",
            TutorialState.TutorialIds.Length.ToString(CultureInfo.InvariantCulture),
            TutorialState.TutorialIds.Length == 11);
        Check(rows, ref pass, ref fail, "chapter-array-length", "6",
            TutorialState.ChapterIds.Length.ToString(CultureInfo.InvariantCulture),
            TutorialState.ChapterIds.Length == 6);
        Check(rows, ref pass, ref fail, "definitions-length", "11",
            TutorialState.Definitions.Length.ToString(CultureInfo.InvariantCulture),
            TutorialState.Definitions.Length == 11);
        Check(rows, ref pass, ref fail, "chapter-definitions-length", "6",
            TutorialState.ChapterDefinitions.Length.ToString(CultureInfo.InvariantCulture),
            TutorialState.ChapterDefinitions.Length == 6);

        Check(rows, ref pass, ref fail, "tutorial-id-order", Join(ExpectedTutorialIds),
            Join(TutorialState.TutorialIds), SameOrder(ExpectedTutorialIds, TutorialState.TutorialIds));
        Check(rows, ref pass, ref fail, "chapter-id-order", Join(ExpectedChapterIds),
            Join(TutorialState.ChapterIds), SameOrder(ExpectedChapterIds, TutorialState.ChapterIds));

        Check(rows, ref pass, ref fail, "definitions-match-tutorial-ids", "true",
            DefinitionsMatch(TutorialState.Definitions, TutorialState.TutorialIds).ToString().ToLowerInvariant(),
            DefinitionsMatch(TutorialState.Definitions, TutorialState.TutorialIds));
        Check(rows, ref pass, ref fail, "chapter-definitions-match-ids", "true",
            DefinitionsMatch(TutorialState.ChapterDefinitions, TutorialState.ChapterIds).ToString().ToLowerInvariant(),
            DefinitionsMatch(TutorialState.ChapterDefinitions, TutorialState.ChapterIds));

        var all = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < TutorialState.TutorialIds.Length; i++) all.Add(TutorialState.TutorialIds[i]);
        for (int i = 0; i < TutorialState.ChapterIds.Length; i++) all.Add(TutorialState.ChapterIds[i]);
        Check(rows, ref pass, ref fail, "all-ids-unique", "17",
            all.Count.ToString(CultureInfo.InvariantCulture), all.Count == 17);

        var allIds = TutorialState.AllIds;
        Check(rows, ref pass, ref fail, "all-ids-snapshot-count", "17",
            allIds.Count.ToString(CultureInfo.InvariantCulture), allIds.Count == 17);

        int found = 0;
        foreach (string id in allIds)
            if (TutorialState.DefinitionOf(id) != null) found++;
        Check(rows, ref pass, ref fail, "definition-lookup-all", "17",
            found.ToString(CultureInfo.InvariantCulture), found == 17);

        int complete = 0;
        foreach (string id in allIds)
        {
            TutorialHintDef def = TutorialState.DefinitionOf(id);
            if (def != null && !string.IsNullOrEmpty(def.id)
                && !string.IsNullOrEmpty(def.trigger)
                && !string.IsNullOrEmpty(def.completion)
                && !string.IsNullOrEmpty(def.textTemplate)) complete++;
        }
        Check(rows, ref pass, ref fail, "definitions-complete", "17",
            complete.ToString(CultureInfo.InvariantCulture), complete == 17);

        Check(rows, ref pass, ref fail, "supply-id", TutorialState.SupplyHintId,
            TutorialState.SupplyDefinition.id,
            TutorialState.SupplyDefinition.id == TutorialState.SupplyHintId && TutorialState.SupplyDefinition.supply);

        IReadOnlyList<string> priority = TutorialState.PriorityIds;
        Check(rows, ref pass, ref fail, "priority-count", "18",
            priority.Count.ToString(CultureInfo.InvariantCulture), priority.Count == 18);
        var prioritySet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < priority.Count; i++) prioritySet.Add(priority[i]);
        bool containsAll = prioritySet.Count == 18;
        foreach (string id in allIds) if (!prioritySet.Contains(id)) containsAll = false;
        if (!prioritySet.Contains(TutorialState.SupplyHintId)) containsAll = false;
        Check(rows, ref pass, ref fail, "priority-covers-all", "true",
            containsAll.ToString().ToLowerInvariant(), containsAll);

        bool chapterFirst = true;
        for (int i = 0; i < ExpectedChapterPriority.Length; i++)
            if (!string.Equals(priority[i], ExpectedChapterPriority[i], StringComparison.Ordinal)) chapterFirst = false;
        Check(rows, ref pass, ref fail, "priority-chapter-first", Join(ExpectedChapterPriority),
            JoinRange(priority, 0, ExpectedChapterPriority.Length), chapterFirst);

        Check(rows, ref pass, ref fail, "tut-01-text-unchanged", "拿起面糊大碗，去货架取面粉。",
            TutorialState.DefinitionOf("TUT-01").textTemplate,
            string.Equals(TutorialState.DefinitionOf("TUT-01").textTemplate, "拿起面糊大碗，去货架取面粉。", StringComparison.Ordinal));

        Check(rows, ref pass, ref fail, "tut-00d-text", "走到店门，对准门按 F 开门营业。",
            TutorialState.DefinitionOf("TUT-00D").textTemplate,
            string.Equals(TutorialState.DefinitionOf("TUT-00D").textTemplate, "走到店门，对准门按 F 开门营业。", StringComparison.Ordinal));

        Check(rows, ref pass, ref fail, "tut-cold-02-text", "contains 按住 F 两秒",
            TutorialState.DefinitionOf("TUT-COLD-02").textTemplate,
            TutorialState.DefinitionOf("TUT-COLD-02").textTemplate.Contains("按住 F 两秒"));

        int noPlaceholder = 0;
        foreach (string id in allIds)
        {
            string text = TutorialState.DefinitionOf(id).Text(null);
            if (!text.Contains("{") && !text.Contains("}")) noPlaceholder++;
        }
        Check(rows, ref pass, ref fail, "text-placeholders-resolved", "17",
            noPlaceholder.ToString(CultureInfo.InvariantCulture), noPlaceholder == 17);

        WriteEvidence(rows, pass, fail);
        Debug.Log((fail == 0 ? PassLine : FailLine) + " " + pass + "/" + fail);
        return fail;
    }

    static bool DefinitionsMatch(TutorialHintDef[] defs, string[] ids)
    {
        if (defs == null || ids == null || defs.Length != ids.Length) return false;
        for (int i = 0; i < ids.Length; i++)
            if (defs[i] == null || !string.Equals(defs[i].id, ids[i], StringComparison.Ordinal)) return false;
        return true;
    }

    static bool SameOrder(string[] a, string[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
        return true;
    }

    static string Join(string[] values) { return string.Join("|", values); }

    static string JoinRange(IReadOnlyList<string> values, int start, int count)
    {
        if (values == null || start < 0 || count <= 0 || start + count > values.Count) return "";
        var parts = new string[count];
        for (int i = 0; i < count; i++) parts[i] = values[start + i];
        return string.Join("|", parts);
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
        text.AppendLine("criterion=contract-only; runtime integration is covered by T1/T2/T3/T4");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-c2-checks.txt"), text.ToString(), new UTF8Encoding(false));

        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-c2-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal))
                return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-C2");
    }
}
