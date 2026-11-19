#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ADR-001 · S4 运行时验收探针。
/// 在真实 FirstOrder 场景中冻结 KitchenGame.Update 与协程，使用非真实输入模式
/// （automated=true）避免隐藏 Editor 的 Application.isFocused=false 遮挡交互；
/// 页面状态变化、确认展示态和真实按钮点击仍走现有字段、五个命令及其门禁。
/// </summary>
public class S4UiProbe : MonoBehaviour
{
    public sealed class Row
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    public readonly struct ExpectedRect
    {
        public readonly string path;
        public readonly Rect rect;
        public readonly bool canvasSpace;

        public ExpectedRect(string path, Rect rect, bool canvasSpace = false)
        {
            this.path = path;
            this.rect = rect;
            this.canvasSpace = canvasSpace;
        }
    }

    static string evidenceDir;
    readonly List<Row> rows = new List<Row>();

    KitchenGame game;
    ShiftMenuView introView;
    ShiftMenuView pauseView;
    Canvas canvas;
    CanvasScaler scaler;
    EventSystem eventSystem;
    RuntimeAnimatorController buttonController;

    Button introStart, introQuit;
    Button menuResume, menuRestart, menuQuit;
    Button confirmConfirm, confirmCancel;

    bool saveLights;
    bool saveBgm;
    int saveVolume;
    bool savedPref;
    string lastClickDiagnostic = "not attempted";

    public static string EvidenceDirectory
    {
        get
        {
            if (!string.IsNullOrEmpty(evidenceDir)) return evidenceDir;
            evidenceDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../outputs/M3-S4"));
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-evidence-dir") { evidenceDir = System.IO.Path.GetFullPath(args[i + 1]); break; }
            return evidenceDir;
        }
    }

    System.Collections.IEnumerator Start()
    {
        game = UnityEngine.Object.FindObjectOfType<KitchenGame>();
        if (game != null)
        {
            // Start 早于本帧 Update；冻结业务调用与可能启动的 smoke 协程。
            game.enabled = false;
            game.StopAllCoroutines();
            game.automated = true; // 验收用非真实输入态：失焦不额外暂停，不新增暂停源。
            saveLights = game.pref.lightsOn;
            saveBgm = game.pref.bgmOn;
            saveVolume = game.pref.musicVolume;
            savedPref = true;
        }

        yield return null;
        yield return null;

        bool initialized = false;
        try
        {
            Initialize();
            initialized = true;
        }
        catch (Exception e)
        {
            Fail("S4-EXCEPTION-INIT", "探针初始化", "无异常", e.ToString());
        }

        if (initialized) yield return Guarded(RunChecks());
        Finish();
    }

    System.Collections.IEnumerator Guarded(System.Collections.IEnumerator inner)
    {
        while (true)
        {
            bool hasNext = false;
            object current = null;
            Exception error = null;
            try
            {
                hasNext = inner.MoveNext();
                if (hasNext) current = inner.Current;
            }
            catch (Exception e)
            {
                error = e;
            }

            if (error != null)
            {
                Fail("S4-EXCEPTION", "探针协程", "无异常", error.ToString());
                yield break;
            }
            if (!hasNext) yield break;
            yield return current;
        }
    }

    void Initialize()
    {
        introView = game != null ? game.introView : null;
        pauseView = game != null ? game.pauseView : null;
        canvas = introView != null ? introView.Canvas : pauseView != null ? pauseView.Canvas : null;
        scaler = introView != null ? introView.Scaler : pauseView != null ? pauseView.Scaler : null;
        eventSystem = EventSystem.current != null ? EventSystem.current : UnityEngine.Object.FindObjectOfType<EventSystem>();
        buttonController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Resources/UI/ButtonAnim.controller");
        CacheButtons();
    }

