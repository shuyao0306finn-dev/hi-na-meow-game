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

/// <summary>
/// M4-T1：只检查开场对白、命名合同、输入矩阵与占位符，不启动 Play Mode。
/// 运行：Unity.exe -batchmode -quit -projectPath <项目> -executeMethod M4T1Checks.Run -evidence-dir <工程外目录>
/// </summary>
public static class M4T1Checks
{
    const string PassLine = "M4_T1_CHECKS_PASS";
    const string FailLine = "M4_T1_CHECKS_FAIL";

    [MenuItem("MeowKitchen/M4/T1 Opening and Names Checks")]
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

        var d = new FirstDayDirector();
        Check(rows, ref pass, ref fail, "default-boss", FirstDayDirector.DefaultBossName,
            FirstDayDirector.DefaultBossName, FirstDayDirector.DefaultBossName == "新老板");
        d.Begin();
        Check(rows, ref pass, ref fail, "begin-stage", "OpeningDialogue|true|true",
            d.Stage + "|" + d.ModalOpen + "|" + d.BossName,
            d.Stage == PreOpenStage.OpeningDialogue && d.ModalOpen && d.BossName == "新老板");
        Check(rows, ref pass, ref fail, "open01-two-bubbles", "TXT-OPEN-01|2|1",
            d.CurrentDialogueId + "|" + d.CurrentDialogueBubbleCount + "|" + d.CurrentDialogueBubbleNumber,
            d.CurrentDialogueId == "TXT-OPEN-01" && d.CurrentDialogueBubbleCount == 2 && d.CurrentDialogueBubbleNumber == 1);

        d.AdvanceDialogue();
        Check(rows, ref pass, ref fail, "bubble-advance-one", "TXT-OPEN-01|2|2",
            d.CurrentDialogueId + "|" + d.CurrentDialogueBubbleCount + "|" + d.CurrentDialogueBubbleNumber,
            d.CurrentDialogueBubbleNumber == 2);
        d.AdvanceDialogue();
        Check(rows, ref pass, ref fail, "open02-after-open01", "TXT-OPEN-02|1",
            d.CurrentDialogueId + "|" + d.CurrentDialogueBubbleNumber,
            d.CurrentDialogueId == "TXT-OPEN-02" && d.CurrentDialogueBubbleNumber == 1);
        d.AdvanceDialogue();
        d.AdvanceDialogue();
        Check(rows, ref pass, ref fail, "boss-entry-after-open02", "NameEntry|Boss|true",
            d.Stage + "|" + d.NameField + "|" + d.ModalOpen,
            d.Stage == PreOpenStage.NameEntry && d.NameField == FirstDayNameField.Boss && d.ModalOpen);

        Check(rows, ref pass, ref fail, "space-dialogue-only", "true|false|false",
            FirstDayInputRules.SpaceAdvancesDialogue(PreOpenStage.OpeningDialogue, false) + "|" +
            FirstDayInputRules.SpaceAdvancesDialogue(PreOpenStage.OpeningDialogue, true) + "|" +
            FirstDayInputRules.SpaceAdvancesDialogue(PreOpenStage.Practice, false),
            FirstDayInputRules.SpaceAdvancesDialogue(PreOpenStage.OpeningDialogue, false)
                && !FirstDayInputRules.SpaceAdvancesDialogue(PreOpenStage.OpeningDialogue, true)
                && !FirstDayInputRules.SpaceAdvancesDialogue(PreOpenStage.Practice, false));
        Check(rows, ref pass, ref fail, "scene-input-matrix", "false|false|true|true",
            FirstDayInputRules.SceneActionAllowed(PreOpenStage.OpeningDialogue, false) + "|" +
            FirstDayInputRules.SceneActionAllowed(PreOpenStage.NameEntry, false) + "|" +
            FirstDayInputRules.SceneActionAllowed(PreOpenStage.Move, false) + "|" +
            FirstDayInputRules.SceneActionAllowed(PreOpenStage.Practice, false),
            !FirstDayInputRules.SceneActionAllowed(PreOpenStage.OpeningDialogue, false)
                && !FirstDayInputRules.SceneActionAllowed(PreOpenStage.NameEntry, false)
                && FirstDayInputRules.SceneActionAllowed(PreOpenStage.Move, false)
                && FirstDayInputRules.SceneActionAllowed(PreOpenStage.Practice, false));
        Check(rows, ref pass, ref fail, "ime-enter-blocks-submit", "true|false",
            FirstDayInputRules.CanSubmitName(true, "") + "|" + FirstDayInputRules.CanSubmitName(true, "zhong"),
            FirstDayInputRules.CanSubmitName(true, "") && !FirstDayInputRules.CanSubmitName(true, "zhong"));

