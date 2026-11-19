#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ADR-001 · S3 运行时验收探针。
/// 在真实 FirstOrder / KitchenGame 场景中关闭游戏 Update，复用公开模型、
/// game.ReadHudState()、game.hudView.Refresh(...) 和真实 StationTarget / FloorTarget，
/// 验证 HUD 装配、动态数据、长文、进度口径、火情样式、DishSink 演出和页面显隐优先级。
/// 真实鼠标与真人试玩不在这里冒充完成。
/// </summary>
public class S3UiProbe : MonoBehaviour
{
    public sealed class Row
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    static string evidenceDir;
    readonly List<Row> rows = new List<Row>();
    KitchenGame game;
    HudView hud;
    Canvas canvas;
    CanvasScaler scaler;
    RectTransform focusOverlay;
    GameObject floorProbe;

    public static string EvidenceDirectory
    {
        get
        {
            if (!string.IsNullOrEmpty(evidenceDir)) return evidenceDir;
            evidenceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S3"));
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-evidence-dir") { evidenceDir = Path.GetFullPath(args[i + 1]); break; }
            return evidenceDir;
        }
    }

    IEnumerator Start()
    {
        game = UnityEngine.Object.FindObjectOfType<KitchenGame>();
        if (game != null)
        {
            // 关掉业务 Update 与可能已启动的自动流程；automated 本身进入暂停公式，
            // 因此这里复位为 false，真实场景里的验证完全由探针显式调用驱动。
            game.enabled = false;
            game.StopAllCoroutines();
            game.automated = false;
            hud = game.hudView;
            if (hud != null) hud.enabled = false; // 防止 LateUpdate 覆盖模拟失焦。
        }

        yield return null;
        yield return null;

        try
        {
            if (hud == null && game != null) hud = game.hudView;
            canvas = hud != null ? hud.Canvas : null;
            scaler = hud != null ? hud.Scaler : null;
            focusOverlay = FindFocusOverlay(hud);

            CheckAssembly();
            CheckLayoutAudit();
            CheckEightDataBlocks();
            CheckTwoCakeLongText();
            CheckPanStates();
            CheckWorkProgress();
            CheckFloorPlateProgress();
            CheckDishSink();
            CheckUnreadRefreshDoesNotClear();
            CheckVisibilityPriority();
        }
        catch (Exception e)
        {
            Fail("S3-EXCEPTION", "探针全程", "无异常", e.ToString());
        }

        Finish();
    }