    void CacheButtons()
    {
        introStart = FindButton(introView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroStartButton));
        introQuit = FindButton(introView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroQuitButton));
        menuResume = FindButton(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuResumeButton));
        menuRestart = FindButton(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuRestartButton));
        menuQuit = FindButton(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuQuitButton));
        confirmConfirm = FindButton(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmConfirmButton));
        confirmCancel = FindButton(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmCancelButton));
    }

    System.Collections.IEnumerator RunChecks()
    {
        CheckAssembly();
        CheckPauseMatrix();
        if (introView == null || pauseView == null || canvas == null || scaler == null) yield break;
        CheckIndependentLayout();
        CheckButtonContract();
        CheckTypography();
        yield return Guarded(CheckClickFlows());
    }

    void CheckAssembly()
    {
        Log(game != null && introView != null && pauseView != null, "S4-A01",
            "真实 FirstOrder 安装 game.introView/game.pauseView", "两个 ShiftMenuView 非空",
            game == null ? "KitchenGame missing"
                : "intro=" + (introView == null ? "null" : introView.name)
                + " pause=" + (pauseView == null ? "null" : pauseView.name));
        Log(introView != null && pauseView != null && introView.Frame != null && pauseView.Frame != null
            && introView.Canvas != null && introView.Scaler != null,
            "S4-A02", "View 公开 Frame/Canvas/Scaler", "全部非空",
            "introFrame=" + Bool(introView != null && introView.Frame != null)
            + " pauseFrame=" + Bool(pauseView != null && pauseView.Frame != null)
            + " canvas=" + Bool(canvas != null) + " scaler=" + Bool(scaler != null));
        Log(introView != null && pauseView != null && introView.IsIntroPage && !pauseView.IsIntroPage,
            "S4-A03", "serialized 页面模式", "Intro=true / Pause=false",
            "intro=" + Bool(introView != null && introView.IsIntroPage)
            + " pause=" + Bool(pauseView != null && pauseView.IsIntroPage));

        Log(canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay,
            "S4-A04", "Canvas.renderMode", "ScreenSpaceOverlay",
            canvas == null ? "missing" : canvas.renderMode.ToString());
        Log(scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
            && scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand
            && Same(scaler.referenceResolution, new Vector2(1440f, 900f)),
            "S4-A05", "CanvasScaler", "1440×900 / Expand",
            scaler == null ? "missing" : scaler.referenceResolution + " / " + scaler.screenMatchMode);

        int uiLayer = LayerMask.NameToLayer("UI");
        int colliders = KitchenUi.CountColliders(canvas != null ? canvas.gameObject : null);
        if (eventSystem != null) colliders += KitchenUi.CountColliders(eventSystem.gameObject);
        Log(canvas != null && eventSystem != null && uiLayer >= 0
            && canvas.gameObject.layer == uiLayer && introView.gameObject.layer == uiLayer
            && pauseView.gameObject.layer == uiLayer && eventSystem.gameObject.layer == uiLayer
            && colliders == 0,
            "S4-A06", "UI 层与 Collider", "Canvas/EventSystem/页面 UI 层，无 Collider",
            "UI=" + uiLayer + " canvas=" + Layer(canvas) + " intro=" + Layer(introView)
            + " pause=" + Layer(pauseView) + " event=" + (eventSystem == null ? "missing" : Layer(eventSystem.gameObject))
            + " colliders=" + colliders);

        Text[] allTexts = canvas != null ? canvas.GetComponentsInChildren<Text>(true) : new Text[0];
        int noFont = 0;
        foreach (Text text in allTexts) if (text.font == null) noFont++;
        Log(allTexts.Length > 0 && noFont == 0, "S4-A07", "Canvas 全部 Text 字体",
            "数量>0 且全部已注入", "texts=" + allTexts.Length + " noFont=" + noFont);

        TabletView tablet = game != null ? game.tabletView : null;
        bool stacked = tablet != null && introView.transform.parent == tablet.transform.parent
            && pauseView.transform.parent == tablet.transform.parent
            && introView.transform.GetSiblingIndex() > tablet.transform.GetSiblingIndex()
            && pauseView.transform.GetSiblingIndex() > tablet.transform.GetSiblingIndex();
        Log(stacked, "S4-A08", "Intro/Pause 页面排序", "位于 Tablet 之上",
            tablet == null ? "tablet missing" : "tablet=" + tablet.transform.GetSiblingIndex()
            + " intro=" + introView.transform.GetSiblingIndex() + " pause=" + pauseView.transform.GetSiblingIndex());

        int commandCount = Enum.GetValues(typeof(M3UiCommand)).Length;
        Log(commandCount == 5, "S4-A09", "M3UiCommand 命令集", "恰好 5 个既有命令",
            commandCount + "：" + string.Join("/", Enum.GetNames(typeof(M3UiCommand))));
    }

    void CheckPauseMatrix()
    {
        PauseCase("S4-P01", "营业常开", new PauseInputs { started = true, focused = true }, false);
        PauseCase("S4-P02", "开场", new PauseInputs { started = false, focused = true }, true);
        PauseCase("S4-P03", "菜单", new PauseInputs { started = true, menuOpen = true, focused = true }, true);
        PauseCase("S4-P04", "确认页", new PauseInputs { started = true, menuOpen = true, focused = true }, true);
        PauseCase("S4-P05", "平板", new PauseInputs { started = true, tabletOpen = true, focused = true }, true);
        PauseCase("S4-P06", "失焦", new PauseInputs { started = true, focused = false }, true);
        PauseCase("S4-P07", "失焦 + automated", new PauseInputs { started = true, focused = false, automated = true }, false);
        PauseCase("S4-P08", "菜单 + 平板 + 失焦", new PauseInputs {
            started = true, menuOpen = true, tabletOpen = true, focused = false }, true);
    }

    void PauseCase(string id, string input, PauseInputs pause, bool expected)
    {
        bool actual = PauseGate.IsPaused(pause);
        Log(actual == expected, id, input, expected ? "paused=true" : "paused=false",
            "paused=" + Bool(actual) + " inputs=" + PauseInputText(pause));
    }

    void CheckIndependentLayout()
    {
        CheckLayoutView("S4-L01", introView, IntroRects());
        CheckLayoutView("S4-L02", pauseView, PauseRects());
    }

    void CheckLayoutView(string id, ShiftMenuView view, ExpectedRect[] expected)
    {
        int bad = 0;
        var detail = new StringBuilder();
        foreach (ExpectedRect item in expected)
        {
            Transform node = view.transform.Find(item.path);
            var rect = node == null ? null : node as RectTransform;
            bool ok = rect != null;
            if (ok && item.canvasSpace)
            {
                ok = IsStretched(rect);
            }
            else if (ok)
            {
                Rect actual = ActualDesignRect(rect, view.Frame);
                ok = Mathf.Abs(actual.x - item.rect.x) <= 1f
                    && Mathf.Abs(actual.y - item.rect.y) <= 1f
                    && Mathf.Abs(actual.width - item.rect.width) <= 1f
                    && Mathf.Abs(actual.height - item.rect.height) <= 1f;
                if (!ok && bad < 8) detail.Append(item.path).Append(" actual=").Append(actual)
                    .Append(" expect=").Append(item.rect).Append("; ");
            }
            if (!ok)
            {
                bad++;
                if (rect == null && bad < 8) detail.Append(item.path).Append(" missing; ");
            }
        }

        bool frameCentered = view.Frame != null
            && Mathf.Abs(view.Frame.rect.width - 1440f) <= 1f
            && Mathf.Abs(view.Frame.rect.height - 900f) <= 1f
            && Same(view.Frame.anchorMin, new Vector2(.5f, .5f))
            && Same(view.Frame.anchorMax, new Vector2(.5f, .5f))
            && view.Frame.anchoredPosition.sqrMagnitude <= 1f;
        Log(bad == 0 && frameCentered, id, (view.IsIntroPage ? "Intro" : "Pause") + " 独立静态矩形",
            expected.Length + " 项均≤1px，Frame 居中 1440×900",
            "checked=" + expected.Length + " bad=" + bad + " frameCentered=" + frameCentered
            + (detail.Length > 0 ? " " + detail : string.Empty));
    }

    void CheckButtonContract()
    {
        var buttons = new List<Button>();
        if (introView != null) buttons.AddRange(introView.GetComponentsInChildren<Button>(true));
        if (pauseView != null) buttons.AddRange(pauseView.GetComponentsInChildren<Button>(true));

        int bad = 0;
        var detail = new StringBuilder();
        RuntimeAnimatorController first = null;
        bool sourceChecks = true;
        foreach (Button button in buttons)
        {
            Animator animator = button.GetComponent<Animator>();
            RuntimeAnimatorController controller = animator != null ? animator.runtimeAnimatorController : null;
            if (first == null) first = controller;
            Transform label = button.transform.Find(ShiftMenuLayout.Label);
            Text labelText = label != null ? label.GetComponent<Text>() : null;
            bool ok = button.transition == Selectable.Transition.Animation
                && controller != null && controller == first
                && button.targetGraphic != null && button.targetGraphic.raycastTarget
                && labelText != null && labelText.font != null && !labelText.raycastTarget;
            if (!ok)
            {
                bad++;
                if (bad <= 6) detail.Append(button.name).Append(":").Append(button.transition).Append("; ");
            }
        }

        string buttonGuid = AssetDatabase.AssetPathToGUID("Assets/Resources/UI/Button.prefab");
        string introPrefabPath = AssetDatabase.GetAssetPath(Resources.Load<GameObject>(KitchenUi.IntroResource));
        string pausePrefabPath = AssetDatabase.GetAssetPath(Resources.Load<GameObject>(KitchenUi.PauseResource));
        int introSourceRefs = CountGuidReferences(introPrefabPath, buttonGuid);
        int pauseSourceRefs = CountGuidReferences(pausePrefabPath, buttonGuid);
        sourceChecks = !string.IsNullOrEmpty(buttonGuid) && introSourceRefs == 2 && pauseSourceRefs == 5;

        bool fiveTriggers = false;
        string triggerText = "missing controller";
        if (first != null)
        {
            var names = new HashSet<string>();
            for (int i = 0; i < first.animationClips.Length; i++) names.Add(first.animationClips[i].name);
            string[] required = { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" };
            var triggers = new HashSet<string>();
            foreach (Button button in buttons)
            {
                Animator animator = button.GetComponent<Animator>();
                if (animator != null)
                    foreach (AnimatorControllerParameter parameter in animator.parameters)
                        if (parameter.type == AnimatorControllerParameterType.Trigger) triggers.Add(parameter.name);
            }
            bool allRequired = true;
            foreach (string requiredName in required) allRequired &= triggers.Contains(requiredName);
            fiveTriggers = allRequired && first.animationClips.Length == 5;
            triggerText = string.Join("/", names) + " triggers=" + string.Join("/", triggers);
        }

        Log(buttons.Count == 7 && bad == 0 && sourceChecks, "S4-B01", "页面按钮 prefab/Animation",
            "7 个 Button.prefab 实例、Animation、共享 controller、Label 可读",
            "count=" + buttons.Count + " bad=" + bad + " source=" + sourceChecks
            + " buttonRefs=" + introSourceRefs + "+" + pauseSourceRefs
            + " controller=" + (first == null ? "null" : AssetDatabase.GetAssetPath(first)) + " " + detail);
        Log(fiveTriggers, "S4-B02", "ButtonAnim 五状态", "Normal/Highlighted/Pressed/Selected/Disabled",
            triggerText);

        bool introQuitReady = introQuit != null && introQuit.gameObject.activeInHierarchy
            && introQuit.interactable && game.CanDispatch(M3UiCommand.Quit)
            && TopPointerHandlerAt(CenterScreen(introQuit)) == introQuit.gameObject;
        Log(introQuitReady, "S4-B03", "Quit 预检（不点击）", "CanDispatch=true，真实按钮可命中",
            "button=" + Bool(introQuit != null) + " active=" + Bool(introQuit != null && introQuit.gameObject.activeInHierarchy)
            + " interactable=" + Bool(introQuit != null && introQuit.interactable)
            + " canDispatch=" + Bool(game.CanDispatch(M3UiCommand.Quit)));
    }

    void CheckTypography()
    {
        game.model.Reset();
        game.cart.Reset();
        SetPageState(false, false, false, false);
        bool shortState = VisibleTextsValid(introView);
        OrderDef shortOrder = game.model.book.Current;
        Text request = FindText(introView, ShiftMenuLayout.Path(
            ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroRequest));
        bool shortOk = shortState && request != null && Fits(request)
            && request.text.Contains(shortOrder.customer + "想要" + UiText.OrderRequest(shortOrder) + "。");
        Log(shortOk, "S4-T01", "短订单 Intro 文案", "全部可见 Text 有值且无垂直溢出，Request 来自当前单",
            "visible=" + shortState + " " + FitText(request));

        game.model.book.index = 2;
        introView.Refresh();
        Canvas.ForceUpdateCanvases();
        OrderDef longOrder = game.model.book.Current;
        Text longRequest = FindText(introView, ShiftMenuLayout.Path(
            ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroRequest));
        bool longOk = longRequest != null && Fits(longRequest)
            && longRequest.text.Contains("2 份饼")
            && longRequest.text.Contains(longOrder.customer + "想要" + UiText.OrderRequest(longOrder) + "。");
        Log(longOk, "S4-T02", "ORDER-03 双饼 Intro 长文", "完整两饼配方且 preferredHeight≤rect.height",
            longOk ? longRequest.text : FitText(longRequest));

        SetPageState(true, true, false, false);
        bool menuText = VisibleTextsValid(pauseView);
        Log(menuText, "S4-T03", "Pause/Menu 可见 Text", "全部有值且无垂直溢出", VisibleTextSummary(pauseView));

        game.confirmRestart = true;
        pauseView.Refresh();
        Canvas.ForceUpdateCanvases();
        bool confirmText = VisibleTextsValid(pauseView);
        Log(confirmText, "S4-T04", "Pause/Confirm 可见 Text", "全部有值且无垂直溢出", VisibleTextSummary(pauseView));

        game.model.book.Reset();
    }

    System.Collections.IEnumerator CheckClickFlows()
    {
        game.model.Reset();
        game.cart.Reset();
        SetPageState(false, false, false, false);

        int startCount = game.UiCommandsAccepted;
        bool startPreflight = game.CanDispatch(M3UiCommand.StartShift)
            && introStart != null && introStart.interactable && introStart.gameObject.activeInHierarchy;
        bool startClicked = ClickButton(introStart);
        bool startOk = startClicked && game.started && !game.menuOpen
            && game.UiCommandsAccepted == startCount + 1 && game.LastUiCommand == M3UiCommand.StartShift
            && !FrameVisible(introView) && !FrameVisible(pauseView);
        Log(startPreflight && startOk, "S4-C01", "开始营业按钮", "一次 PointerClick 只受理 StartShift 一次",
            "preflight=" + startPreflight + " clicked=" + startClicked + " started=" + game.started
            + " accepted=" + game.UiCommandsAccepted + " last=" + game.LastUiCommand);

        game.started = false;
        introView.Refresh();
        bool introReopened = introView.gameObject.activeInHierarchy && FrameVisible(introView);
        game.started = true;
        introView.Refresh();
        Log(introReopened && introView.gameObject.activeInHierarchy, "S4-C02", "Intro 关闭后可重新显示",
            "组件存活，Frame 可重新激活", "rootAlive=" + introView.gameObject.activeInHierarchy + " reopened=" + introReopened);

        SetPageState(true, true, false, false);
        yield return null;
        Canvas.ForceUpdateCanvases();
        bool menuVisible = FrameVisible(pauseView) && Active(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu))
            && !Active(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm));
        Log(menuVisible && game.Paused && menuResume != null && menuResume.interactable
            && menuRestart != null && menuRestart.interactable,
            "S4-C03", "暂停菜单显示态", "Menu 可见、Confirm 隐藏、Resume/Restart 可用且游戏暂停",
            "visible=" + menuVisible + " paused=" + game.Paused);

        game.model.balance = 777;
        game.model.moneyOnTable = 5;
        game.model.book.index = 1;
        game.model.held = new Item(Kind.CookedPotato);
        game.model.rated = Orders.All[0];
        game.model.reviews.Reset("S4-CANCEL");
        game.model.reviews.Add(new ReviewEntry(
            "S4-CANCEL-R1", "ORDER-01", "Customer01", "测试客人", 5,
            "取消重开不得丢失已读。", "review/S4-CANCEL-R1",
            false, false, false, 10f, 1, new[] { new[] { Ingredient.Potato } }, false));
        game.model.MarkReviewRead("S4-CANCEL-R1");
        game.cart.Reset();
        game.cart.Add(SupplySku.Potato);
        game.pref.lightsOn = !saveLights;
        game.pref.bgmOn = !saveBgm;
        game.pref.musicVolume = 37;

        string dirtyModel = ModelSnapshot(game.model);
        string dirtyCart = CartSnapshot(game.cart);
        string dirtyPref = PrefSnapshot(game.pref);
        int beforeRequest = game.UiCommandsAccepted;
        M3UiCommand beforeRequestCommand = game.LastUiCommand;

        bool requestPreflight = menuRestart != null && menuRestart.interactable && menuRestart.gameObject.activeInHierarchy;
        bool requestClicked = ClickButton(menuRestart);
        yield return null;
        Canvas.ForceUpdateCanvases();
        bool confirmVisible = game.confirmRestart
            && Active(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm))
            && !Active(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu));
        bool staleMenuBlocked = menuResume != null && menuRestart != null && !menuResume.gameObject.activeInHierarchy
            && !menuRestart.gameObject.activeInHierarchy
            && TopPointerHandlerAt(CenterScreen(menuResume)) != menuResume.gameObject
            && TopPointerHandlerAt(CenterScreen(menuRestart)) != menuRestart.gameObject;
        Log(requestPreflight && requestClicked && confirmVisible && staleMenuBlocked
            && game.UiCommandsAccepted == beforeRequest && game.LastUiCommand == beforeRequestCommand,
            "S4-C04", "请求重开与旧按钮遮挡", "进入 Confirm，不增命令次数，隐藏 Menu 按钮不可误点",
            "clicked=" + requestClicked + " confirm=" + confirmVisible + " staleBlocked=" + staleMenuBlocked
            + " accepted=" + game.UiCommandsAccepted + " last=" + game.LastUiCommand + " click=" + lastClickDiagnostic);

        int beforeCancel = game.UiCommandsAccepted;
        bool cancelClicked = ClickButton(confirmCancel);
        bool cancelPreserved = cancelClicked && !game.confirmRestart && FrameVisible(pauseView)
            && Active(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu))
            && !Active(pauseView, ShiftMenuLayout.Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm))
            && dirtyModel == ModelSnapshot(game.model)
            && dirtyCart == CartSnapshot(game.cart)
            && dirtyPref == PrefSnapshot(game.pref)
            && game.UiCommandsAccepted == beforeCancel && game.LastUiCommand == beforeRequestCommand;
        Log(cancelPreserved, "S4-C05", "取消重开", "返回 Menu；模型/钱/已读/购物车/设置不变，命令次数不变",
            "clicked=" + cancelClicked + " model=" + (dirtyModel == ModelSnapshot(game.model))
            + " cart=" + (dirtyCart == CartSnapshot(game.cart)) + " pref=" + (dirtyPref == PrefSnapshot(game.pref))
            + " accepted=" + game.UiCommandsAccepted);

        yield return null;
        Canvas.ForceUpdateCanvases();
        ClickButton(menuRestart);
        yield return null;
        Canvas.ForceUpdateCanvases();
        Vector2 oldConfirmPoint = CenterScreen(confirmConfirm);
        string beforeConfirmModel = ModelSnapshot(game.model);
        string beforeConfirmCart = CartSnapshot(game.cart);
        string beforeConfirmPref = PrefSnapshot(game.pref);
        int beforeConfirm = game.UiCommandsAccepted;
        bool confirmPreflight = confirmConfirm != null && confirmConfirm.interactable
            && confirmCancel != null && confirmCancel.interactable
            && game.CanDispatch(M3UiCommand.ConfirmRestart);
        bool confirmClicked = ClickButton(confirmConfirm);
        bool confirmed = confirmClicked && game.started && !game.menuOpen && !game.confirmRestart
            && game.model.book.index == 0 && game.model.balance == game.settings.initialBalance
            && game.model.moneyOnTable == 0 && game.model.held == null
            && game.model.reviews.Count == 0 && !game.model.HasUnreadReviews
            && !game.model.wash.Running && game.cart.IsEmpty
            && beforeConfirmPref == PrefSnapshot(game.pref)
            && game.UiCommandsAccepted == beforeConfirm + 1
            && game.LastUiCommand == M3UiCommand.ConfirmRestart;
        Log(confirmPreflight && confirmed, "S4-C06", "确认重开按钮",
            "一次 PointerClick 重开模型、清空 cart、保留 pref，命令仅增一次",
            "preflight=" + confirmPreflight + " clicked=" + confirmClicked + " accepted=" + game.UiCommandsAccepted
            + " cartEmpty=" + game.cart.IsEmpty + " prefSame=" + (beforeConfirmPref == PrefSnapshot(game.pref)));

        string afterResetModel = ModelSnapshot(game.model);
        string afterResetCart = CartSnapshot(game.cart);
        int afterConfirm = game.UiCommandsAccepted;
        GameObject staleConfirm = TopPointerHandlerAt(oldConfirmPoint);
        bool secondDispatch = game.DispatchUiCommand(M3UiCommand.ConfirmRestart);
        bool duplicateSafe = staleConfirm != confirmConfirm.gameObject && !secondDispatch
            && beforeConfirmModel != afterResetModel
            && beforeConfirmCart != afterResetCart
            && afterResetModel == ModelSnapshot(game.model)
            && afterResetCart == CartSnapshot(game.cart)
            && game.UiCommandsAccepted == afterConfirm;
        Log(duplicateSafe, "S4-C07", "重复确认", "隐藏按钮不可命中，再次命令拒收，不二次重开",
            "staleHit=" + (staleConfirm == null ? "none" : staleConfirm.name)
            + " secondDispatch=" + secondDispatch + " accepted=" + game.UiCommandsAccepted);

        game.menuOpen = true;
        game.confirmRestart = false;
        pauseView.Refresh();
        Canvas.ForceUpdateCanvases();
        bool pauseReopened = pauseView.gameObject.activeInHierarchy && FrameVisible(pauseView);
        yield return null;
        Canvas.ForceUpdateCanvases();
        Log(pauseReopened, "S4-C08", "Pause 关闭后可重新显示", "根组件存活且 Frame 重新激活",
            "rootAlive=" + pauseView.gameObject.activeInHierarchy + " reopened=" + pauseReopened);

        game.model.balance = 321;
        game.model.book.index = 1;
        game.model.message = "resume-marker";
        game.cart.Reset();
        game.cart.Add(SupplySku.Flour);
        string resumeModel = ModelSnapshot(game.model);
        string resumeCart = CartSnapshot(game.cart);
        int beforeResume = game.UiCommandsAccepted;
        bool resumeClicked = ClickButton(menuResume);
        bool resumed = resumeClicked && !game.menuOpen && !FrameVisible(pauseView)
            && resumeModel == ModelSnapshot(game.model) && resumeCart == CartSnapshot(game.cart)
            && game.UiCommandsAccepted == beforeResume + 1 && game.LastUiCommand == M3UiCommand.ResumeShift;
        Log(resumed, "S4-C09", "继续营业按钮", "只关闭 menuOpen，不清本轮模型/cart，命令仅增一次",
            "clicked=" + resumeClicked + " menuOpen=" + game.menuOpen + " modelSame=" + (resumeModel == ModelSnapshot(game.model))
            + " click=" + lastClickDiagnostic);

        game.menuOpen = true;
        game.confirmRestart = false;
        game.tablet.Open();
        pauseView.Refresh();
        yield return null;
        Canvas.ForceUpdateCanvases();
        int beforeStack = game.UiCommandsAccepted;
        bool menuOverTablet = FrameVisible(pauseView) && game.tablet.IsOpen
            && pauseView.transform.GetSiblingIndex() > game.tabletView.transform.GetSiblingIndex()
            && game.Paused;
        ClickButton(menuRestart);
        yield return null;
        Canvas.ForceUpdateCanvases();
        bool cancelUnderTablet = ClickButton(confirmCancel);
        bool cancelStackOk = cancelUnderTablet && !game.confirmRestart && game.menuOpen && game.tablet.IsOpen
            && game.Paused && game.UiCommandsAccepted == beforeStack;
        yield return null;
        Canvas.ForceUpdateCanvases();
        bool resumeUnderTablet = ClickButton(menuResume);
        bool stackOk = menuOverTablet && cancelStackOk && resumeUnderTablet && !game.menuOpen
            && game.tablet.IsOpen && game.Paused
            && game.UiCommandsAccepted == beforeStack + 1;
        Log(stackOk, "S4-C10", "菜单/确认与平板叠加",
            "Menu 在上；Cancel 只关 Confirm，Resume 只关 Menu，PauseGate 仍由 Tablet 暂停",
            "menuOverTablet=" + menuOverTablet + " cancel=" + cancelStackOk + " resume=" + resumeUnderTablet
            + " tabletOpen=" + game.tablet.IsOpen + " paused=" + game.Paused + " click=" + lastClickDiagnostic);

        game.menuOpen = false;
        game.confirmRestart = false;
        game.tablet.Open();
        PauseInputs beforeFocusStack = game.Inputs;
        string beforeFocusModel = ModelSnapshot(game.model);
        if (game.hudView != null) game.hudView.Refresh(false);
        introView.Refresh();
        pauseView.Refresh();
        bool focusStackSafe = game.tablet.IsOpen && game.started && !game.menuOpen && !game.confirmRestart
            && game.Paused && PauseInputsEqual(beforeFocusStack, game.Inputs)
            && beforeFocusModel == ModelSnapshot(game.model);
        Log(focusStackSafe, "S4-C11", "失焦 + 平板叠加", "UI 不恢复营业，不新增暂停源；Tablet 继续暂停",
            "tablet=" + game.tablet.IsOpen + " started=" + game.started + " menu=" + game.menuOpen
            + " paused=" + game.Paused + " inputsSame=" + PauseInputsEqual(beforeFocusStack, game.Inputs));

        game.tablet.Close();
        yield break;
    }

    void SetPageState(bool started, bool menuOpen, bool confirmRestart, bool tabletOpen)
    {
        game.started = started;
        game.menuOpen = menuOpen;
        game.confirmRestart = confirmRestart;
        if (tabletOpen) game.tablet.Open();
        else game.tablet.Close();
        introView.Refresh();
        pauseView.Refresh();
        Canvas.ForceUpdateCanvases();
    }

    Button FindButton(ShiftMenuView view, string path)
    {
        return view == null ? null : FindComponent<Button>(view, path);
    }

    Text FindText(ShiftMenuView view, string path)
    {
        return view == null ? null : FindComponent<Text>(view, path);
    }

    static T FindComponent<T>(ShiftMenuView view, string path) where T : Component
    {
        Transform node = view.transform.Find(path);
        return node == null ? null : node.GetComponent<T>();
    }

    bool ClickButton(Button button)
    {
        if (button == null || !button.gameObject.activeInHierarchy || !button.interactable)
        {
            lastClickDiagnostic = (button == null ? "null" : button.name)
                + " inactive/interactable=" + (button != null && button.interactable);
            return false;
        }
        Canvas.ForceUpdateCanvases();
        Vector2 point = CenterScreen(button);
        List<RaycastResult> hits = RaycastAt(point);
        lastClickDiagnostic = "depth=" + GraphicDepth(button) + " hits=" + HitDescription(hits);
        if (hits.Count == 0) return false;
        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        if (handler != button.gameObject) return false;
        var data = new PointerEventData(eventSystem)
        {
            position = point,
            button = PointerEventData.InputButton.Left,
            clickCount = 1,
            pointerCurrentRaycast = hits[0],
            pointerPressRaycast = hits[0],
            pointerPress = handler,
        };
        ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
        Canvas.ForceUpdateCanvases();
        return true;
    }

    static int GraphicDepth(Button button)
    {
        return button != null && button.targetGraphic != null ? button.targetGraphic.depth : -1;
    }

    static string HitDescription(List<RaycastResult> hits)
    {
        if (hits == null || hits.Count == 0) return "none";
        var sb = new StringBuilder();
        int count = Mathf.Min(5, hits.Count);
        for (int i = 0; i < count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(hits[i].gameObject.name).Append(':').Append(hits[i].depth);
        }
        return sb.ToString();
    }

    Vector2 CenterScreen(Component component)
    {
        var rect = component != null ? component.transform as RectTransform : null;
        if (rect == null) return Vector2.zero;
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
    }

    List<RaycastResult> RaycastAt(Vector2 point)
    {
        var hits = new List<RaycastResult>();
        if (eventSystem == null) return hits;
        var data = new PointerEventData(eventSystem) { position = point };
        eventSystem.RaycastAll(data, hits);
        return hits;
    }

    GameObject TopPointerHandlerAt(Vector2 point)
    {
        List<RaycastResult> hits = RaycastAt(point);
        if (hits.Count == 0) return null;
        return ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
    }

    bool VisibleTextsValid(ShiftMenuView view)
    {
        Canvas.ForceUpdateCanvases();
        foreach (Text text in view.GetComponentsInChildren<Text>(false))
            if (string.IsNullOrWhiteSpace(text.text) || text.font == null || !Fits(text)) return false;
        return true;
    }

    string VisibleTextSummary(ShiftMenuView view)
    {
        var sb = new StringBuilder();
        foreach (Text text in view.GetComponentsInChildren<Text>(false))
        {
            if (sb.Length > 0) sb.Append(" | ");
            sb.Append(text.name).Append('=').Append(text.text.Replace("\n", " "))
                .Append(" [").Append(text.preferredHeight.ToString("0.#", CultureInfo.InvariantCulture))
                .Append('/').Append(text.rectTransform.rect.height.ToString("0.#", CultureInfo.InvariantCulture)).Append(']');
        }
        return sb.ToString();
    }

    static bool Fits(Text text)
    {
        return text != null && text.rectTransform != null && text.preferredHeight <= text.rectTransform.rect.height + 1f;
    }

    static string FitText(Text text)
    {
        return text == null ? "missing"
            : text.text + " preferred=" + text.preferredHeight.ToString("0.#", CultureInfo.InvariantCulture)
            + " rect=" + text.rectTransform.rect.height.ToString("0.#", CultureInfo.InvariantCulture);
    }

    bool FrameVisible(ShiftMenuView view)
    {
        return view != null && view.Frame != null && view.Frame.gameObject.activeInHierarchy;
    }

    static bool Active(ShiftMenuView view, string path)
    {
        Transform node = view != null ? view.transform.Find(path) : null;
        return node != null && node.gameObject.activeInHierarchy;
    }

    static bool IsStretched(RectTransform rect)
    {
        return rect != null
            && Same(rect.anchorMin, Vector2.zero) && Same(rect.anchorMax, Vector2.one)
            && Vector2.Distance(rect.offsetMin, Vector2.zero) <= 1f
            && Vector2.Distance(rect.offsetMax, Vector2.zero) <= 1f;
    }

    static Rect ActualDesignRect(RectTransform rect, RectTransform frame)
    {
        if (rect == null || frame == null) return Rect.zero;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 local = frame.InverseTransformPoint(corners[i]);
            minX = Mathf.Min(minX, local.x); maxX = Mathf.Max(maxX, local.x);
            minY = Mathf.Min(minY, local.y); maxY = Mathf.Max(maxY, local.y);
        }
        return new Rect(minX + 720f, 450f - maxY, maxX - minX, maxY - minY);
    }

    static ExpectedRect[] IntroRects()
    {
        return new[]
        {
            ER(ShiftMenuLayout.Scrim, 0, 0, 1440, 900, true),
            ER(ShiftMenuLayout.Frame, 0, 0, 1440, 900),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open), 0, 0, 1440, 900),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.CardShadow), 393, 240, 660, 456),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.Card), 390, 236, 660, 456),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroGuestCount), 430, 268, 580, 28),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroTitle), 430, 307, 580, 55),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroRequest), 430, 378, 580, 86),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroControls), 430, 478, 580, 70),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroRecipe), 430, 552, 580, 48),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroStartButton), 430, 615, 350, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroStartButton, ShiftMenuLayout.Label), 430, 615, 350, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroQuitButton), 800, 615, 210, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Open, ShiftMenuLayout.IntroQuitButton, ShiftMenuLayout.Label), 800, 615, 210, 47),
        };
    }

    static ExpectedRect[] PauseRects()
    {
        return new[]
        {
            ER(ShiftMenuLayout.Scrim, 0, 0, 1440, 900, true),
            ER(ShiftMenuLayout.Frame, 0, 0, 1440, 900),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.CardShadow), 483, 248, 480, 407),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Card), 480, 244, 480, 407),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu), 0, 0, 1440, 900),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuTitle), 520, 280, 400, 45),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuBody), 520, 342, 400, 54),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuResumeButton), 520, 421, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuResumeButton, ShiftMenuLayout.Label), 520, 421, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuRestartButton), 520, 485, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuRestartButton, ShiftMenuLayout.Label), 520, 485, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuQuitButton), 520, 549, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Menu, ShiftMenuLayout.MenuQuitButton, ShiftMenuLayout.Label), 520, 549, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm), 0, 0, 1440, 900),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmTitle), 520, 280, 400, 45),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmBody), 520, 350, 400, 85),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmConfirmButton), 520, 457, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmConfirmButton, ShiftMenuLayout.Label), 520, 457, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmCancelButton), 520, 527, 400, 47),
            ER(Path(ShiftMenuLayout.Frame, ShiftMenuLayout.Confirm, ShiftMenuLayout.ConfirmCancelButton, ShiftMenuLayout.Label), 520, 527, 400, 47),
        };
    }

    static ExpectedRect ER(string path, float x, float y, float width, float height, bool canvasSpace = false)
    {
        return new ExpectedRect(path, new Rect(x, y, width, height), canvasSpace);
    }

    static string Path(params string[] parts) { return ShiftMenuLayout.Path(parts); }

    void Log(bool pass, string id, string input, string expect, string actual)
    {
        rows.Add(new Row {
            caseId = id, input = input, expect = expect, actual = actual ?? string.Empty,
            verdict = pass ? "PASS" : "FAIL" });
    }

    void Fail(string id, string input, string expect, string actual)
    {
        Log(false, id, input, expect, actual);
    }

    void Finish()
    {
        if (savedPref && game != null && game.pref != null)
        {
            game.pref.lightsOn = saveLights;
            game.pref.bgmOn = saveBgm;
            game.pref.musicVolume = saveVolume;
        }

        int pass = 0, fail = 0;
        foreach (Row row in rows) { if (row.verdict == "PASS") pass++; else fail++; }
        bool passed = rows.Count > 0 && fail == 0;
        Directory.CreateDirectory(EvidenceDirectory);
        string token = passed ? "M3_S4_CHECKS_PASS" : "M3_S4_CHECKS_FAIL";
        WriteText(pass, fail, token);
        WriteCsv();
        Debug.Log(token + " pass=" + pass + " fail=" + fail + " -> " + EvidenceDirectory);
        SessionState.SetBool("MeowKitchen.S4Passed", passed);
        SessionState.SetBool("MeowKitchen.S4Finished", true);
        EditorApplication.isPlaying = false;
    }

    void WriteText(int pass, int fail, string token)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ADR-001 · S4 Intro / Pause / Restart Confirm 自动验收");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine("OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("Scene: Assets/Scenes/FirstOrder.unity");
        sb.AppendLine("Input suppression: KitchenGame.enabled=false; automated=true non-real-input mode");
        sb.AppendLine("Screenshots/images: NOT_CREATED_BY_S4_B");
        sb.AppendLine("Human mouse acceptance: NOT_JUDGED");
        sb.AppendLine("Human playtest acceptance: NOT_JUDGED");
        sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine();
        foreach (Row row in rows)
            sb.AppendLine(row.verdict + "  " + row.caseId + "  " + row.input + " | expect=" + row.expect + " | actual=" + row.actual);
        sb.AppendLine();
        sb.AppendLine("SUMMARY pass=" + pass + " fail=" + fail);
        sb.AppendLine(token);
        System.IO.File.WriteAllText(System.IO.Path.Combine(EvidenceDirectory, "s4-checks.txt"),
            sb.ToString(), new UTF8Encoding(false));
    }

    void WriteCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("case_id,input,expect,actual,verdict");
        foreach (Row row in rows)
            sb.AppendLine(Csv(row.caseId) + "," + Csv(row.input) + "," + Csv(row.expect) + ","
                + Csv(row.actual) + "," + Csv(row.verdict));
        sb.AppendLine("S4-HUMAN-MOUSE,真实鼠标操作,未判定,需人工,WITHHELD");
        sb.AppendLine("S4-HUMAN-PLAY,真人试玩,未判定,需人工,WITHHELD");
        sb.AppendLine("S4-IMAGES,截图,本轮不生成不读取,NOT_CREATED,WITHHELD");
        System.IO.File.WriteAllText(System.IO.Path.Combine(EvidenceDirectory, "s4-checks.csv"),
            sb.ToString(), new UTF8Encoding(false));
    }

    static int CountGuidReferences(string assetPath, string guid)
    {
        if (string.IsNullOrEmpty(assetPath) || string.IsNullOrEmpty(guid) || !File.Exists(assetPath)) return -1;
        string text = File.ReadAllText(assetPath);
        string sourcePrefix = "m_SourcePrefab:";
        string guidNeedle = "guid: " + guid;
        int count = 0;
        int lineStart = 0;
        while (lineStart < text.Length)
        {
            int lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd < 0) lineEnd = text.Length;
            string line = text.Substring(lineStart, lineEnd - lineStart);
            if (line.Contains(sourcePrefix) && line.Contains(guidNeedle)) count++;
            lineStart = lineEnd + 1;
        }
        return count;
    }

    static string Csv(string value)
    {
        value = value ?? string.Empty;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    static string ModelSnapshot(KitchenModel model)
    {
        if (model == null) return "null";
        string held = model.held == null ? "-" : model.held.kind + ":" + model.held.progress.ToString("0.###", CultureInfo.InvariantCulture);
        return "order=" + model.book.index + " balance=" + model.balance + " money=" + model.moneyOnTable
            + " served=" + model.served + " settled=" + model.settled + " held=" + held
            + " reviews=" + model.reviews.Count + " unread=" + model.HasUnreadReviews
            + " wash=" + model.wash.Running + " message=" + model.message;
    }

    static string CartSnapshot(TabletCart cart)
    {
        if (cart == null) return "null";
        var sb = new StringBuilder();
        foreach (SupplySku sku in Enum.GetValues(typeof(SupplySku)))
            sb.Append(sku).Append('=').Append(cart.PacksOf(sku)).Append(';');
        return sb.ToString();
    }

    static string PrefSnapshot(LocalSettings pref)
    {
        return pref == null ? "null" : pref.lightsOn + "/" + pref.bgmOn + "/" + pref.musicVolume;
    }

    static bool PauseInputsEqual(PauseInputs a, PauseInputs b)
    {
        return a.started == b.started && a.menuOpen == b.menuOpen && a.tabletOpen == b.tabletOpen
            && a.focused == b.focused && a.automated == b.automated;
    }

    static string PauseInputText(PauseInputs p)
    {
        return "started=" + p.started + " menu=" + p.menuOpen + " tablet=" + p.tabletOpen
            + " focused=" + p.focused + " automated=" + p.automated;
    }

    static bool Same(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.x - b.x) <= .001f && Mathf.Abs(a.y - b.y) <= .001f;
    }

    static string Bool(bool value) { return value ? "true" : "false"; }

    static string Layer(Component component)
    {
        return component == null ? "missing" : component.gameObject.layer + ":" + LayerMask.LayerToName(component.gameObject.layer);
    }

    static string Layer(GameObject go)
    {
        return go == null ? "missing" : go.layer + ":" + LayerMask.LayerToName(go.layer);
    }
}
#endif
