using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MeowKitchen;

// MonoBehaviour 必须放在非 Editor 程序集里才能被 AddComponent 挂上，
// 用 UNITY_EDITOR 包住是为了让发布构建的 Assembly-CSharp 里不留验收代码。
#if UNITY_EDITOR

/// <summary>
/// ADR-001 · S2 运行时验收探针：平板五软件搬到 prefab 之后，
///   ① 每一块屏上矩形都与 <see cref="TabletUi"/> 基准表对齐（LayoutAudit，容差 1px）；
///   ② 五个软件都能开、能回桌面、标题与当前软件一致；
///   ③ 设置页四档音量按钮直调 setter、边界真禁用（I-43 / I-44）；
///   ④ 上新页已购项 interactable=false（I-05）；
///   ⑤ 订货页下单按钮真禁用（I-06）；
///   ⑥ 评价页完整文本自动换行 + ScrollRect，「完全可见即已读」（I-02 / I-07）。
/// 由 <c>S2UiChecks</c> 在 Play Mode 里挂到一个空对象上，跑完写报告并退出播放。
/// </summary>
public class S2UiProbe : MonoBehaviour
{
    public sealed class Row
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    static readonly List<Row> Rows = new List<Row>();
    static string evidenceDir;
    static readonly StringBuilder AuditText = new StringBuilder();

    KitchenGame game;
    TabletView view;
    Canvas canvas;

    public static string EvidenceDirectory
    {
        get
        {
            if (evidenceDir != null) return evidenceDir;
            string fallback = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S2"));
            evidenceDir = fallback;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-evidence-dir") evidenceDir = Path.GetFullPath(args[i + 1]);
            return evidenceDir;
        }
    }

    System.Collections.IEnumerator Start()
    {
        yield return null;

        // 先在未激活的对象上把 economyMode 设好，再激活 —— 否则 Awake 已经用默认值跑完了。
        var host = new GameObject("S2 Probe Host");
        host.SetActive(false);
        game = host.AddComponent<KitchenGame>();
        game.economyMode = true;
        host.SetActive(true);

        yield return null;
        yield return null;

        if (game != null)
        {
            // S4 的 Intro 位于平板之上；S2 只验证合法营业态，先隐藏开场/暂停页并冻结业务 Update。
            game.started = true;
            game.enabled = false;
            if (game.introView != null) game.introView.Refresh();
            if (game.pauseView != null) game.pauseView.Refresh();
        }

        view = game != null ? game.tabletView : null;
        canvas = view != null ? view.GetComponentInParent<Canvas>() : null;

        CheckInstall();
        CheckLayout();
        yield return CheckPages();
        yield return CheckSettings();
        yield return CheckUnlocks();
        yield return CheckSupply();
        yield return CheckReviews();
        CheckReviewScroll();
        yield return CheckReadRules();
        yield return CheckReopen();

        Finish();
    }

    // ── 装配 ────────────────────────────────────────────────────────────

    void CheckInstall()
    {
        Log(view != null, "S2-00", "KitchenUi.Install 装上 TabletView", "非空",
            view == null ? "null" : "TabletView@" + view.Frame.name);
        if (view == null) return;

        Log(canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay,
            "S2-01", "Canvas.renderMode", "ScreenSpaceOverlay",
            canvas == null ? "无 Canvas" : canvas.renderMode.ToString());

        int uiLayer = LayerMask.NameToLayer("UI");
        bool layerOk = canvas != null && canvas.gameObject.layer == uiLayer && view.gameObject.layer == uiLayer;
        Log(layerOk, "S2-02", "Canvas 与 Tablet 都在 UI 层（I-34）", "layer " + uiLayer,
            "canvas=" + (canvas == null ? "-" : canvas.gameObject.layer.ToString())
            + " tablet=" + view.gameObject.layer);

        int colliders = view.GetComponentsInChildren<Collider>(true).Length
                        + (canvas != null ? canvas.GetComponentsInChildren<Collider>(true).Length : 0);
        Log(colliders == 0, "S2-03", "UI 子树不得挂 Collider（I-34）", "0 个", colliders + " 个");

        string scale = LayoutAudit.CheckScale(view.Scaler, canvas, view.Frame);
        Log(scale == "", "S2-04", "CanvasScaler 1440×900 + Expand + scaleFactor 自洽（I-48）",
            "一致", scale == "" ? "一致 scale=" + canvas.scaleFactor.ToString("0.####", CultureInfo.InvariantCulture) : scale);

        // ADR §5.4：中文一律运行时注入字体，prefab 里是空的。
        var texts = view.GetComponentsInChildren<Text>(true);
        int noFont = 0;
        foreach (Text t in texts) if (t.font == null) noFont++;
        Log(texts.Length > 0 && noFont == 0, "S2-05", "所有 Text 已注入中文字体（§5.4）",
            "0 个缺字体", noFont + " / " + texts.Length + " 个缺字体");
    }