    void CheckAssembly()
    {
        Log(game != null, "S3-00", "真实 FirstOrder 场景中存在 KitchenGame", "一个 KitchenGame",
            game == null ? "未找到；入口必须打开真实场景" : game.name);
        Log(hud != null, "S3-01", "KitchenUi 装配 game.hudView", "HudView 非空",
            hud == null ? "null（检查 Resources/UI/Hud）" : hud.GetType().FullName);
        if (game == null || hud == null) return;

        Log(hud.Frame != null && hud.Canvas != null && hud.Scaler != null,
            "S3-02", "Frame / Canvas / Scaler 公开属性", "全部非空",
            "Frame=" + Bool(hud.Frame != null) + " Canvas=" + Bool(hud.Canvas != null)
            + " Scaler=" + Bool(hud.Scaler != null));

        Log(canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay,
            "S3-03", "Canvas.renderMode", "ScreenSpaceOverlay",
            canvas == null ? "无 Canvas" : canvas.renderMode.ToString());

        bool scalerMode = scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
            && scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand;
        Log(scalerMode && Near(scaler.referenceResolution, new Vector2(1440f, 900f), .01f),
            "S3-04", "CanvasScaler", "1440×900 / Expand",
            scaler == null ? "无 Scaler" : scaler.referenceResolution.x.ToString("0", CultureInfo.InvariantCulture)
            + "×" + scaler.referenceResolution.y.ToString("0", CultureInfo.InvariantCulture)
            + " / " + scaler.uiScaleMode + " / " + scaler.screenMatchMode);

        Rect rect = hud.Frame != null ? hud.Frame.rect : Rect.zero;
        bool frameSize = Mathf.Abs(rect.width - 1440f) <= 1f && Mathf.Abs(rect.height - 900f) <= 1f;
        bool centered = hud.Frame != null
            && Vector2.Distance(hud.Frame.anchorMin, new Vector2(.5f, .5f)) <= .001f
            && Vector2.Distance(hud.Frame.anchorMax, new Vector2(.5f, .5f)) <= .001f
            && hud.Frame.anchoredPosition.sqrMagnitude <= 1f;
        Log(frameSize && centered, "S3-05", "Hud Frame", "画布中心 1440×900",
            "rect=" + Fmt(rect.width) + "×" + Fmt(rect.height)
            + " anchor=" + hud.Frame.anchorMin + ".." + hud.Frame.anchorMax
            + " anchored=" + hud.Frame.anchoredPosition);

        int uiLayer = LayerMask.NameToLayer("UI");
        var eventSystem = UnityEngine.Object.FindObjectOfType<EventSystem>();
        bool layers = uiLayer >= 0 && canvas != null && canvas.gameObject.layer == uiLayer
            && hud.gameObject.layer == uiLayer && eventSystem != null && eventSystem.gameObject.layer == uiLayer;
        Log(layers, "S3-06", "Canvas / EventSystem / Hud layer", "UI(5)",
            "UI=" + uiLayer + " Canvas=" + Layer(canvas.gameObject) + " Hud=" + Layer(hud.gameObject)
            + " EventSystem=" + (eventSystem == null ? "missing" : Layer(eventSystem.gameObject)));

        int colliders = canvas != null ? canvas.GetComponentsInChildren<Collider>(true).Length : -1;
        if (eventSystem != null) colliders += eventSystem.GetComponentsInChildren<Collider>(true).Length;
        Log(colliders == 0, "S3-07", "UI 子树无 Collider（I-34）", "0", colliders.ToString(CultureInfo.InvariantCulture));

        Text[] allTexts = canvas != null ? canvas.GetComponentsInChildren<Text>(true) : new Text[0];
        int noFont = 0;
        foreach (Text text in allTexts) if (text.font == null) noFont++;
        Log(allTexts.Length > 0 && noFont == 0, "S3-08", "Canvas 内所有 Text 字体", "全部已注入且数量>0",
            "Text=" + allTexts.Length + " noFont=" + noFont);

        TabletView tablet = game.tabletView;
        bool tabletAbove = tablet != null && hud != null
            && tablet.transform.parent == hud.transform.parent
            && tablet.transform.GetSiblingIndex() > hud.transform.GetSiblingIndex();
        Log(tabletAbove, "S3-09", "平板排序在 HUD 上方", "同 Canvas 且 siblingIndex 更大",
            tablet == null ? "TabletView null" : "tablet=" + tablet.transform.GetSiblingIndex()
            + " hud=" + hud.transform.GetSiblingIndex());

        bool overlayShape = IsStretched(focusOverlay);
        Log(overlayShape, "S3-10", "FocusOverlay 全屏 root sibling", "四边 stretch 到实际画布，与 Frame 同级",
            focusOverlay == null ? "未找到 FocusOverlay"
            : "parent=" + focusOverlay.parent.name + " anchor=" + focusOverlay.anchorMin + ".." + focusOverlay.anchorMax
            + " offsetMin=" + focusOverlay.offsetMin + " offsetMax=" + focusOverlay.offsetMax);

        bool sibling = focusOverlay != null && hud.Frame != null && focusOverlay.parent == hud.Frame.parent;
        Log(sibling, "S3-11", "FocusOverlay / Frame 层级", "同一 root",
            focusOverlay == null ? "未找到 FocusOverlay"
            : (focusOverlay.parent == hud.Frame.parent ? "同级 " + focusOverlay.parent.name : "不同父节点"));

        Log(!game.enabled && !game.automated && !hud.enabled, "S3-13", "探针输入隔离",
            "KitchenGame.enabled=false / automated=false / HudView 手动刷新",
            "game.enabled=" + game.enabled + " automated=" + game.automated + " hud.enabled=" + hud.enabled);
    }

    void CheckLayoutAudit()
    {
        if (hud == null || hud.Frame == null)
        {
            Fail("S3-LAYOUT-API", "HudLayout.AuditItems()", "逐项 1px 对账", "Frame 缺失，无法读取实际矩形");
            return;
        }

        int checkedCount = 0;
        int badCount = 0;
        var mismatches = new StringBuilder();
        foreach (HudLayout.AuditItem item in HudLayout.AuditItems())
        {
            checkedCount++;
            Transform node = hud.transform.Find(item.path);
            var actualRect = node != null ? node as RectTransform : null;
            bool ok = node != null;
            if (ok && item.canvasSpace)
            {
                ok = IsStretched(actualRect);
            }
            else if (ok)
            {
                Rect actual = ActualDesignRect(actualRect, hud.Frame);
                ok = Mathf.Abs(actual.x - item.rect.x) <= 1f
                    && Mathf.Abs(actual.y - item.rect.y) <= 1f
                    && Mathf.Abs(actual.width - item.rect.width) <= 1f
                    && Mathf.Abs(actual.height - item.rect.height) <= 1f;
                if (!ok)
                {
                    if (badCount < 8) mismatches.Append(mismatches.Length > 0 ? " | " : string.Empty)
                        .Append(item.path).Append(" actual=").Append(actual).Append(" expected=").Append(item.rect);
                }
            }

            if (!ok)
            {
                badCount++;
                if (mismatches.Length == 0 && node == null) mismatches.Append(item.path).Append(" missing");
            }
        }

        Log(checkedCount > 0 && badCount == 0, "S3-12", "HudLayout.AuditItems() 实际矩形对账",
            checkedCount + " 项全部在 1px 内", "checked=" + checkedCount + " mismatch=" + badCount
            + (mismatches.Length > 0 ? " " + mismatches : string.Empty));
    }