        string clean, reason;
        Check(rows, ref pass, ref fail, "reject-empty-boss", "false",
            FirstDayDirector.TryNormalizeBossName("   ", out clean, out reason) + "|" + reason,
            !FirstDayDirector.TryNormalizeBossName("   ", out clean, out reason) && clean == "");
        Check(rows, ref pass, ref fail, "reject-long-boss", "false",
            FirstDayDirector.TryNormalizeBossName("一二三四五六七八九十一二三", out clean, out reason) + "|" + reason,
            !FirstDayDirector.TryNormalizeBossName("一二三四五六七八九十一二三", out clean, out reason));
        Check(rows, ref pass, ref fail, "reject-control-boss", "false",
            FirstDayDirector.TryNormalizeBossName("小\u0001明", out clean, out reason) + "|" + reason,
            !FirstDayDirector.TryNormalizeBossName("小\u0001明", out clean, out reason));
        Check(rows, ref pass, ref fail, "trim-valid-boss", "true|小明",
            FirstDayDirector.TryNormalizeBossName("  小明  ", out clean, out reason) + "|" + clean,
            FirstDayDirector.TryNormalizeBossName("  小明  ", out clean, out reason) && clean == "小明");
        Check(rows, ref pass, ref fail, "shop-suffix", "true|小馆的蛋烘糕店|小馆的蛋烘糕店",
            FirstDayDirector.TryNormalizeShopName("小馆", out clean, out reason) + "|" + clean + "|" + reason,
            FirstDayDirector.TryNormalizeShopName("小馆", out clean, out reason) && clean == "小馆的蛋烘糕店");

        bool bossOk = d.TryConfirmBossName("小明", out clean, out reason);
        Check(rows, ref pass, ref fail, "boss-confirm", "true|小明|OpeningDialogue|TXT-OPEN-03",
            bossOk + "|" + d.BossName + "|" + d.Stage + "|" + d.CurrentDialogueId,
            bossOk && d.BossName == "小明" && d.Stage == PreOpenStage.OpeningDialogue && d.CurrentDialogueId == "TXT-OPEN-03");
        Check(rows, ref pass, ref fail, "boss-placeholder-resolved", "contains 小明老板|no-braces",
            d.CurrentDialogue + "|" + (!d.CurrentDialogue.Contains("{") && !d.CurrentDialogue.Contains("}")),
            d.CurrentDialogue.Contains("小明老板") && !d.CurrentDialogue.Contains("{") && !d.CurrentDialogue.Contains("}"));
        d.TryConfirmBossName("另一个名字", out clean, out reason);
        Check(rows, ref pass, ref fail, "boss-idempotent", "true|小明",
            FirstDayDirector.TryNormalizeBossName(d.BossName, out clean, out reason) + "|" + d.BossName,
            d.BossName == "小明");

        d.AdvanceDialogue();
        Check(rows, ref pass, ref fail, "open03-second-bubble", "2",
            d.CurrentDialogueBubbleNumber.ToString(CultureInfo.InvariantCulture),
            d.CurrentDialogueBubbleNumber == 2);
        d.AdvanceDialogue();
        Check(rows, ref pass, ref fail, "shop-entry-after-open03", "NameEntry|Shop",
            d.Stage + "|" + d.NameField,
            d.Stage == PreOpenStage.NameEntry && d.NameField == FirstDayNameField.Shop);
        bool shopOk = d.TryConfirmShopName("小馆", out clean, out reason);
        Check(rows, ref pass, ref fail, "shop-confirm-move", "true|小馆的蛋烘糕店|Move|false",
            shopOk + "|" + d.ShopName + "|" + d.Stage + "|" + d.ModalOpen,
            shopOk && d.ShopName == "小馆的蛋烘糕店" && d.Stage == PreOpenStage.Move && !d.ModalOpen);
        d.TryConfirmShopName("另一家", out clean, out reason);
        Check(rows, ref pass, ref fail, "shop-idempotent", "小馆的蛋烘糕店",
            d.ShopName, d.ShopName == "小馆的蛋烘糕店");

        var atomic = new FirstDayDirector();
        atomic.Begin();
        bool atomicFail = atomic.TryConfirmNames("小明", "   ", out reason);
        Check(rows, ref pass, ref fail, "names-atomic-failure", "false|false|false",
            atomicFail + "|" + atomic.BossNameConfirmed + "|" + atomic.ShopNameConfirmed,
            !atomicFail && !atomic.BossNameConfirmed && !atomic.ShopNameConfirmed);
        bool atomicOk = atomic.TryConfirmNames("小明", "小馆", out reason);
        Check(rows, ref pass, ref fail, "names-atomic-success", "true|小明|小馆的蛋烘糕店|Move",
            atomicOk + "|" + atomic.BossName + "|" + atomic.ShopName + "|" + atomic.Stage,
            atomicOk && atomic.BossName == "小明" && atomic.ShopName == "小馆的蛋烘糕店"
                && atomic.Stage == PreOpenStage.Move);

