using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>M4-T4：检查教程叠层目录、气泡、输入矩阵与 UI 关闭重算的纯合同，不启动 Play Mode。</summary>
public static class M4T4Checks
{
    const string PassLine = "M4_T4_CHECKS_PASS";
    const string FailLine = "M4_T4_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/T4 Tutorial Overlay Checks")]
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

        int found = 0;
        foreach (string id in TutorialState.AllIds)
            if (TutorialPresentationCatalog.Find(id) != null) found++;
        Check(rows, ref pass, ref fail, "catalog-covers-c2", "17",
            found.ToString(CultureInfo.InvariantCulture), found == 17);

        int supplyCards = 0;
        for (int i = 1; i <= 6; i++)
            if (TutorialPresentationCatalog.Find("TXT-SUP-0" + i) != null) supplyCards++;
        Check(rows, ref pass, ref fail, "catalog-supply-six", "6",
            supplyCards.ToString(CultureInfo.InvariantCulture), supplyCards == 6);
        Check(rows, ref pass, ref fail, "catalog-id-count", "23",
            TutorialPresentationCatalog.Ids.Count.ToString(CultureInfo.InvariantCulture),
            TutorialPresentationCatalog.Ids.Count == 23);

        TutorialCardInfo tut07 = TutorialPresentationCatalog.Find("TUT-07");
        Check(rows, ref pass, ref fail, "tut07-card", "把这一盘交给客人吧！|出餐口交付点",
            (tut07 == null ? "" : tut07.title + "|" + tut07.target),
            tut07 != null && tut07.title == "把这一盘交给客人吧！" && tut07.target == "出餐口交付点");

        Check(rows, ref pass, ref fail, "business-input-matrix", "true|false|true|false",
            TutorialInputRules.SpaceAdvancesBusinessBubble(false) + "|" +
            TutorialInputRules.SpaceAdvancesBusinessBubble(true) + "|" +
            TutorialInputRules.SceneActionAllowedInBusiness(false) + "|" +
            TutorialInputRules.SceneActionAllowedInBusiness(true),
            TutorialInputRules.SpaceAdvancesBusinessBubble(false)
                && !TutorialInputRules.SpaceAdvancesBusinessBubble(true)
                && TutorialInputRules.SceneActionAllowedInBusiness(false)
                && !TutorialInputRules.SceneActionAllowedInBusiness(true));

        var bubbles = new TutorialBubbleState();
        bubbles.Set("TUT-07", "第一句／第二句");
        bool firstAdvance = bubbles.Advance();
        string second = bubbles.CurrentText;
        bool secondAdvance = bubbles.Advance();
        Check(rows, ref pass, ref fail, "bubble-single-advance", "2|true|第二句|false",
            bubbles.Count + "|" + firstAdvance + "|" + second + "|" + secondAdvance,
            bubbles.Count == 2 && firstAdvance && second == "第二句" && !secondAdvance);

        bubbles.Set("TUT-09", "新的提示");
        Check(rows, ref pass, ref fail, "bubble-change-resets", "TUT-09|1|0",
            bubbles.SourceId + "|" + bubbles.Count + "|" + bubbles.Index,
            bubbles.SourceId == "TUT-09" && bubbles.Count == 1 && bubbles.Index == 0);

        var business = new BusinessTutorialState();
        business.Reset();
        Check(rows, ref pass, ref fail, "business-reset", "false|None|false",
            business.Active + "|" + business.supply.Step + "|" + business.AdvanceBubble(),
            !business.Active && business.supply.Step == SupplyGuideStep.None && !business.AdvanceBubble());

        var supply = new SupplyGuideState();
        var model = new KitchenModel(new PrototypeConfig(), null, true);
        model.book.index = 1;
        var tablet = new TabletState();
        supply.Tick(model, tablet);
        Check(rows, ref pass, ref fail, "supply-tick-reads-tablet", "OpenUnlocks|TXT-SUP-01",
            supply.Step + "|" + supply.Id,
            supply.Step == SupplyGuideStep.OpenUnlocks && supply.Id == "TXT-SUP-01");
        tablet.OpenApp(TabletApp.Unlocks);
        supply.Tick(model, tablet);
        Check(rows, ref pass, ref fail, "supply-ui-close-recompute", "ConfirmUnlocks|TXT-SUP-03",
            supply.Step + "|" + supply.Id,
            supply.Step == SupplyGuideStep.ConfirmUnlocks && supply.Id == "TXT-SUP-03");

        bool cardUi = false;
        var canvasGo = new GameObject("M4T4 Canvas Probe", typeof(Canvas), typeof(CanvasScaler));
        var viewGo = new GameObject("M4T4 Tutorial View Probe", typeof(RectTransform));
        viewGo.transform.SetParent(canvasGo.transform, false);
        var view = viewGo.AddComponent<FirstDayTutorialView>();
        view.Bind(null, canvasGo.GetComponent<Canvas>(), canvasGo.GetComponent<CanvasScaler>());
        var state = new BusinessTutorialState();
        state.bubbles.Set("TUT-07", "第一句／第二句");
        PropertyInfo cardProperty = typeof(BusinessTutorialState).GetProperty("Card");
        if (cardProperty != null) cardProperty.SetValue(state, TutorialPresentationCatalog.Find("TUT-07"));
        MethodInfo showBusiness = typeof(FirstDayTutorialView).GetMethod("ShowBusinessCard", BindingFlags.Instance | BindingFlags.NonPublic);
        if (showBusiness != null) showBusiness.Invoke(view, new object[] { state });
        Transform practice = viewGo.transform.Find("PracticeOverlay");
        Transform target = viewGo.transform.Find("PracticeOverlay/TopTask/Target");
        Transform skip = viewGo.transform.Find("PracticeOverlay/BottomDialogue/Skip");
        Text targetLabel = target == null ? null : target.GetComponent<Text>();
        cardUi = practice != null && practice.gameObject.activeSelf && targetLabel != null
            && targetLabel.text.Contains("出餐口交付点") && skip != null && !skip.gameObject.activeSelf;
        UnityEngine.Object.DestroyImmediate(canvasGo);
        Check(rows, ref pass, ref fail, "business-card-ui", "true|contains 出餐口交付点|skip hidden",
            cardUi + "|" + (targetLabel == null ? "" : targetLabel.text) + "|" + (skip == null ? "missing" : skip.gameObject.activeSelf),
            cardUi);

        var progress = new FirstDayDirector();
        progress.Begin();
        string beforePractice = progress.ProgressLabel;
        progress.TryConfirmNames("小明", "小馆", out _);
        progress.ObserveMovement(0.5f, 15f);
        string duringPractice = progress.ProgressLabel;
        Check(rows, ref pass, ref fail, "progress-only-practice-contract", "|1 / 3",
            beforePractice + "|" + duringPractice,
            beforePractice == string.Empty && duringPractice == "1 / 3");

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
        text.AppendLine("criterion=T4-overlay-catalog-bubbles-input-recompute; no Play Mode, full M2/M3 suites not run by T4");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t4-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t4-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-T4");
    }
}