    static Rect ActualDesignRect(RectTransform rect, RectTransform designFrame)
    {
        if (rect == null || designFrame == null) return Rect.zero;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 local = designFrame.InverseTransformPoint(corners[i]);
            if (local.x < minX) minX = local.x;
            if (local.x > maxX) maxX = local.x;
            if (local.y < minY) minY = local.y;
            if (local.y > maxY) maxY = local.y;
        }
        return new Rect(minX + HudLayout.DesignWidth * .5f,
            HudLayout.DesignHeight * .5f - maxY,
            maxX - minX, maxY - minY);
    }

    static bool IsStretched(RectTransform rect)
    {
        return rect != null
            && Vector2.Distance(rect.anchorMin, Vector2.zero) <= .001f
            && Vector2.Distance(rect.anchorMax, Vector2.one) <= .001f
            && Vector2.Distance(rect.offsetMin, Vector2.zero) <= 1f
            && Vector2.Distance(rect.offsetMax, Vector2.zero) <= 1f;
    }

    void CheckEightDataBlocks()
    {
        if (!Ready()) return;
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        SetFocus(null);
        SetFloorFocus(null);
        game.model.Reset();
        game.model.message = "S3 · 动态消息条随模型刷新";
        game.model.held = new Item(Kind.CookedPotato);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();

        OrderDef current = game.model.book.Current;
        Text[] texts = HudTexts(true);
        string customer = current != null ? current.customer : "";
        string request = UiText.OrderRequest(current);
        string next = game.model.NextStep();
        string held = game.model.held.Name;
        string target = game.ReadHudState().target;
        string hint = game.ReadHudState().hint;
        string message = game.model.message;

        Block("S3-D01", "当前订单客人", customer, texts);
        Block("S3-D02", "当前订单配方", request, texts);

        string balanceField = "金色小鱼干  " + game.model.balance.ToString(CultureInfo.InvariantCulture);
        string priceField = current == null ? string.Empty
            : "售价 " + current.price.ToString(CultureInfo.InvariantCulture) + " 条";
        string expectedPriceLine = balanceField + (priceField.Length == 0 ? string.Empty : "　·　" + priceField);
        Transform priceNode = hud.Frame.Find(HudLayout.OrderPrice);
        Text priceText = priceNode == null ? null : priceNode.GetComponent<Text>();
        string actualPriceLine = priceText == null ? "missing " + HudLayout.OrderPrice : priceText.text;
        Log(priceText != null && actualPriceLine == expectedPriceLine
            && actualPriceLine.Contains(balanceField) && actualPriceLine.Contains(priceField),
            "S3-D03", "余额与售价由当前模型",
            expectedPriceLine, actualPriceLine);
        Block("S3-D04", "下一步", next, texts);
        Block("S3-D05", "手持物", held, texts);
        Block("S3-D06", "只读交互目标", target, texts);
        Block("S3-D07", "只读交互提示", hint, texts);
        Block("S3-D08", "提示消息", message, texts);
    }

    void CheckTwoCakeLongText()
    {
        if (!Ready()) return;
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        game.model.Reset();
        game.model.book.index = 2; // ORDER-03：两份饼、每份两种料。

        var plate = new Item(Kind.Plate);
        plate.cakes.Add(new Item(Kind.OpenCake));
        plate.cakes.Add(new Item(Kind.OpenCake));
        game.model.held = new Item(Kind.CookedPotato);
        game.model.WorkPlate(plate, .75f);

        floorProbe = new GameObject("S3 Floor Plate");
        var floorTarget = floorProbe.AddComponent<FloorTarget>();
        floorTarget.item = plate;
        SetFloorFocus(floorTarget);
        SetFocus(null);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();

        HudState state = game.ReadHudState();
        string request = UiText.OrderRequest(game.model.book.Current);
        Text requestText = FindTextContaining(request, false);
        Text targetText = FindTextContaining(state.target, false);
        Log(request.Contains("2 份饼") && request.Contains("草莓") && request.Contains("巧克力"),
            "S3-L01", "ORDER-03 双饼双料订单", "完整两份配方", request);
        Log(requestText != null && Fits(requestText), "S3-L02", "双饼双料订单文字无截断",
            "preferredHeight <= rect.height", DescribeFit(requestText));
        Log(state.target.Contains("目标第 1 / 2 份"), "S3-L03", "两份同盘时目标序号", "目标第 1 / 2 份", state.target);
        Log(state.workVisible && Near(state.workProgress, game.model.held.progress / game.settings.processingSeconds, .0001f),
            "S3-L04", "双饼盘内加工进度", "held.progress / processingSeconds",
            "visible=" + state.workVisible + " progress=" + Fmt(state.workProgress));
        Log(targetText != null && Fits(targetText), "S3-L05", "双饼目标长文无截断",
            "preferredHeight <= rect.height", DescribeFit(targetText));
    }

    void CheckPanStates()
    {
        if (!Ready()) return;
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        SetFloorFocus(null);
        SetFocus(null);
        game.model.held = null;
        game.model.pan = new Item(Kind.OpenCake);

        game.model.bakeTime = game.settings.bakingStageSeconds * .25f;
        game.model.pan.burnt = false;
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        Log(CardAndShadowVisible(HudLayout.PanCard, true), "S3-P00", "有盘时 PanCard 与 Shadow",
            "两张图同时显示", CardAndShadowDescription(HudLayout.PanCard));
        Text normal = FindTextContaining(game.model.PanStage, false);
        Image normalFill = FindFilledNear(normal);
        Color normalColor = normal != null ? normal.color : Color.clear;
        float normalExpected = Mathf.Clamp01(game.model.bakeTime / (game.settings.bakingStageSeconds * 4f));
        Log(normalFill != null && normalFill.type == Image.Type.Filled
            && Near(normalFill.fillAmount, normalExpected, .001f),
            "S3-P01", "饼锅正常态 fillAmount", "bakeTime / (bakingStageSeconds*4)",
            FillDescription(normalFill, normalExpected));

        game.model.bakeTime = game.settings.bakingStageSeconds * 3f;
        game.model.pan.burnt = true;
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        Text burnt = FindTextContaining(game.model.PanStage, false);
        Image burntFill = FindFilledNear(burnt);
        Color burntColor = burnt != null ? burnt.color : Color.clear;
        float burntExpected = .75f;
        Log(burntFill != null && Near(burntFill.fillAmount, burntExpected, .001f),
            "S3-P02", "焦饼 fillAmount", "0.75", FillDescription(burntFill, burntExpected));
        Log(burnt != null && ColorDistance(normalColor, burntColor) > .02f,
            "S3-P03", "焦饼样式区分正常态", "颜色不同",
            normalColor + " -> " + burntColor);

        game.model.bakeTime = game.settings.bakingStageSeconds * 4f;
        game.model.pan.burnt = true;
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        Text fire = FindTextContaining(game.model.PanStage, false);
        Image fireFill = FindFilledNear(fire);
        Color fireColor = fire != null ? fire.color : Color.clear;
        Log(fireFill != null && Near(fireFill.fillAmount, 1f, .001f),
            "S3-P04", "火情 fillAmount", "1", FillDescription(fireFill, 1f));
        Log(fire != null && ColorDistance(normalColor, fireColor) > .02f,
            "S3-P05", "火情样式区分正常态", "颜色不同",
            normalColor + " -> " + fireColor);
        Log(HasText(HudTexts(false), game.model.NextStep()) && game.model.NextStep().Contains("锅起火"),
            "S3-P06", "火情下一步提示", "锅起火了！拿灭火器", game.model.NextStep());

        game.model.pan = null;
        game.model.bakeTime = 0f;
        hud.Refresh(true);
        Log(CardAndShadowVisible(HudLayout.PanCard, false), "S3-P07", "无盘时 PanCard 与 Shadow",
            "卡片和影子同时隐藏", CardAndShadowDescription(HudLayout.PanCard));
    }

    void CheckWorkProgress()
    {
        if (!Ready()) return;
        SetFloorFocus(null);
        game.model.pan = null;
        game.model.held = null;
        game.model.slots[Spot.Board] = new Item(Kind.Potato);
        game.model.Work(Spot.Board, game.settings.processingSeconds * .5f);

        StationTarget target = StationAt(Spot.Board);
        SetFocus(target);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        HudState state = game.ReadHudState();
        float expected = game.model.Progress(Spot.Board);
        Text targetText = FindTextContaining(state.target, false);
        Image fill = FindFilledNear(targetText);
        Log(target != null && state.target == target.title && state.hint == game.model.Hint(Spot.Board),
            "S3-W01", "真实 StationTarget 的 ReadHudState", "target/hint 复用旧条件",
            state.target + " / " + state.hint);
        Log(state.workVisible && Near(expected, .5f, .001f) && Near(state.workProgress, expected, .0001f)
            && fill != null && Near(fill.fillAmount, expected, .001f),
            "S3-W02", "工位加工进度条纹", "Progress=0.5，fillAmount=Progress",
            "state=" + Fmt(state.workProgress) + " " + FillDescription(fill, expected));
    }

    void CheckFloorPlateProgress()
    {
        if (!Ready()) return;
        game.model.slots[Spot.Board] = null;
        game.model.held = new Item(Kind.CookedPotato);
        var plate = new Item(Kind.Plate);
        plate.cakes.Add(new Item(Kind.OpenCake));
        plate.cakes.Add(new Item(Kind.OpenCake));
        game.model.WorkPlate(plate, .75f);

        if (floorProbe != null) UnityEngine.Object.DestroyImmediate(floorProbe);
        floorProbe = new GameObject("S3 Floor Plate");
        var floor = floorProbe.AddComponent<FloorTarget>();
        floor.item = plate;
        SetFloorFocus(floor);
        SetFocus(null);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();

        HudState state = game.ReadHudState();
        float expected = .75f / game.settings.processingSeconds;
        Text targetText = FindTextContaining(state.target, false);
        Image fill = FindFilledNear(targetText);
        Log(state.target.Contains("目标第 1 / 2 份") && state.hint == game.model.ItemHint(plate),
            "S3-W03", "真实 FloorTarget 的 ReadHudState", "目标序号与 ItemHint",
            state.target + " / " + state.hint);
        Log(state.workVisible && Near(state.workProgress, expected, .0001f)
            && fill != null && Near(fill.fillAmount, expected, .001f),
            "S3-W04", "地上方盘加料进度条纹", "held.progress / processingSeconds",
            "state=" + Fmt(state.workProgress) + " " + FillDescription(fill, expected));
    }

    void CheckDishSink()
    {
        if (!Ready()) return;
        SetFloorFocus(null);
        game.model.held = null;
        game.model.wash.Reset();
        StationTarget sinkTarget = StationAt(Spot.DishSink);
        SetFocus(sinkTarget);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();

        HudState idle = game.ReadHudState();
        Log(WashState.Duration == 2f && !game.model.wash.Running
            && idle.hint == game.model.Hint(Spot.DishSink)
            && idle.hint.Contains("空手 F") && idle.hint.Contains("2 秒"),
            "S3-S01", "DishSink 空手起始提示", "空手 F · 洗一个干净方盘（2 秒）", idle.hint);

        bool started = game.model.StartWash();
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        HudState running = game.ReadHudState();
        Log(started && game.model.wash.Running && running.hint == game.model.Hint(Spot.DishSink)
            && running.hint.Contains("洗碗中") && running.hint.Contains("还剩 2.0 秒"),
            "S3-S01B", "DishSink 启动后倒计时", "洗碗中 · 还剩 2.0 秒", running.hint);

        game.RefreshVisuals(true);
        int steamAtStart = CountNamedDescendants(game.world.washRoot, "Dish soap steam");
        game.model.Tick(1f, false);
        hud.Refresh(true);
        game.RefreshVisuals(true);
        int steamHalf = CountNamedDescendants(game.world.washRoot, "Dish soap steam");
        HudState half = game.ReadHudState();
        Log(steamAtStart == 6 && steamHalf == 6 && half.hint.Contains("还剩 1.0 秒"),
            "S3-S02", "洗碗中蒸汽与剩余提示", "6 个蒸汽、还剩 1.0 秒",
            "start=" + steamAtStart + " half=" + steamHalf + " hint=" + half.hint);

        game.model.Tick(1.1f, false);
        game.RefreshVisuals(true);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        int steamDone = CountNamedDescendants(game.world.washRoot, "Dish soap steam");
        HudState done = game.ReadHudState();
        Log(!game.model.wash.Running && game.model.held != null && game.model.held.kind == Kind.Plate,
            "S3-S03", "洗碗恰好 2 秒后产出", "Runnning=false，held=Plate",
            "running=" + game.model.wash.Running + " held=" + (game.model.held == null ? "null" : game.model.held.kind.ToString()));
        Log(steamDone == 0 && done.hint.Contains("先放下手里的东西再洗碗"),
            "S3-S04", "洗碗完成后蒸汽清除、提示更新", "0 个蒸汽；持盘提示先放下",
            "steam=" + steamDone + " hint=" + done.hint);
    }

    void CheckUnreadRefreshDoesNotClear()
    {
        if (!Ready()) return;
        SetFloorFocus(null);
        SetFocus(null);
        game.model.rated = Orders.All[0]; // HUD 旧条件：刚交付单存在且有未读才显示。
        game.model.reviews.Reset("S3-UNREAD");
        game.model.reviews.Add(new ReviewEntry(
            "S3-UNREAD-01", "S3-ORDER-01", "Customer01", "测试客人", 5,
            "HUD 重复刷新不得清除未读状态。", "review/S3-UNREAD-01",
            false, false, false, 12f, 1, new[] { new[] { Ingredient.Potato } }, false));
        bool before = game.model.HasUnreadReviews;
        hud.Refresh(true);
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        bool after = game.model.HasUnreadReviews;
        Log(before && after, "S3-R01", "HUD 重复刷新不清已读", "刷新两次后仍为未读",
            "before=" + before + " after=" + after);
        Log(HasText(HudTexts(true), "新评价"), "S3-R02", "未读红点提示仍显示", "Hud 中有“新评价”", TextInventory(HudTexts(true)));
        game.model.MarkReviewRead("S3-UNREAD-01");
        hud.Refresh(true);
        Canvas.ForceUpdateCanvases();
        Log(!HasText(HudTexts(true), "新评价"), "S3-R03", "已读后提示消失", "无“新评价”", TextInventory(HudTexts(true)));
    }

    void CheckVisibilityPriority()
    {
        if (!Ready() || focusOverlay == null) return;
        game.menuOpen = false;
        game.confirmRestart = false;
        game.tablet.Close();
        SetFloorFocus(null);
        SetFocus(null);

        game.started = false;
        hud.Refresh(false);
        bool introInteraction = game.ReadHudState().interactionVisible;
        bool introShadow = CardAndShadowVisible(HudLayout.InteractionCard, introInteraction);
        Log(!focusOverlay.gameObject.activeInHierarchy && !introInteraction && introShadow,
            "S3-V01", "开场态优先级", "开场压过失焦；交互卡与 Shadow 同时隐藏",
            "overlay=" + focusOverlay.gameObject.activeInHierarchy + " interaction=" + introInteraction
            + " " + CardAndShadowDescription(HudLayout.InteractionCard));

        game.started = true;
        game.menuOpen = false;
        hud.Refresh(true);
        bool normalExpected = game.started && !game.Paused;
        bool normalInteraction = game.ReadHudState().interactionVisible;
        Log(normalInteraction == normalExpected && !focusOverlay.gameObject.activeInHierarchy
            && CardAndShadowVisible(HudLayout.InteractionCard, normalInteraction),
            "S3-V02", "营业常驻态", "interactionVisible=started&&!Paused；InteractionCard/Shadow 同步",
            "paused=" + game.Paused + " interaction=" + normalInteraction
            + " " + CardAndShadowDescription(HudLayout.InteractionCard));

        game.menuOpen = true;
        hud.Refresh(false);
        bool menuInteraction = game.ReadHudState().interactionVisible;
        Log(!menuInteraction && !focusOverlay.gameObject.activeInHierarchy
            && CardAndShadowVisible(HudLayout.InteractionCard, menuInteraction),
            "S3-V03", "暂停菜单优先级", "菜单压过失焦；交互卡与 Shadow 同时隐藏",
            "overlay=" + focusOverlay.gameObject.activeInHierarchy + " interaction=" + menuInteraction
            + " " + CardAndShadowDescription(HudLayout.InteractionCard));

        game.menuOpen = false;
        game.tablet.Open();
        hud.Refresh(false);
        bool tabletInteraction = game.ReadHudState().interactionVisible;
        bool tabletAbove = game.tabletView != null
            && game.tabletView.transform.GetSiblingIndex() > hud.transform.GetSiblingIndex();
        Log(!tabletInteraction && !focusOverlay.gameObject.activeInHierarchy && tabletAbove
            && CardAndShadowVisible(HudLayout.InteractionCard, tabletInteraction),
            "S3-V04", "平板优先级", "平板压过失焦；交互卡与 Shadow 同时隐藏",
            "overlay=" + focusOverlay.gameObject.activeInHierarchy + " tabletAbove=" + tabletAbove
            + " " + CardAndShadowDescription(HudLayout.InteractionCard));

        game.tablet.Close();
        hud.Refresh(true);
        PauseInputs pauseBefore = game.Inputs;
        bool pausedBefore = game.Paused;
        float waitingBefore = game.model.waitingTime;
        string modelBefore = ModelSnapshot(game.model);
        hud.Refresh(false);
        PauseInputs pauseAtMask = game.Inputs;
        string modelAtMask = ModelSnapshot(game.model);
        bool presentationHidden = CardAndShadowVisible(HudLayout.InteractionCard, false)
            && CardAndShadowVisible(HudLayout.HeldCard, false)
            && HudNodeHidden(HudLayout.Controls)
            && HudNodeHidden(HudLayout.Message)
            && HudNodeHidden(HudLayout.Crosshair);
        Log(focusOverlay.gameObject.activeInHierarchy && presentationHidden
            && game.Paused == pausedBefore
            && PauseInputsEqual(pauseBefore, pauseAtMask)
            && modelBefore == modelAtMask
            && Near(game.model.waitingTime, waitingBefore, .00001f),
            "S3-V05", "模拟失焦遮罩的表现层反例",
            "Interaction/Held 连同 Shadow、Controls/Message/Crosshair 隐藏；PauseInputs 与模型快照不变",
            "overlay=" + focusOverlay.gameObject.activeInHierarchy
            + " interaction=" + CardAndShadowDescription(HudLayout.InteractionCard)
            + " held=" + CardAndShadowDescription(HudLayout.HeldCard)
            + " controls=" + HudNodeActive(HudLayout.Controls)
            + " message=" + HudNodeActive(HudLayout.Message)
            + " crosshair=" + HudNodeActive(HudLayout.Crosshair)
            + " paused=" + game.Paused + " inputsSame=" + PauseInputsEqual(pauseBefore, pauseAtMask)
            + " modelSame=" + (modelBefore == modelAtMask));

        hud.Refresh(true);
        bool hiddenOnce = !focusOverlay.gameObject.activeInHierarchy;
        string modelAfterReturn = ModelSnapshot(game.model);
        hud.Refresh(false);
        bool shownAgain = focusOverlay.gameObject.activeInHierarchy;
        hud.Refresh(true);
        Log(hiddenOnce && shownAgain && !focusOverlay.gameObject.activeInHierarchy,
            "S3-V06", "失焦回来后可再次显示/隐藏", "true -> false -> true",
            "hiddenOnce=" + hiddenOnce + " shownAgain=" + shownAgain);
        Log(modelBefore == modelAfterReturn, "S3-V07", "失焦回来不重置模型", "模型快照逐字段一致",
            modelBefore == modelAfterReturn ? "一致" : ("before=" + modelBefore + " after=" + modelAfterReturn));
    }

    static bool PauseInputsEqual(PauseInputs a, PauseInputs b)
    {
        return a.started == b.started && a.menuOpen == b.menuOpen
            && a.tabletOpen == b.tabletOpen && a.focused == b.focused
            && a.automated == b.automated;
    }

    bool HudNodeHidden(string nodeName)
    {
        if (hud == null || hud.Frame == null) return false;
        Transform node = hud.Frame.Find(nodeName);
        return node != null && !node.gameObject.activeInHierarchy;
    }

    string HudNodeActive(string nodeName)
    {
        if (hud == null || hud.Frame == null) return "missing-frame";
        Transform node = hud.Frame.Find(nodeName);
        return node == null ? "missing" : (node.gameObject.activeInHierarchy ? "visible" : "hidden");
    }

    static string ModelSnapshot(KitchenModel model)
    {
        if (model == null) return "null";
        string held = model.held == null ? "-" : model.held.kind + ":" + Fmt(model.held.progress);
        string pan = model.pan == null ? "-" : model.pan.kind + ":" + model.pan.burnt + ":" + Fmt(model.bakeTime);
        return "order=" + model.book.index + " balance=" + model.balance
            + " waiting=" + Fmt(model.waitingTime) + " pan=" + pan + " held=" + held
            + " served=" + model.served + " settled=" + model.settled
            + " reviews=" + model.reviews.Count + " unread=" + model.HasUnreadReviews
            + " wash=" + model.wash.Running + ":" + Fmt(model.wash.Elapsed)
            + " message=" + model.message;
    }

    void Block(string id, string label, string value, Text[] texts, params string[] additional)
    {
        bool ok = HasText(texts, value);
        for (int i = 0; i < additional.Length; i++) ok &= HasText(texts, additional[i]);
        Log(ok, id, label + " 来自模型", "Hud 包含：" + value, TextInventory(texts));
    }

    bool Ready()
    {
        bool ready = game != null && hud != null && game.model != null;
        if (!ready) Fail("S3-DEPENDENCY", "运行探针依赖", "真实 game / HudView / model", "ready=" + Bool(ready));
        return ready;
    }

    void SetFocus(StationTarget target)
    {
        SetPrivateField(game, "focus", target);
    }

    void SetFloorFocus(FloorTarget target)
    {
        SetPrivateField(game, "floorFocus", target);
    }

    static void SetPrivateField(object owner, string fieldName, object value)
    {
        if (owner == null) throw new InvalidOperationException("owner is null");
        FieldInfo field = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (field == null) throw new MissingFieldException(owner.GetType().FullName, fieldName);
        field.SetValue(owner, value);
    }

    StationTarget StationAt(Spot spot)
    {
        StationTarget target;
        return game != null && game.world != null && game.world.stations.TryGetValue(spot, out target) ? target : null;
    }

    Text[] HudTexts(bool activeOnly)
    {
        if (hud == null || hud.Frame == null) return new Text[0];
        return hud.Frame.GetComponentsInChildren<Text>(!activeOnly);
    }

    Text FindTextContaining(string value, bool activeOnly)
    {
        if (string.IsNullOrEmpty(value)) return null;
        Text[] texts = HudTexts(activeOnly);
        foreach (Text text in texts)
            if (text.text != null && text.text.IndexOf(value, StringComparison.Ordinal) >= 0) return text;
        return null;
    }

    static bool HasText(Text[] texts, string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        foreach (Text text in texts)
            if (text != null && text.text != null && text.text.IndexOf(value, StringComparison.Ordinal) >= 0) return true;
        return false;
    }

    static Image FindFilledNear(Text label)
    {
        if (label == null) return null;
        Transform scope = label.transform;
        for (int depth = 0; depth < 7 && scope != null; depth++)
        {
            Image[] images = scope.GetComponentsInChildren<Image>(true);
            foreach (Image image in images)
                if (image != null && image.type == Image.Type.Filled && image.gameObject.activeInHierarchy) return image;
            scope = scope.parent;
        }
        return null;
    }

    static RectTransform FindFocusOverlay(HudView view)
    {
        if (view == null || view.Frame == null) return null;
        Transform direct = view.transform.Find(HudLayout.FocusOverlay);
        if (direct != null) return direct as RectTransform;
        Transform root = view.Frame.parent;
        if (root == null) root = view.transform;
        RectTransform[] rects = root.GetComponentsInChildren<RectTransform>(true);
        foreach (RectTransform rect in rects)
        {
            string n = rect.name.Replace(" ", "").ToLowerInvariant();
            if (n.Contains("focusoverlay") || n == "focus" || n.Contains("失焦")) return rect;
        }
        return null;
    }

    static int CountNamedDescendants(Transform root, string exactName)
    {
        if (root == null) return 0;
        int count = 0;
        // KitchenGame.Clear() 先 SetActive(false) 再 Destroy；Destroy 在帧末才生效。
        // 只数 activeInHierarchy，避免把同一帧里待销毁的蒸汽误算为仍存在。
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child != root && child.gameObject.activeInHierarchy && child.name == exactName) count++;
        return count;
    }

    bool CardAndShadowVisible(string cardName, bool expected)
    {
        if (hud == null || hud.Frame == null) return false;
        Transform card = hud.Frame.Find(cardName);
        Transform shadow = hud.Frame.Find(cardName + HudLayout.ShadowSuffix);
        return card != null && shadow != null
            && card.gameObject.activeInHierarchy == expected
            && shadow.gameObject.activeInHierarchy == expected;
    }

    string CardAndShadowDescription(string cardName)
    {
        if (hud == null || hud.Frame == null) return "Hud Frame missing";
        Transform card = hud.Frame.Find(cardName);
        Transform shadow = hud.Frame.Find(cardName + HudLayout.ShadowSuffix);
        return cardName + "=" + (card == null ? "missing" : card.gameObject.activeInHierarchy.ToString())
            + " " + cardName + HudLayout.ShadowSuffix + "="
            + (shadow == null ? "missing" : shadow.gameObject.activeInHierarchy.ToString());
    }

    static bool Fits(Text text)
    {
        if (text == null || text.rectTransform == null) return false;
        float available = text.rectTransform.rect.height;
        return text.preferredHeight <= available + 1f;
    }

    static string DescribeFit(Text text)
    {
        return text == null ? "text not found"
            : "preferred=" + Fmt(text.preferredHeight) + " rect=" + Fmt(text.rectTransform.rect.height)
            + " hOverflow=" + text.horizontalOverflow + " vOverflow=" + text.verticalOverflow;
    }

    static string FillDescription(Image image, float expected)
    {
        return image == null ? "filled Image not found"
            : "fillAmount=" + Fmt(image.fillAmount) + " expected=" + Fmt(expected) + " type=" + image.type;
    }

    static string TextInventory(Text[] texts)
    {
        var sb = new StringBuilder();
        int shown = 0;
        foreach (Text text in texts)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) continue;
            if (shown++ > 0) sb.Append(" | ");
            sb.Append(text.name).Append('=').Append(text.text.Replace("\n", " "));
            if (shown >= 12) break;
        }
        return sb.ToString();
    }

    static float ColorDistance(Color a, Color b)
    {
        return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
    }

    static bool Near(float a, float b, float tolerance)
    {
        return Mathf.Abs(a - b) <= tolerance;
    }

    static bool Near(Vector2 a, Vector2 b, float tolerance)
    {
        return Mathf.Abs(a.x - b.x) <= tolerance && Mathf.Abs(a.y - b.y) <= tolerance;
    }

    static string Fmt(float value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    static string Bool(bool value)
    {
        return value ? "true" : "false";
    }

    static string Layer(GameObject obj)
    {
        return obj == null ? "missing" : obj.layer + ":" + LayerMask.LayerToName(obj.layer);
    }

    void Log(bool pass, string id, string input, string expect, string actual)
    {
        rows.Add(new Row { caseId = id, input = input, expect = expect, actual = actual, verdict = pass ? "PASS" : "FAIL" });
    }

    void Fail(string id, string input, string expect, string actual)
    {
        Log(false, id, input, expect, actual);
    }

    void Finish()
    {
        bool passed = rows.Count > 0;
        int passCount = 0, failCount = 0;
        foreach (Row row in rows)
        {
            if (row.verdict == "PASS") passCount++;
            else failCount++;
        }
        passed &= failCount == 0;

        Directory.CreateDirectory(EvidenceDirectory);
        string token = passed ? "M3_S3_CHECKS_PASS" : "M3_S3_CHECKS_FAIL";
        WriteText(passCount, failCount, token);
        WriteCsv();

        Debug.Log(token + " pass=" + passCount + " fail=" + failCount + " -> " + EvidenceDirectory);
        SessionState.SetBool("MeowKitchen.S3Passed", passed);
        SessionState.SetBool("MeowKitchen.S3Finished", true);
        if (floorProbe != null) UnityEngine.Object.Destroy(floorProbe);
        EditorApplication.isPlaying = false;
    }

    void WriteText(int passCount, int failCount, string token)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ADR-001 · S3 HUD / FocusOverlay 自动验收");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine("OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("Scene: Assets/Scenes/FirstOrder.unity");
        sb.AppendLine("Input suppression: KitchenGame.enabled=false; auto-business/input not used");
        sb.AppendLine("Human mouse acceptance: NOT_JUDGED");
        sb.AppendLine("Human playtest acceptance: NOT_JUDGED");
        sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine();
        foreach (Row row in rows)
            sb.AppendLine(row.verdict + "  " + row.caseId + "  " + row.input + "  | expect=" + row.expect + " | actual=" + row.actual);
        sb.AppendLine();
        sb.AppendLine("SUMMARY pass=" + passCount + " fail=" + failCount);
        sb.AppendLine(token);
        System.IO.File.WriteAllText(Path.Combine(EvidenceDirectory, "s3-checks.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    void WriteCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("case_id,input,expect,actual,verdict");
        foreach (Row row in rows)
            sb.AppendLine(Csv(row.caseId) + "," + Csv(row.input) + "," + Csv(row.expect) + "," + Csv(row.actual) + "," + Csv(row.verdict));
        sb.AppendLine("S3-HUMAN-MOUSE,真实鼠标操作,未判定,需人工,WITHHELD");
        sb.AppendLine("S3-HUMAN-PLAY,真人试玩,未判定,需人工,WITHHELD");
        System.IO.File.WriteAllText(Path.Combine(EvidenceDirectory, "s3-checks.csv"), sb.ToString(), new UTF8Encoding(false));
    }

    static string Csv(string value)
    {
        value = value ?? "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
#endif