        Check(rows, ref pass, ref fail, "format-all-placeholders", "小明|小馆的蛋烘糕店|第1名|no-braces",
            atomic.FormatText("{老板名}|{店名}|{名次}") + "|" +
            (!atomic.FormatText("{老板名}|{店名}|{名次}").Contains("{") && !atomic.FormatText("{老板名}|{店名}|{名次}").Contains("}")),
            atomic.FormatText("{老板名}|{店名}|{名次}") == "小明|小馆的蛋烘糕店|第1名");

        var pause = new PauseInputs { started = true, focused = true, openingModalOpen = true };
        var pauseOff = new PauseInputs { started = true, focused = true, openingModalOpen = false };
        Check(rows, ref pass, ref fail, "opening-modal-pauses", "true|false",
            PauseGate.IsPaused(pause) + "|" + PauseGate.IsPaused(pauseOff),
            PauseGate.IsPaused(pause) && !PauseGate.IsPaused(pauseOff));
        var cursor = new UiCursorState { started = true, focused = true, openingModalOpen = true };
        var cursorOff = new UiCursorState { started = true, focused = true, openingModalOpen = false };
        Check(rows, ref pass, ref fail, "opening-modal-unlocks-cursor", "false|true",
            UiCommandRules.CursorShouldLock(cursor) + "|" + UiCommandRules.CursorShouldLock(cursorOff),
            !UiCommandRules.CursorShouldLock(cursor) && UiCommandRules.CursorShouldLock(cursorOff));

        bool uiBuilt = false;
        var canvasGo = new GameObject("M4T1T2 Canvas Probe", typeof(Canvas), typeof(CanvasScaler));
        var viewGo = new GameObject("M4T1T2 Tutorial View Probe", typeof(RectTransform));
        viewGo.transform.SetParent(canvasGo.transform, false);
        var probe = viewGo.AddComponent<FirstDayTutorialView>();
        probe.Bind(null, canvasGo.GetComponent<Canvas>(), canvasGo.GetComponent<CanvasScaler>());
        probe.RefreshNow();
        uiBuilt = viewGo.transform.childCount >= 2;
        var probeDirector = new FirstDayDirector();
        probeDirector.Begin();
        MethodInfo showModal = typeof(FirstDayTutorialView).GetMethod("ShowModal", BindingFlags.Instance | BindingFlags.NonPublic);
        bool dialogueShown = false;
        bool nameShown = false;
        if (showModal != null && uiBuilt)
        {
            showModal.Invoke(probe, new object[] { probeDirector });
            Transform opening = viewGo.transform.Find("OpeningModal");
            Transform dialogue = opening == null ? null : opening.Find("DialoguePanel");
            dialogueShown = dialogue != null && dialogue.gameObject.activeSelf;
            for (int i = 0; i < 4; i++) probeDirector.AdvanceDialogue();
            showModal.Invoke(probe, new object[] { probeDirector });
            Transform name = opening == null ? null : opening.Find("NamePanel");
            nameShown = name != null && name.gameObject.activeSelf && probeDirector.NameField == FirstDayNameField.Boss;
        }
        probe.RefreshNow();
        Check(rows, ref pass, ref fail, "tutorial-modal-panels", "true|true",
            dialogueShown + "|" + nameShown, dialogueShown && nameShown);
        UnityEngine.Object.DestroyImmediate(canvasGo);
        Check(rows, ref pass, ref fail, "tutorial-view-builds", "true",
            uiBuilt.ToString().ToLowerInvariant(), uiBuilt);

        var tutorials = new TutorialState();
        tutorials.BindFirstDay(d);
        Check(rows, ref pass, ref fail, "tut-00a-trigger", "true|false",
            tutorials.IsTriggered("TUT-00A", new KitchenModel(new PrototypeConfig(), null, true)) + "|" +
            tutorials.IsCompleted("TUT-00A", new KitchenModel(new PrototypeConfig(), null, true)),
            tutorials.IsTriggered("TUT-00A", new KitchenModel(new PrototypeConfig(), null, true))
                && !tutorials.IsCompleted("TUT-00A", new KitchenModel(new PrototypeConfig(), null, true)));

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
        text.AppendLine("criterion=T1-opening-names-input; no Play Mode, full M2/M3 suites not run by T1");
        foreach (string row in rows) text.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t1-checks.txt"), text.ToString(), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("check,expected,actual,result");
        foreach (string row in rows) csv.AppendLine(row);
        File.WriteAllText(Path.Combine(dir, "m4-t1-checks.csv"), csv.ToString(), new UTF8Encoding(false));
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "-evidence-dir", StringComparison.Ordinal)) return args[i + 1];
        return Path.Combine(Path.GetTempPath(), "MeowKitchen-M4-T1");
    }
}