    void CheckLayout()
    {
        if (view == null) return;
        List<string> missing;
        List<LayoutAudit.Row> audit = LayoutAudit.Run(view.Frame, view.Scaler, out missing);

        int ok = 0, bad = 0;
        foreach (LayoutAudit.Row r in audit) { if (r.ok) ok++; else bad++; }

        // 逐项留一行证据，失败项才好定位（V10 侧不得只改数字不补 Audit —— I-01 / I-36）。
        int index = 0;
        foreach (LayoutAudit.Row r in audit)
        {
            Log(r.ok, "S2-L" + index.ToString("00", CultureInfo.InvariantCulture),
                "LayoutAudit · " + r.path, r.expect, r.actual);
            index++;
        }
        Log(bad == 0 && missing.Count == 0, "S2-06", "LayoutAudit 汇总（容差 1px，基准来自 prefab 的 referenceResolution）",
            "fail=0 missing=0", "pass=" + ok + " fail=" + bad + " missing=" + missing.Count);

        AuditText.AppendLine(LayoutAudit.Report(audit, missing));
    }

    // ── 导航 ────────────────────────────────────────────────────────────

    System.Collections.IEnumerator CheckPages()
    {
        Log(ScrimActive() == false && FrameActive() == false, "S2-07",
            "平板默认关闭", "scrim 与 frame 都隐藏",
            "scrim=" + ScrimActive() + " frame=" + FrameActive());

        game.tablet.Open();
        yield return null;
        Log(ScrimActive() && FrameActive(), "S2-08", "tablet.Open() 后", "scrim 与 frame 都显示",
            "scrim=" + ScrimActive() + " frame=" + FrameActive());

        // 桌面：五块方块的标题必须等于 TabletState.Label，徽标不得为空。
        int tileOk = 0;
        for (int i = 0; i < 5; i++)
        {
            Text name = NodeText("Frame/" + TabletLayout.TabletUi.Desktop + "/"
                                 + TabletLayout.TabletUi.TilePrefix + i + "/" + TabletLayout.TabletUi.TileName);
            Text badge = NodeText("Frame/" + TabletLayout.TabletUi.Desktop + "/"
                                  + TabletLayout.TabletUi.TilePrefix + i + "/" + TabletLayout.TabletUi.TileBadge);
            if (name != null && name.text == TabletState.Label(TabletState.Apps[i])
                && badge != null && !string.IsNullOrEmpty(badge.text)) tileOk++;
        }
        Log(tileOk == 5, "S2-09", "桌面五块方块的标题与徽标", "5 / 5 与 TabletState.Label 一致", tileOk + " / 5");

        bool backHidden = !(Node("Frame/" + TabletLayout.TabletUi.Back)?.gameObject.activeSelf ?? false);
        Log(backHidden, "S2-10", "桌面时返回按钮", "隐藏", backHidden ? "隐藏" : "仍显示");

        // 点击桌面第 2 块（评价）—— 走真实射线 + uGUI 事件链，证明 prefab 里的方块点得到。
        Vector2 tileCenter = ToScreen(Node("Frame/" + TabletLayout.TabletUi.Desktop + "/"
                                           + TabletLayout.TabletUi.TilePrefix + "1"));
        string clicked = ClickAt(tileCenter);
        yield return null;
        Log(game.tablet.Current == TabletApp.Reviews && game.tablet.IsOpen, "S2-11",
            "点桌面第 2 块（射线 + PointerClick）", "打开「评价」",
            clicked + " → " + game.tablet.Current + " open=" + game.tablet.IsOpen);

        // 五个软件逐个开：对应页激活、其余四页隐藏、标题一致。
        int pageIndex = 0;
        foreach (TabletApp app in TabletState.Apps)
        {
            game.tablet.OpenApp(app);
            yield return null;
            int active = 0;
            string which = "";
            foreach (TabletApp other in TabletState.Apps)
            {
                RectTransform page = Node("Frame/" + TabletLayout.TabletUi.PageOf(other));
                if (page != null && page.gameObject.activeSelf) { active++; which = other.ToString(); }
            }
            Text title = NodeText("Frame/" + TabletLayout.TabletUi.Title);
            bool ok = active == 1 && which == app.ToString()
                      && title != null && title.text == TabletState.Label(app)
                      && Node("Frame/" + TabletLayout.TabletUi.Back) != null
                      && Node("Frame/" + TabletLayout.TabletUi.Back).gameObject.activeSelf;
            Log(ok, "S2-" + (12 + pageIndex).ToString(CultureInfo.InvariantCulture),
                "打开「" + TabletState.Label(app) + "」", "该页唯一激活 + 标题 + 返回键可见",
                "active=" + active + "(" + which + ") title=" + (title == null ? "-" : title.text));
            pageIndex++;
        }

        // 返回按钮：软件内点一下回到桌面。
        game.tablet.OpenApp(TabletApp.Supply);
        yield return null;
        Vector2 backCenter = ToScreen(Node("Frame/" + TabletLayout.TabletUi.Back));
        string backName = ClickAt(backCenter);
        yield return null;
        Log(game.tablet.Current == TabletApp.Desktop && game.tablet.IsOpen, "S2-17",
            "点「返回桌面」", "Current=Desktop 且平板仍开",
            backName + " → " + game.tablet.Current + " open=" + game.tablet.IsOpen);
    }

    // ── 设置页（I-43 四档 Button / I-44 直调 setter）────────────────────

    System.Collections.IEnumerator CheckSettings()
    {
        if (view == null) yield break;

        // 用内存 store 顶掉真实 PlayerPrefs，免得验收跑一次就改掉本机的音量设置。
        game.pref = new LocalSettings(new MemoryStore());
        game.tablet.OpenApp(TabletApp.Settings);
        yield return null;
        yield return null;

        Button light = NodeButton("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.LightButton);
        Button bgm = NodeButton("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.BgmButton);
        Button vol0 = NodeButton("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.Vol0);
        Button volMinus = NodeButton("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.VolMinus);
        Button volPlus = NodeButton("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.VolPlus);
        Button vol100 = NodeButton("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.Vol100);

        Log(light != null && bgm != null && vol0 != null && volMinus != null && volPlus != null && vol100 != null,
            "S2-18", "设置页 6 个控件都在", "灯 / BGM / 0 / -10 / +10 / 100",
            (light != null) + "/" + (bgm != null) + "/" + (vol0 != null) + "/"
            + (volMinus != null) + "/" + (volPlus != null) + "/" + (vol100 != null));

        int before = game.pref.musicVolume;

        // 「0」档：点一下音量归零，对应档位与减号一起禁用。
        ClickAt(ToScreen((RectTransform)vol0.transform));
        yield return null;
        yield return null;
        Log(game.pref.musicVolume == 0 && !vol0.interactable && !volMinus.interactable && volPlus.interactable,
            "S2-19", "点「0」", "musicVolume=0，0 与 -10 禁用、+10 可用",
            "vol=" + game.pref.musicVolume + " vol0=" + vol0.interactable + " minus=" + volMinus.interactable
            + " plus=" + volPlus.interactable);

        // 「100」档：满音量，加号与 100 一起禁用。
        ClickAt(ToScreen((RectTransform)vol100.transform));
        yield return null;
        yield return null;
        Log(game.pref.musicVolume == 100 && !vol100.interactable && !volPlus.interactable && volMinus.interactable,
            "S2-20", "点「100」", "musicVolume=100，100 与 +10 禁用、-10 可用",
            "vol=" + game.pref.musicVolume + " vol100=" + vol100.interactable + " plus=" + volPlus.interactable
            + " minus=" + volMinus.interactable);

        // 边界上「+10」必须点不动（真禁用，不是可点后拒绝）。
        string plusHit = ClickAt(ToScreen((RectTransform)volPlus.transform));
        yield return null;
        Log(game.pref.musicVolume == 100, "S2-21", "100 时点「+10」", "仍是 100（按钮已禁用）",
            plusHit + " → " + game.pref.musicVolume);

        // 「-10」从 100 走到 90。
        ClickAt(ToScreen((RectTransform)volMinus.transform));
        yield return null;
        yield return null;
        Log(game.pref.musicVolume == 90, "S2-22", "100 时点「-10」", "musicVolume=90",
            "vol=" + game.pref.musicVolume);

        // 音量条填充宽度必须与 90% 对得上（760 × 0.9 = 684）。
        RectTransform fill = Node("Frame/" + TabletLayout.TabletUi.SettingsPage + "/"
                                  + TabletLayout.TabletUi.VolumeBar + "/" + TabletLayout.TabletUi.VolumeFill);
        float expectWidth = 760f * 0.9f;
        float actualWidth = fill != null ? fill.sizeDelta.x : -1f;
        Log(fill != null && Mathf.Abs(actualWidth - expectWidth) <= 1f, "S2-23",
            "音量 90% 时的填充宽度", expectWidth.ToString("0.#", CultureInfo.InvariantCulture),
            actualWidth.ToString("0.#", CultureInfo.InvariantCulture));

        Text volText = NodeText("Frame/" + TabletLayout.TabletUi.SettingsPage + "/" + TabletLayout.TabletUi.VolumeText);
        Log(volText != null && volText.text == "90 %", "S2-24", "音量数值文本", "90 %",
            volText == null ? "(缺失)" : volText.text);

        // 灯 / BGM：直调 setter（I-44），点一下翻转一次。
        bool lightsBefore = game.pref.lightsOn;
        ClickAt(ToScreen((RectTransform)light.transform));
        yield return null;
        yield return null;
        Log(game.pref.lightsOn == !lightsBefore, "S2-25", "点店灯按钮", "开关取反",
            lightsBefore + " → " + game.pref.lightsOn);

        bool bgmBefore = game.pref.bgmOn;
        ClickAt(ToScreen((RectTransform)bgm.transform));
        yield return null;
        yield return null;
        Log(game.pref.bgmOn == !bgmBefore, "S2-26", "点环境音乐按钮", "开关取反",
            bgmBefore + " → " + game.pref.bgmOn);

        // 复原，别把 90% 留给后面的用例。
        game.pref.SetMusicVolume(before);
        yield return null;
    }

    // ── 上新页（I-05 已购真禁用）────────────────────────────────────────

    System.Collections.IEnumerator CheckUnlocks()
    {
        if (view == null) yield break;
        game.tablet.OpenApp(TabletApp.Unlocks);
        yield return null;
        yield return null;

        int present = 0;
        for (int i = 0; i < 6; i++)
            if (NodeButton("Frame/" + TabletLayout.TabletUi.UnlocksPage + "/" + TabletLayout.TabletUi.RowPrefix
                           + i + "/" + TabletLayout.TabletUi.RowAction) != null) present++;
        Log(present == 6, "S2-27", "上新页 6 行都在", "6 行", present + " 行");

        Button potato = NodeButton("Frame/" + TabletLayout.TabletUi.UnlocksPage + "/"
                                   + TabletLayout.TabletUi.RowPrefix + "0/" + TabletLayout.TabletUi.RowAction);
        Button ham = NodeButton("Frame/" + TabletLayout.TabletUi.UnlocksPage + "/"
                                + TabletLayout.TabletUi.RowPrefix + "1/" + TabletLayout.TabletUi.RowAction);

        // 第 0 行是土豆：开局就会 → I-05 要求 interactable=false。
        Log(potato != null && !potato.interactable, "S2-28", "已购（土豆）的按钮（I-05）",
            "interactable=false", potato == null ? "缺失" : potato.interactable.ToString());

        Log(ham != null && ham.interactable, "S2-29", "未购（火腿）的按钮", "interactable=true",
            ham == null ? "缺失" : ham.interactable.ToString());

        int unlockEventsBefore = CountUnlockEvents();
        string hamLabelBefore = LabelOf(ham);
        ClickAt(ToScreen((RectTransform)ham.transform));
        yield return null;
        yield return null;

        bool owned = game.model.commerce.Unlocked(Ingredient.Ham);
        Log(owned && !ham.interactable && CountUnlockEvents() == unlockEventsBefore + 1,
            "S2-30", "点未购项的「学会」", "解锁火腿 + 按钮转禁用 + 只发一次解锁事件",
            "owned=" + owned + " interactable=" + ham.interactable
            + " events " + unlockEventsBefore + "→" + CountUnlockEvents()
            + " label " + hamLabelBefore + "→" + LabelOf(ham));

        // 已购项再点一次必须没有第二次解锁事件（模型层仍会拒）。
        string why;
        bool again = game.model.commerce.TryUnlock(Ingredient.Ham, out why);
        yield return null;
        Log(!again && CountUnlockEvents() == unlockEventsBefore + 1, "S2-31",
            "已购项再解锁一次", "拒绝且不产生第二次事件",
            "TryUnlock=" + again + " events=" + CountUnlockEvents());
    }

    // ── 订货页（I-06 下单按钮真禁用）────────────────────────────────────

    System.Collections.IEnumerator CheckSupply()
    {
        if (view == null) yield break;
        game.cart.Reset();
        game.tablet.OpenApp(TabletApp.Supply);
        yield return null;
        yield return null;

        int rows = 0;
        for (int i = 0; i < 7; i++)
            if (Node("Frame/" + TabletLayout.TabletUi.SupplyPage + "/" + TabletLayout.TabletUi.RowPrefix + i) != null)
                rows++;
        Log(rows == 7, "S2-32", "订货页 7 个 SKU 行都在", "7 行", rows + " 行");

        // S2-32b：截图复核抓到的漏项回归 —— RowName 节点存在但从没写过内容，首列全空。
        // 这条盯的是「节点在」与「节点有字」是两件事，LayoutAudit 只比矩形查不出这种。
        int named = 0;
        var nameList = new StringBuilder();
        for (int i = 0; i < 7; i++)
        {
            Text nameNode = NodeText("Frame/" + TabletLayout.TabletUi.SupplyPage + "/"
                                     + TabletLayout.TabletUi.RowPrefix + i + "/" + TabletLayout.TabletUi.RowName);
            string label = nameNode != null ? nameNode.text : "";
            if (!string.IsNullOrEmpty(label)) named++;
            if (i > 0) nameList.Append(" / ");
            nameList.Append(string.IsNullOrEmpty(label) ? "(空)" : label);
        }
        Log(named == 7, "S2-32b", "订货页七行首列都写出商品名", "7 行有字", named + " 行：" + nameList);

        Button submit = NodeButton("Frame/" + TabletLayout.TabletUi.SupplyPage + "/" + TabletLayout.TabletUi.Submit);
        Log(submit != null && !submit.interactable, "S2-33", "空车时下单按钮", "interactable=false",
            submit == null ? "缺失" : submit.interactable.ToString());

        Button flourPlus = NodeButton("Frame/" + TabletLayout.TabletUi.SupplyPage + "/"
                                      + TabletLayout.TabletUi.RowPrefix + "0/" + TabletLayout.TabletUi.RowPlus);
        Button flourMinus = NodeButton("Frame/" + TabletLayout.TabletUi.SupplyPage + "/"
                                       + TabletLayout.TabletUi.RowPrefix + "0/" + TabletLayout.TabletUi.RowMinus);

        Log(flourMinus != null && !flourMinus.interactable, "S2-34", "数量为 0 时的减号", "interactable=false",
            flourMinus == null ? "缺失" : flourMinus.interactable.ToString());

        ClickAt(ToScreen((RectTransform)flourPlus.transform));
        yield return null;
        ClickAt(ToScreen((RectTransform)flourPlus.transform));
        yield return null;
        yield return null;

        int packs = game.cart.PacksOf(SupplySku.Flour);
        Text qty = NodeText("Frame/" + TabletLayout.TabletUi.SupplyPage + "/" + TabletLayout.TabletUi.RowPrefix
                            + "0/" + TabletLayout.TabletUi.RowQty);
        Text total = NodeText("Frame/" + TabletLayout.TabletUi.SupplyPage + "/" + TabletLayout.TabletUi.Total);
        Log(packs == 2 && qty != null && qty.text == "2 包" && total != null && total.text.Contains("40"),
            "S2-35", "面粉点两次「+」", "购物车 2 包 / 合计 40",
            "packs=" + packs + " qty=" + (qty == null ? "-" : qty.text) + " total=" + (total == null ? "-" : total.text));

        Log(submit != null && submit.interactable && flourMinus.interactable, "S2-36",
            "有货时的下单按钮与减号", "都可点",
            "submit=" + (submit == null ? "-" : submit.interactable.ToString())
            + " minus=" + (flourMinus == null ? "-" : flourMinus.interactable.ToString()));

        // 真下单：出箱后按钮必须变禁用 + 文案改成「先收现有箱子」（I-06）。
        ClickAt(ToScreen((RectTransform)submit.transform));
        yield return null;
        yield return null;
        bool waiting = game.model.commerce.BoxWaiting;
        string submitLabel = LabelOf(submit);
        Log(waiting && submit != null && !submit.interactable && submitLabel == "先收现有箱子"
            && game.cart.IsEmpty, "S2-37", "点「下单」", "出箱 + 按钮禁用 + 文案「先收现有箱子」+ 购物车清空",
            "box=" + waiting + " interactable=" + (submit == null ? "-" : submit.interactable.ToString())
            + " label=" + submitLabel + " cartEmpty=" + game.cart.IsEmpty);

        // 有箱待收时再点也点不动（真禁用，不是可点后拒绝）。
        ClickAt(ToScreen((RectTransform)submit.transform));
        yield return null;
        Log(game.model.commerce.BoxWaiting && game.cart.IsEmpty, "S2-38", "有箱待收时再点下单",
            "不产生第二个箱子、购物车仍空",
            "box=" + game.model.commerce.BoxWaiting + " cartEmpty=" + game.cart.IsEmpty);

        game.cart.Reset();
        yield return null;
    }

    // ── 评价页（I-02 / I-07）────────────────────────────────────────────

    System.Collections.IEnumerator CheckReviews()
    {
        if (view == null) yield break;

        // 造 12 条：超过旧 IMGUI 的「最多 5 条」上限，用来证 I-07 的「不限条数」。
        SeedReviews(12);
        game.tablet.OpenApp(TabletApp.Reviews);
        yield return null;
        yield return null;
        yield return null;

        ScrollRect scroll = view.ReviewsScroll;
        Log(scroll != null && scroll.vertical && !scroll.horizontal
            && scroll.movementType == ScrollRect.MovementType.Clamped, "S2-39",
            "评价页 ScrollRect", "vertical=true horizontal=false Clamped",
            scroll == null ? "缺失"
                : "vertical=" + scroll.vertical + " horizontal=" + scroll.horizontal
                  + " movement=" + scroll.movementType);

        RectMask2D mask = scroll != null && scroll.viewport != null
            ? scroll.viewport.GetComponent<RectMask2D>() : null;
        Log(mask != null, "S2-40", "Viewport 上的 RectMask2D", "存在", mask == null ? "缺失" : "存在");

        RectTransform content = scroll != null && scroll.viewport != null
            ? scroll.viewport.Find(TabletLayout.TabletUi.Content) as RectTransform : null;
        List<RectTransform> rows = ReviewRowList(content);
        int built = rows.Count;
        Log(built == 12, "S2-41", "12 条评价全部建行（不设 5 条上限）", "12 行", built + " 行");

        // 不截断：正文必须 Wrap + Overflow，且整条留言原文都在。
        string longComment = LongComment();
        Text body = null;
        int truncated = 0;
        int checkedBodies = 0;
        for (int i = 0; i < built; i++)
        {
            RectTransform row = rows[i];
            Transform bodyNode = row.Find(TabletLayout.TabletUi.ReviewBody);
            Text b = bodyNode == null ? null : bodyNode.GetComponent<Text>();
            if (b == null) { truncated++; continue; }
            checkedBodies++;
            if (b.horizontalOverflow != HorizontalWrapMode.Wrap
                || b.verticalOverflow != VerticalWrapMode.Overflow) truncated++;
            if (i == 0) body = b;
        }
        Log(truncated == 0 && checkedBodies == built, "S2-42",
            "每行正文都 Wrap + Overflow（I-07 不截断）", "0 行截断",
            truncated + " / " + built + " 行不合规");

        Log(body != null && body.text == longComment, "S2-43",
            "最长一条留言的完整文本", longComment.Length + " 字全保留",
            body == null ? "(缺失)" : body.text.Length + " 字 / 是否一致=" + (body.text == longComment));

        float contentHeight = content != null ? content.rect.height : 0f;
        float rowSum = 0f;
        for (int i = 0; i < built; i++) rowSum += rows[i].rect.height;
        Log(content != null && contentHeight >= rowSum - 1f && contentHeight > 340f, "S2-44",
            "Content 高度 = 各行高度之和（滚动范围）", "≥ 行高之和且 > 视口 340",
            "content=" + contentHeight.ToString("0.#", CultureInfo.InvariantCulture)
            + " 行和=" + rowSum.ToString("0.#", CultureInfo.InvariantCulture));
    }

    void CheckReviewScroll()
    {
        RectTransform viewport = Node("Frame/" + TabletLayout.TabletUi.ReviewsPage + "/"
                                      + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport);
        if (viewport == null) return;
        Rect vp = LayoutAudit.WorldScreenRect(viewport);
        Log(vp.width > 0f && vp.height > 0f, "S2-45", "评价视口在屏幕上", "宽高为正",
            vp.width.ToString("0.#", CultureInfo.InvariantCulture) + "×"
            + vp.height.ToString("0.#", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// I-02 的两条方向性断言（不拿实现和自己比）：
    ///   ① 整行<b>完全在视口内</b>（留 1px 余量）⇒ 必须已读；
    ///   ② 整行与视口<b>完全没有交集</b> ⇒ 必须仍未读；
    /// 再加上「既有已读也有未读」防止空过；滚到底部后原未读行必须转已读。
    /// </summary>
    System.Collections.IEnumerator CheckReadRules()
    {
        RectTransform content = Node("Frame/" + TabletLayout.TabletUi.ReviewsPage + "/"
                                     + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport + "/"
                                     + TabletLayout.TabletUi.Content);
        RectTransform viewport = Node("Frame/" + TabletLayout.TabletUi.ReviewsPage + "/"
                                      + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport);
        if (content == null || viewport == null)
        {
            Log(false, "S2-47", "评价页 Content / Viewport 存在", "两者都在场",
                "content=" + (content == null ? "缺" : "有") + " viewport=" + (viewport == null ? "缺" : "有"));
            yield break;
        }

        IReadOnlyList<ReviewEntry> entries = game.model.reviews.Entries;
        int total = entries.Count;
        List<RectTransform> rows = ReviewRowList(content);
        int built = rows.Count;
        if (built != total) { Log(false, "S2-46", "行数与条目数一致", total.ToString(), built.ToString()); yield break; }

        Rect vp = LayoutAudit.WorldScreenRect(viewport);
        int insideButUnread = 0, outsideButRead = 0;
        int inside = 0, outside = 0, read = 0;
        for (int i = 0; i < built; i++)
        {
            Rect r = LayoutAudit.WorldScreenRect(rows[i]);
            ReviewEntry e = entries[total - 1 - i];   // 列表最新在前
            bool fullyInside = IsFullyInside(vp, r);
            bool disjoint = r.yMax <= vp.yMin || r.yMin >= vp.yMax;
            if (e.isRead) read++;
            if (fullyInside) { inside++; if (!e.isRead) insideButUnread++; }
            if (disjoint) { outside++; if (e.isRead) outsideButRead++; }
        }

        Log(insideButUnread == 0 && inside > 0, "S2-47",
            "完全可见的条目一律已读（I-02）", "0 条漏标",
            "完全可见 " + inside + " 条，其中未读 " + insideButUnread + " 条");

        Log(outsideButRead == 0 && outside > 0, "S2-48",
            "完全不可见的条目一律未读（不许提前清）", "0 条误清",
            "完全不可见 " + outside + " 条，其中已读 " + outsideButRead + " 条");

        Log(read > 0 && read < total, "S2-49", "「滚动到第几条就清几条」的前提",
            "既有已读也有未读", "已读 " + read + " / " + total);

        // 滚到底：原本完全不可见的那批必须转已读。
        List<int> pending = new List<int>();
        for (int i = 0; i < built; i++)
        {
            Rect r = LayoutAudit.WorldScreenRect(rows[i]);
            if (!entries[total - 1 - i].isRead && (r.yMax <= vp.yMin || r.yMin >= vp.yMax)) pending.Add(i);
        }
        if (view.ReviewsScroll != null) view.ReviewsScroll.verticalNormalizedPosition = 0f;
        yield return AfterScroll(pending.Count);
    }

    System.Collections.IEnumerator AfterScroll(int expected)
    {
        yield return null;
        yield return null;
        yield return null;

        RectTransform content = Node("Frame/" + TabletLayout.TabletUi.ReviewsPage + "/"
                                     + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport + "/"
                                     + TabletLayout.TabletUi.Content);
        RectTransform viewport = Node("Frame/" + TabletLayout.TabletUi.ReviewsPage + "/"
                                      + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport);
        IReadOnlyList<ReviewEntry> entries = game.model.reviews.Entries;
        int total = entries.Count;
        Rect vp = LayoutAudit.WorldScreenRect(viewport);
        List<RectTransform> rows = ReviewRowList(content);

        int nowInsideUnread = 0, nowInside = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            Rect r = LayoutAudit.WorldScreenRect(rows[i]);
            if (IsFullyInside(vp, r)) { nowInside++; if (!entries[total - 1 - i].isRead) nowInsideUnread++; }
        }
        Log(nowInside > 0 && nowInsideUnread == 0, "S2-50",
            "滚到列表底部后，新露出的条目转为已读", "0 条漏标",
            "底部完全可见 " + nowInside + " 条，未读 " + nowInsideUnread
            + " 条（滚动前完全不可见 " + expected + " 条）");

        int unread = game.model.reviews.UnreadCount;
        Log(unread < total, "S2-51", "未读数随可见性下降", "未读 < 总数",
            "未读 " + unread + " / " + total);
    }

    System.Collections.IEnumerator CheckReopen()
    {
        yield return null;
        game.tablet.Close();
        yield return null;
        bool closed = !ScrimActive() && !FrameActive();
        bool stillAlive = view != null && view.enabled && view.gameObject.activeInHierarchy;
        Log(closed && stillAlive, "S2-52", "关平板后视图仍存活（不得 SetActive(false)）",
            "scrim/frame 隐藏且 TabletView 仍启用",
            "closed=" + closed + " enabled=" + (view == null ? "-" : view.enabled.ToString())
            + " activeInHierarchy=" + (view == null ? "-" : view.gameObject.activeInHierarchy.ToString()));

        game.tablet.Open();
        yield return null;
        yield return null;
        Log(ScrimActive() && FrameActive(), "S2-53", "关掉再打开", "scrim 与 frame 重新显示",
            "scrim=" + ScrimActive() + " frame=" + FrameActive());
        game.tablet.Close();
        yield return null;
    }

    // ── 造数据 ──────────────────────────────────────────────────────────

    /// <summary>造 <paramref name="count"/> 条评价，最新一条带超长留言用来验「不截断」。</summary>
    void SeedReviews(int count)
    {
        game.model.reviews.Reset("S2");
        for (int i = 0; i < count; i++)
        {
            bool longest = i == count - 1;
            var entry = new ReviewEntry(
                "S2-R" + i,
                "ORDER" + i,
                "Customer0" + (i % 3 + 1),
                "客人" + (i + 1),
                longest ? 5 : 3 + (i % 3),
                longest ? LongComment() : ShortComment(i),
                "review/ORDER" + i,
                false, false, false,
                10f + i,
                i + 1,
                new[] { new[] { Ingredient.Potato, Ingredient.Ham } },
                false);
            game.model.reviews.Add(entry);
        }
    }

    static string LongComment()
    {
        // 远超旧 IMGUI 的 58 字截断阈值，且足够长以触发多次换行。
        return "这一份蛋烘糕的火候刚刚好，边上一圈微焦、中间还是软的，火腿和土豆的咸香搭在一起很协调，"
               + "折起来的时候没有破，拿在手里也不烫，包装纸上的油印很整齐。"
               + "如果能再多给一点点奶油就更好了，不过现在的分量已经很让人满足了，下次还会再来买。";
    }

    static string ShortComment(int i)
    {
        return "第 " + (i + 1) + " 份：味道稳定，出餐也快。";
    }

    // ── 取值小工具 ──────────────────────────────────────────────────────

    bool ScrimActive()
    {
        RectTransform rt = Node(TabletLayout.TabletUi.Scrim);
        return rt != null && rt.gameObject.activeSelf;
    }

    bool FrameActive()
    {
        RectTransform rt = Node(TabletLayout.TabletUi.Frame);
        return rt != null && rt.gameObject.activeSelf;
    }

    RectTransform Node(string path)
    {
        if (view == null || string.IsNullOrEmpty(path)) return null;
        Transform t = view.transform.Find(path);
        return t as RectTransform;
    }

    Text NodeText(string path) { RectTransform rt = Node(path); return rt == null ? null : rt.GetComponent<Text>(); }

    Button NodeButton(string path) { RectTransform rt = Node(path); return rt == null ? null : rt.GetComponent<Button>(); }

    static string LabelOf(Button button)
    {
        if (button == null) return "(缺失)";
        Transform label = button.transform.Find(TabletLayout.TabletUi.Label);
        Text t = label == null ? null : label.GetComponent<Text>();
        return t == null ? "(无标签)" : t.text;
    }

    int CountUnlockEvents()
    {
        int n = 0;
        foreach (string e in game.model.commerce.events) if (e.StartsWith("unlock:", StringComparison.Ordinal)) n++;
        return n;
    }

    /// <summary>
    /// 取列表里的行（按子节点顺序 = 屏幕上从上到下的顺序）。
    /// 不能直接用 <c>content.GetChild(i)</c>：<c>Content</c> 底下还挂着一个未激活的
    /// <c>Template</c>，它排在第 0 位，会把整列下标顶偏一位。
    /// </summary>
    static List<RectTransform> ReviewRowList(RectTransform content)
    {
        var rows = new List<RectTransform>();
        if (content == null) return rows;
        for (int i = 0; i < content.childCount; i++)
        {
            Transform child = content.GetChild(i);
            if (child.name == TabletLayout.TabletUi.ReviewRow)
                rows.Add(child as RectTransform);
        }
        return rows;
    }

    static int CountReviewRows(RectTransform content)
    {
        return ReviewRowList(content).Count;
    }

    /// <summary>
    /// 行宽与视口宽在设计上相等，边界必然重合；<c>Rect.Contains</c> 对上边界是开区间，
    /// 所以留 1 px 容差，否则「完全可见」一条都判不出来。
    /// </summary>
    static bool IsFullyInside(Rect outer, Rect inner)
    {
        return inner.xMin >= outer.xMin - 1f && inner.xMax <= outer.xMax + 1f
               && inner.yMin >= outer.yMin - 1f && inner.yMax <= outer.yMax + 1f;
    }

    Vector2 ToScreen(RectTransform rt)
    {
        if (rt == null) return Vector2.zero;
        return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
    }

    List<RaycastResult> RaycastAt(Vector2 screenPoint)
    {
        var data = new PointerEventData(EventSystem.current) { position = screenPoint };
        var results = new List<RaycastResult>();
        if (EventSystem.current != null) EventSystem.current.RaycastAll(data, results);
        return results;
    }

    /// <summary>真点一下：射线命中 → Down → Up → Click 三个事件走 uGUI 的事件链。</summary>
    string ClickAt(Vector2 screenPoint)
    {
        var hits = RaycastAt(screenPoint);
        if (hits.Count == 0) return "(无命中)";
        GameObject target = hits[0].gameObject;
        var data = new PointerEventData(EventSystem.current)
        {
            position = screenPoint,
            button = PointerEventData.InputButton.Left,
            clickCount = 1,
        };
        data.pointerCurrentRaycast = hits[0];
        data.pointerPressRaycast = hits[0];
        data.pointerPress = target;
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        return target.name;
    }

    // ── 收尾 ────────────────────────────────────────────────────────────

    static void Log(bool ok, string caseId, string input, string expect, string actual)
    {
        Rows.Add(new Row
        {
            caseId = caseId,
            input = input,
            expect = expect,
            actual = actual ?? "",
            verdict = ok ? "PASS" : "FAIL",
        });
    }

    void Finish()
    {
        int pass = 0, fail = 0;
        foreach (Row r in Rows) { if (r.verdict == "PASS") pass++; else fail++; }

        string dir = EvidenceDirectory;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "s2-checks.txt"), BuildReport(pass, fail), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "s2-checks.csv"), BuildCsv(), new UTF8Encoding(false));

        int exitCode = fail == 0 ? 0 : 1;
        Debug.Log("M3_S2_CHECKS_" + (exitCode == 0 ? "PASS" : "FAIL")
                  + " pass=" + pass + " fail=" + fail + " total=" + Rows.Count + " -> " + dir);

        SessionStateBool("MeowKitchen.S2Passed", exitCode == 0);
        SessionStateBool("MeowKitchen.S2Finished", true);
#if UNITY_EDITOR
        // Application.Quit() 在编辑器里是空操作，必须显式退出播放模式；
        // S2UiChecks.OnPlayState 收到 EnteredEditMode 后再 EditorApplication.Exit。
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(exitCode);
#endif
    }

    static void SessionStateBool(string key, bool value)
    {
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool(key, value);
#endif
    }

    string BuildReport(int pass, int fail)
    {
        var sb = new StringBuilder();
        sb.AppendLine("S2 · 平板五软件迁 prefab 验收（ADR-001 第 2 段）");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine("OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("Graphics: " + SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName);
        sb.AppendLine("Screen: " + Screen.width + "x" + Screen.height
                      + "（scaleFactor " + (canvas != null ? canvas.scaleFactor.ToString("0.####", CultureInfo.InvariantCulture) : "-")
                      + "，referenceResolution " + (view != null && view.Scaler != null
                          ? view.Scaler.referenceResolution.x + "x" + view.Scaler.referenceResolution.y : "-") + "）");
        sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine("Result: pass=" + pass + " fail=" + fail + " total=" + Rows.Count);
        sb.AppendLine();
        sb.AppendLine("# | 项 | 预期 | 实测 | 判定");
        foreach (Row r in Rows)
            sb.AppendLine(r.caseId + " | " + r.input + " | " + r.expect + " | " + r.actual + " | " + r.verdict);
        sb.AppendLine();
        sb.AppendLine("── 附录：LayoutAudit 明细 ──");
        sb.Append(AuditText);
        return sb.ToString();
    }

    string BuildCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("case,input,expect,actual,verdict");
        foreach (Row r in Rows)
            sb.AppendLine(string.Join(",", new[] { Csv(r.caseId), Csv(r.input), Csv(r.expect), Csv(r.actual), Csv(r.verdict) }));
        return sb.ToString();
    }

    static string Csv(string v)
    {
        v = v == null ? "" : v.Replace("\r", " ").Replace("\n", " ");
        if (v.IndexOf(',') < 0 && v.IndexOf('"') < 0) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}

#endif
