using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// M3-D3 Play Mode 验收入口。打开真实 M3Main，进入 Play 后以当前 83/A1/A2 缺件事实
/// 为基础，用隔离的合成前置验证日流、结束页、按钮回调、七态 Replay 与跨轮评价缓存。
/// 本入口不保存场景、不改 BuildSettings、不做截图、不写正式美术、不新增 Runtime 探针。
/// 合成对象只作 fixture；V5/V6/V7 与 D4/D5 未实现部分保持 NOT_EXECUTED。
/// </summary>
public static class M3D3PlayChecks
{
    public const string M3MainScenePath = "Assets/Scenes/M3Main.unity";
    const string StartedKey = "MeowKitchen.M3D3Play.Started";
    const string FinishedKey = "MeowKitchen.M3D3Play.Finished";
    const string PassedKey = "MeowKitchen.M3D3Play.Passed";
    const string EvidenceKey = "MeowKitchen.M3D3Play.Evidence";
    const int ReadyFrameLimit = 900;
    const int StableFramesAfterBind = 3;
    const int DestroyWaitFrames = 2;

    public sealed class CheckRow
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    public sealed class Result
    {
        public string status = "RUNNING";
        public string checkType = "CONTRACT_FIXTURE";
        public bool synthetic_prerequisites = true;
        public string v5 = "NOT_EXECUTED";
        public string v6 = "NOT_EXECUTED";
        public string v7 = "NOT_EXECUTED";
        public string scenePath = "";
        public string evidenceDirectory = "";
        public string unity = "";
        public string startedAt = "";
        public string finishedAt = "";
        public string formalIssues = "";
        public string a2Issues = "";
        public string syntheticFixtures = "";
        public string notes = "自动化合同检查；合成餐品/合成根/started=true 仅作 fixture，不代表正式美术或 V5/V6/V7 通过。D4/D5 未实现，仅验证 RoundResetCompleted 事实接口。";
        public bool passed;
        public List<CheckRow> cases = new List<CheckRow>();
        public List<string> issues = new List<string>();
    }

    static Result result;
    static KitchenGame game;
    static KitchenWorld world;
    static EndShiftView endView;
    static int enteredPlayFrame = -1;
    static int readySinceFrame = -1;
    static int lastFrame = -1;
    static int stage;
    static int stageFrame;
    static bool finishing;

    static KitchenModel originalModel;
    static GameObject originalPlayerRoot;
    static Transform originalCat;
    static CharacterController originalController;
    static Transform[] originalRoots;
    static LocalSettings prefFixture;
    static MemoryStore storeFixture;
    static readonly List<string> syntheticNotes = new List<string>();
    static readonly List<GameObject> pendingDestroy = new List<GameObject>();
    static readonly List<RoundResetFacts> resetFacts = new List<RoundResetFacts>();

    public static void Run() { RunCore(); }

    static void RunCore()
    {
        if (Application.isPlaying)
        {
            FailSetup("请先退出 Play Mode，再运行 M3-D3 Play 检查。");
            return;
        }

        string dir = EvidenceDirectory();
        Directory.CreateDirectory(dir);
        result = NewResult(dir);
        game = null; world = null; endView = null;
        enteredPlayFrame = -1; readySinceFrame = -1; lastFrame = -1;
        stage = 0; stageFrame = 0; finishing = false;
        pendingDestroy.Clear();
        syntheticNotes.Clear();
        resetFacts.Clear();
        SaveResult(result);

        EditorApplication.update -= Tick;
        SessionState.SetBool(StartedKey, false);
        SessionState.SetBool(FinishedKey, false);
        SessionState.SetBool(PassedKey, false);
        SessionState.SetString(EvidenceKey, dir);

        if (!File.Exists(M3MainScenePath))
        {
            FailSetup("真实 M3Main 场景不存在：" + M3MainScenePath);
            return;
        }

        try
        {
            EditorSceneManager.OpenScene(M3MainScenePath, OpenSceneMode.Single);
            KitchenGame[] games = UnityEngine.Object.FindObjectsOfType<KitchenGame>();
            if (games.Length != 1)
            {
                FailSetup("M3Main 中 KitchenGame 数量应为 1，实际 " + games.Length + "。");
                return;
            }
            if (!games[0].formalWorld)
            {
                FailSetup("M3Main 的 KitchenGame.formalWorld 应为 true。");
                return;
            }

            SessionState.SetBool(StartedKey, true);
            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            FailSetup("M3-D3 Play 检查准备失败：" + error);
        }
    }

    [InitializeOnLoadMethod]
    static void RestoreHook()
    {
        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            if (!SessionState.GetBool(StartedKey, false)) return;
            EnsureResult();
            finishing = false;
            stage = 0;
            stageFrame = 0;
            enteredPlayFrame = Time.frameCount;
            readySinceFrame = -1;
            lastFrame = enteredPlayFrame;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return;
        }

        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.update -= Tick;
        if (!SessionState.GetBool(StartedKey, false)) return;
        if (!SessionState.GetBool(FinishedKey, false)) return;

        bool passed = SessionState.GetBool(PassedKey, false);
        SessionState.SetBool(StartedKey, false);
        EditorApplication.playModeStateChanged -= OnPlayState;
        Debug.Log("M3_D3_PLAY_CHECKS_EXIT " + (passed ? "PASS" : "FAIL"));
        EditorApplication.Exit(passed ? 0 : 1);
    }

    static void Tick()
    {
        if (finishing) return;
        if (!EditorApplication.isPlaying) return;

        if (game == null)
        {
            KitchenGame[] games = UnityEngine.Object.FindObjectsOfType<KitchenGame>();
            if (games.Length > 1)
            {
                Finish(false, "Play Mode 中存在多份 KitchenGame：" + games.Length + "。");
                return;
            }
            if (games.Length == 1) game = games[0];
        }

        if (game == null)
        {
            if (enteredPlayFrame >= 0 && Time.frameCount - enteredPlayFrame > ReadyFrameLimit)
                Finish(false, "超时：Play Mode 中找不到 KitchenGame。");
            return;
        }

        if (stage == 0)
        {
            endView = game.endShiftView;
            bool ready = endView != null && endView.Owner == game
                         && game.tabletView != null && game.catSelectionView != null;
            if (!ready)
            {
                readySinceFrame = -1;
                if (enteredPlayFrame >= 0 && Time.frameCount - enteredPlayFrame > ReadyFrameLimit)
                    Finish(false, "超时：结束页/平板/选猫页未绑定当前游戏。");
                return;
            }

            if (readySinceFrame < 0) readySinceFrame = Time.frameCount;
            if (Time.frameCount - readySinceFrame < StableFramesAfterBind) return;
            if (Time.frameCount <= lastFrame) return;
            lastFrame = Time.frameCount;

            try
            {
                RunChecks();
                stage = 1;
                stageFrame = Time.frameCount;
            }
            catch (Exception error)
            {
                Finish(false, "检查执行异常：" + error);
            }
            return;
        }

        if (stage == 1)
        {
            if (Time.frameCount - stageFrame < DestroyWaitFrames) return;
            try { VerifyDeferredDestroy(); }
            catch (Exception error) { AddCase("CLEANUP-02", "等待帧后复核 Destroy", "旧对象 inactive/null", "异常：" + error.Message, false); }
            Finish(result.issues.Count == 0, null);
        }
    }

    static void RunChecks()
    {
        result.unity = Application.unityVersion;
        result.scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        result.formalIssues = game.FormalIssues == null ? "0" : game.FormalIssues.Length.ToString();
        result.a2Issues = endView.DeliveryIssues == null ? "0" : endView.DeliveryIssues.Count.ToString();

        // 1. 入口事实：不把缺件当正式通过。
        AddCase("ENTRY-01", "EnteredPlayMode 后读取活动场景", M3MainScenePath,
            result.scenePath, result.scenePath == M3MainScenePath);

        KitchenGame[] games = UnityEngine.Object.FindObjectsOfType<KitchenGame>();
        bool oneGame = games.Length == 1 && games[0] == game;
        AddCase("ENTRY-02", "真实场景中的 KitchenGame 数量与 formal/economy", "1; formalWorld=true; EconomyEnabled=true",
            "count=" + games.Length + "; formalWorld=" + Bool(game.formalWorld)
            + "; economy=" + Bool(game.model != null && game.model.EconomyEnabled), oneGame && game.formalWorld && game.model != null && game.model.EconomyEnabled);

        Canvas rootCanvas = null;
        int rootCanvasCount = 0;
        Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || !canvas.isRootCanvas) continue;
            rootCanvasCount++;
            rootCanvas = canvas;
        }
        AddCase("ENTRY-03", "场景运行时 Canvas 数量", "唯一 root Canvas", "rootCanvas=" + rootCanvasCount,
            rootCanvasCount == 1 && endView.Canvas == rootCanvas);

        AddCase("ENTRY-04", "结束页绑定", "Owner==game; Canvas==唯一 Canvas; Scaler!=null",
            "owner=" + Bool(endView.Owner == game) + "; canvas=" + Bool(endView.Canvas == rootCanvas)
            + "; scaler=" + Bool(endView.Scaler != null),
            endView.Owner == game && endView.Canvas == rootCanvas && endView.Scaler != null);

        AddCase("ENTRY-05", "A2 缺件时的 PresentationReady", "PresentationReady=false; deliveryIssues>0",
            "ready=" + Bool(endView.PresentationReady) + "; issues=" + result.a2Issues
            + "; formalIssues=" + result.formalIssues,
            !endView.PresentationReady && endView.DeliveryIssues != null && endView.DeliveryIssues.Count > 0);

        bool initialModal = game.CurrentDayPhase == DayPhase.SelectCat && game.M3ModalOpen
                            && game.PlayerSelectionOpen && !game.started
                            && !game.ConfirmedPlayerId.HasValue && game.PlayerStartsAccepted == 0;
        float initialDt = PauseGate.BusinessDelta(1f, game.Paused);
        AddCase("ENTRY-06", "初始选猫模态与营业 dt", "SelectCat; M3ModalOpen=true; started=false; Paused=true; businessDt=0",
            "phase=" + game.CurrentDayPhase + "; modal=" + Bool(game.M3ModalOpen)
            + "; started=" + Bool(game.started) + "; paused=" + Bool(game.Paused)
            + "; dt=" + Float(initialDt) + "; accepted=" + game.PlayerStartsAccepted,
            initialModal && game.Paused && initialDt == 0f);

        // 2. 合成 fixture：automated 只阻止 Update；started 仅用于绕过开局确认，不代表正式资源就绪。
        game.automated = true;
        storeFixture = new MemoryStore();
        prefFixture = new LocalSettings(storeFixture);
        prefFixture.lightsOn = false;
        prefFixture.bgmOn = false;
        prefFixture.musicVolume = 35;
        game.pref = prefFixture;

        world = game.world;
        EnsureRuntimeFixtures();
        originalModel = game.model;
        originalPlayerRoot = world == null ? null : world.formalPlayerRoot;
        originalCat = world == null ? null : world.cat;
        originalController = world == null ? null : world.formalController;
        originalRoots = DynamicRoots();
        result.syntheticFixtures = syntheticNotes.Count == 0 ? "none" : string.Join("; ", syntheticNotes.ToArray());

        game.RoundResetCompleted += OnRoundResetCompleted;

        RunDayFlowChecks();
        RunEndViewChecks();
        RunReplayStateChecks();
        RunCacheChecks();
        RunGateAndRestartChecks();

        AddCase("META-01", "未实现范围", "V5/V6/V7=NOT_EXECUTED; D4/D5 不声称已清队列",
            "V5=NOT_EXECUTED; V6=NOT_EXECUTED; V7=NOT_EXECUTED; D4/D5 仅事件接口", true);
        AddCase("META-02", "合成边界", "83/A1/A2 缺件不能算正式美术通过",
            "formalIssues=" + result.formalIssues + "; a2Issues=" + result.a2Issues
            + "; synthetic=" + result.syntheticFixtures + "; automated=true", true);
    }

    static void EnsureRuntimeFixtures()
    {
        if (world == null) return;
        Transform worldParent = world.transform;

        if (world.cat == null)
        {
            GameObject player = world.formalPlayerRoot;
            if (player == null)
            {
                player = new GameObject("M3D3 synthetic player root");
                player.transform.SetParent(worldParent, false);
                syntheticNotes.Add("world.cat/formalPlayerRoot");
            }
            world.formalPlayerRoot = player;
            world.cat = player.transform;
        }
        if (world.formalPlayerRoot == null)
        {
            world.formalPlayerRoot = world.cat.gameObject;
            syntheticNotes.Add("formalPlayerRoot<-cat.gameObject");
        }
        if (world.formalController == null)
        {
            CharacterController cc = world.formalPlayerRoot.GetComponent<CharacterController>();
            if (cc == null) cc = world.formalPlayerRoot.AddComponent<CharacterController>();
            world.formalController = cc;
            syntheticNotes.Add("formalController");
        }

        world.viewRoot = EnsureRoot(world.viewRoot, "viewRoot", worldParent);
        world.heldAnchor = EnsureRoot(world.heldAnchor, "heldAnchor", worldParent);
        world.foodRoot = EnsureRoot(world.foodRoot, "foodRoot", worldParent);
        world.washRoot = EnsureRoot(world.washRoot, "washRoot", worldParent);
        world.formalEffectRoot = EnsureRoot(world.formalEffectRoot, "formalEffectRoot", worldParent);
        world.formalSupplyRoot = EnsureRoot(world.formalSupplyRoot, "formalSupplyRoot", worldParent);
        world.formalPaymentRoot = EnsureRoot(world.formalPaymentRoot, "formalPaymentRoot", worldParent);
    }

    static Transform EnsureRoot(Transform current, string name, Transform parent)
    {
        if (current != null) return current;
        var go = new GameObject("M3D3 synthetic " + name);
        go.transform.SetParent(parent, false);
        syntheticNotes.Add(name);
        return go.transform;
    }

    static Transform[] DynamicRoots()
    {
        if (world == null) return new Transform[0];
        return new[]
        {
            world.viewRoot, world.heldAnchor, world.foodRoot, world.washRoot,
            world.formalEffectRoot, world.formalSupplyRoot, world.formalPaymentRoot
        };
    }

    static void RunDayFlowChecks()
    {
        KitchenModel model = game.model;
        game.started = true;
        game.menuOpen = false;
        game.confirmRestart = false;
        game.tablet.Close();
        endView.Refresh();

        AddCase("DAY-00", "合成开局 fixture 后日流入口", "Playing; M3ModalOpen=false",
            "phase=" + game.CurrentDayPhase + "; modal=" + Bool(game.M3ModalOpen) + "; started=true(synthetic)",
            game.CurrentDayPhase == DayPhase.Playing && !game.M3ModalOpen);

        // 第一单：真实 Press(Delivery) 交付 + 收款。
        bool d1 = DeliverCurrentOrder(model);
        bool p1 = model.moneyOnTable == 100 && game.CurrentDayPhase == DayPhase.Playing && model.held == null;
        AddCase("DAY-01A", "真实 model.Press(Spot.Delivery) 交付 ORDER-01", "accepted; moneyOnTable=100; Phase=Playing; 交付盘随餐走",
            "accepted=" + Bool(d1) + "; money=" + model.moneyOnTable + "; phase=" + game.CurrentDayPhase
            + "; held=" + ItemText(model.held) + "; plateReused=" + Bool(ReferencesItem(model, lastDeliveredPlate)), p1 && !ReferencesItem(model, lastDeliveredPlate));

        bool pay1 = model.Press(Spot.Delivery);
        int bal1 = model.balance;
        AddCase("DAY-01B", "空手收第一单款", "balance=300; book.index=1; Phase=Playing",
            "accepted=" + Bool(pay1) + "; balance=" + bal1 + "; index=" + model.book.index + "; phase=" + game.CurrentDayPhase,
            pay1 && bal1 == 300 && model.book.index == 1 && game.CurrentDayPhase == DayPhase.Playing);

        bool d2 = DeliverCurrentOrder(model);
        AddCase("DAY-02A", "真实 Press(Delivery) 交付 ORDER-02", "accepted; moneyOnTable=160; Phase=Playing",
            "accepted=" + Bool(d2) + "; money=" + model.moneyOnTable + "; phase=" + game.CurrentDayPhase,
            d2 && model.moneyOnTable == 160 && game.CurrentDayPhase == DayPhase.Playing);

        bool pay2 = model.Press(Spot.Delivery);
        int bal2 = model.balance;
        AddCase("DAY-02B", "空手收第二单款", "balance=460; book.index=2; Phase=Playing",
            "accepted=" + Bool(pay2) + "; balance=" + bal2 + "; index=" + model.book.index + "; phase=" + game.CurrentDayPhase,
            pay2 && bal2 == 460 && model.book.index == 2 && game.CurrentDayPhase == DayPhase.Playing);

        bool d3 = DeliverCurrentOrder(model);
        endView.Refresh();
        AddCase("DAY-03A", "第三单交付、末款未收", "accepted; AwaitFinalMoney; ranking=999; M3ModalOpen=false; TXT-END-01 逐字",
            "accepted=" + Bool(d3) + "; phase=" + game.CurrentDayPhase + "; ranking=" + model.ranking
            + "; money=" + model.moneyOnTable + "; modal=" + Bool(game.M3ModalOpen)
            + "; msg=" + game.DayEndMessage,
            d3 && game.CurrentDayPhase == DayPhase.AwaitFinalMoney && model.ranking == 999
            && !game.M3ModalOpen && game.DayEndMessage == DayFlowState.EndUnpaidText
            && AnyTextEquals(endView.gameObject, DayFlowState.EndUnpaidText));

        string rayDetail;
        bool rayOk = AwaitDoesNotBlockRaycasts(out rayDetail);
        AddCase("DAY-03B", "末款未收提示不挡出餐口射线", "AwaitPanel Graphics raycast=false; CanvasGroup blocksRaycasts=false",
            rayDetail + "; formalPage=" + Bool(endView.FormalPageInstalled), rayOk);

        bool pay3 = model.Press(Spot.Delivery);
        endView.Refresh();
        string paid = DayFlowState.FormatPaidText(game.ShopDisplayName);
        string rank = DayFlowState.FormatRankText(999, game.ShopDisplayName);
        float endDt = PauseGate.BusinessDelta(1f, game.Paused);
        AddCase("DAY-03C", "末款收后 EndOptions 与模态暂停", "balance=700; book.Done; EndOptions; M3ModalOpen=true; paused; dt=0",
            "accepted=" + Bool(pay3) + "; balance=" + model.balance + "; done=" + Bool(model.book.Done)
            + "; phase=" + game.CurrentDayPhase + "; modal=" + Bool(game.M3ModalOpen)
            + "; paused=" + Bool(game.Paused) + "; dt=" + Float(endDt),
            pay3 && model.balance == 700 && model.book.Done && game.CurrentDayPhase == DayPhase.EndOptions
            && game.M3ModalOpen && game.Paused && endDt == 0f);

        AddCase("DAY-03D", "TXT-END-02/03 逐字与 EndView.Refresh 映射", "DayEndMessage/DayRankMessage 和结束页 Text 均逐字一致",
            "paid=" + paid + "; rank=" + rank + "; viewVisible=" + Bool(endView.IsVisible)
            + "; viewPaid=" + Bool(AnyTextEquals(endView.gameObject, paid))
            + "; viewRank=" + Bool(AnyTextEquals(endView.gameObject, rank)),
            game.DayEndMessage == paid && game.DayRankMessage == rank
            && AnyTextEquals(endView.gameObject, paid) && AnyTextEquals(endView.gameObject, rank)
            && endView.IsVisible && endView.VisiblePhase == DayPhase.EndOptions);

        int beforeRepeat = model.balance;
        int indexBeforeRepeat = model.book.index;
        bool repeat = model.Press(Spot.Delivery);
        AddCase("DAY-04", "重复收款 / 无第四客", "再次 Press=false; balance 不变; book.Done 保持",
            "accepted=" + Bool(repeat) + "; balance=" + model.balance + "; index=" + model.book.index,
            !repeat && model.balance == beforeRepeat && model.book.index == indexBeforeRepeat && model.book.Done);
    }

    static Item lastDeliveredPlate;

    static bool DeliverCurrentOrder(KitchenModel model)
    {
        // 收款后必须先空手在出餐口接待下一位客人（settled 态），再构真实盘交付。
        // 用独立项接收返回值：当 book.Done 时 Press 会拒收，不能把真实盘盖成 true。
        if (model.settled && !model.book.Done && !model.Press(Spot.Delivery)) return false;
        OrderDef order = model.book.Current;
        if (order == null) return false;
        var plate = new Item(Kind.Plate);
        for (int i = 0; i < order.cakes.Length; i++)
        {
            var cake = new Item(Kind.FoldedCake);
            Ingredient[] recipe = order.cakes[i];
            if (recipe != null)
                for (int k = 0; k < recipe.Length; k++) cake.contents.Add(recipe[k]);
            plate.cakes.Add(cake);
        }
        model.held = plate;
        lastDeliveredPlate = plate;
        return model.Press(Spot.Delivery);
    }

    static void RunEndViewChecks()
    {
        Button reviews = FindActiveButton(endView.transform, "ReviewsButton");
        Button ranking = FindActiveButton(endView.transform, "RankingButton");
        Button replay = FindActiveButton(endView.transform, "ReplayButton");
        Button quit = FindActiveButton(endView.transform, "QuitButton");
        AddCase("END-00", "只在 EndView 子树找四按钮", "Reviews/Ranking/Replay/Quit 各 1 个且 active",
            "reviews=" + Bool(reviews != null) + "; ranking=" + Bool(ranking != null)
            + "; replay=" + Bool(replay != null) + "; quit=" + Bool(quit != null),
            reviews != null && ranking != null && replay != null && quit != null);

        // 评价只导航，不直接标已读。
        bool unreadBefore = game.model.reviews.HasUnread;
        if (reviews != null) reviews.onClick.Invoke();
        bool navOnly = game.tablet.IsOpen && game.tablet.Current == TabletApp.Reviews
                       && game.model.reviews.HasUnread && !endView.IsVisible;
        AddCase("END-01", "invoke ReviewsButton", "平板打开评价页；未读仍在；结束页让位",
            "tablet=" + Bool(game.tablet.IsOpen) + "; app=" + game.tablet.Current
            + "; unreadBefore=" + Bool(unreadBefore) + "; unreadAfter=" + Bool(game.model.reviews.HasUnread)
            + "; endVisible=" + Bool(endView.IsVisible), navOnly);

        game.tabletView.Refresh(true);
        List<string> ids = RowIds(game.tabletView);
        AddCase("END-01B", "平板按真实评价建行", "ReviewRowCount=3; rowIds 均属当前回合",
            "rows=" + game.tabletView.ReviewRowCount + "; ids=" + Join(ids) + "; round=" + game.model.reviews.RoundId,
            game.tabletView.ReviewRowCount == 3 && ids.Count == 3 && AllStartWith(ids, game.model.reviews.RoundId + "-"));

        game.tablet.Close();
        game.tabletView.Refresh(false);
        endView.Refresh();
        AddCase("END-01C", "关闭平板后结束页恢复", "IsVisible=true; EndOptions; 仍暂停",
            "visible=" + Bool(endView.IsVisible) + "; phase=" + endView.VisiblePhase + "; paused=" + Bool(game.Paused),
            endView.IsVisible && endView.VisiblePhase == DayPhase.EndOptions && game.Paused);

        if (ranking != null) ranking.onClick.Invoke();
        AddCase("END-02", "invoke RankingButton", "平板打开排行；不标已读；结束页让位",
            "tablet=" + Bool(game.tablet.IsOpen) + "; app=" + game.tablet.Current
            + "; unread=" + Bool(game.model.reviews.HasUnread) + "; endVisible=" + Bool(endView.IsVisible),
            game.tablet.IsOpen && game.tablet.Current == TabletApp.Ranking
            && game.model.reviews.HasUnread && !endView.IsVisible);
        game.tablet.Close();
        game.tabletView.Refresh(false);
        endView.Refresh();
        AddCase("END-02B", "关闭排行后结束页恢复", "IsVisible=true; paused=true",
            "visible=" + Bool(endView.IsVisible) + "; paused=" + Bool(game.Paused),
            endView.IsVisible && game.Paused);

        // 当前 83/A1/A2 缺件，FormalBlocked=true：请求重开确认必须被正式门拒收且无副作用。
        game.menuOpen = true;
        endView.Refresh();
        bool menuHidden = !endView.IsVisible;
        string beforeRequest = ModelFacts(game.model);
        bool requested = game.RequestRestartConfirmation();
        endView.Refresh();
        string afterRequest = ModelFacts(game.model);
        AddCase("END-03", "FormalBlocked 下请求重开确认被拒收", "requested=false; confirm=false; menuOpen=true; 结束页隐藏; 模型不变",
            "formalBlocked=" + Bool(game.FormalBlocked) + "; menuHidden=" + Bool(menuHidden)
            + "; requested=" + Bool(requested) + "; confirm=" + Bool(game.confirmRestart)
            + "; menuOpen=" + Bool(game.menuOpen) + "; endVisible=" + Bool(endView.IsVisible)
            + "; modelSame=" + Bool(beforeRequest == afterRequest),
            game.FormalBlocked && menuHidden && !requested && !game.confirmRestart
            && game.menuOpen && !endView.IsVisible && beforeRequest == afterRequest);

        // 合成确认态：只验证结束页让位与 Cancel，不伪造正式确认成功。
        SetField(game, "confirmRestart", true);
        endView.Refresh();
        bool confirmHidden = game.confirmRestart && !endView.IsVisible;
        string modelBeforeCancel = ModelFacts(game.model);
        bool cancelled = game.CancelRestartConfirmation();
        string modelAfterCancel = ModelFacts(game.model);
        AddCase("END-03B", "合成 confirmRestart 让位与 Cancel", "synthetic=true; endHidden; cancelled=true; confirm=false; menuOpen=true; 模型不变",
            "synthetic=true; confirmHidden=" + Bool(confirmHidden) + "; cancelled=" + Bool(cancelled)
            + "; confirm=" + Bool(game.confirmRestart) + "; menuOpen=" + Bool(game.menuOpen)
            + "; modelSame=" + Bool(modelBeforeCancel == modelAfterCancel),
            confirmHidden && cancelled && !game.confirmRestart && game.menuOpen
            && modelBeforeCancel == modelAfterCancel);

        // 成功 ConfirmRestart 只做源码合同；FormalBlocked 下实际派发必须拒收。
        string commandsPath = Path.Combine(Application.dataPath, "Scripts/KitchenGame.Commands.cs");
        bool contractOk = false;
        string contractDetail = "missing=" + commandsPath;
        if (File.Exists(commandsPath))
        {
            string commandsSource = File.ReadAllText(commandsPath, new UTF8Encoding(false));
            int confirmCase = commandsSource.IndexOf("case M3UiCommand.ConfirmRestart:", StringComparison.Ordinal);
            int replayCall = commandsSource.IndexOf("if (!Replay()) return false;", StringComparison.Ordinal);
            int quitCase = commandsSource.IndexOf("case M3UiCommand.Quit:", StringComparison.Ordinal);
            int legacyBranch = commandsSource.IndexOf("else RestartLegacy();", StringComparison.Ordinal);
            contractOk = confirmCase >= 0 && replayCall > confirmCase && quitCase > replayCall
                         && legacyBranch > replayCall;
            contractDetail = "confirmCase=" + confirmCase + "; replayCall=" + replayCall
                             + "; quitCase=" + quitCase + "; legacyBranch=" + legacyBranch;
        }
        string beforeConfirm = ModelFacts(game.model);
        bool confirmDispatched = game.DispatchUiCommand(M3UiCommand.ConfirmRestart);
        string afterConfirm = ModelFacts(game.model);
        AddCase("END-03D", "ConfirmRestart 源码合同与 FormalBlocked 拒收", "Commands.cs: ConfirmRestart->Replay; dispatch=false; 模型不变; 成功路径待正式资源实跑",
            contractDetail + "; dispatch=" + Bool(confirmDispatched)
            + "; canDispatch=" + Bool(game.CanDispatch(M3UiCommand.ConfirmRestart))
            + "; modelSame=" + Bool(beforeConfirm == afterConfirm),
            contractOk && !confirmDispatched && !game.CanDispatch(M3UiCommand.ConfirmRestart)
            && beforeConfirm == afterConfirm);

        game.menuOpen = false;
        endView.Refresh();
        AddCase("END-03C", "确认取消后恢复结束页", "IsVisible=true; EndOptions",
            "visible=" + Bool(endView.IsVisible) + "; phase=" + endView.VisiblePhase,
            endView.IsVisible && endView.VisiblePhase == DayPhase.EndOptions);

        bool canQuit = game.CanDispatch(M3UiCommand.Quit);
        bool quitBound = quit != null && quit.interactable && HasRuntimeListener(quit.onClick, "OnQuitClicked", typeof(EndShiftView));
        AddCase("END-04", "Quit 只查 CanDispatch 与绑定，不 invoke", "CanDispatch=true; 按钮可交互; listener->EndShiftView.OnQuitClicked",
            "canDispatch=" + Bool(canQuit) + "; interactable=" + Bool(quit != null && quit.interactable)
            + "; listenerBound=" + Bool(quitBound), canQuit && quitBound);

        if (replay != null) replay.onClick.Invoke();
        AddCase("END-05", "invoke ReplayButton 真实回调", "Phase=SelectCat; started=false; RoundResetCompleted 触发",
            "phase=" + game.CurrentDayPhase + "; started=" + Bool(game.started)
            + "; resets=" + resetFacts.Count,
            game.CurrentDayPhase == DayPhase.SelectCat && !game.started);
    }

    static void RunReplayStateChecks()
    {
        string[] names =
        {
            "持物+地饼", "洗碗中", "锅火", "待收箱", "未读评价", "末款未收", "结束页"
        };
        for (int state = 1; state <= 7; state++)
        {
            game.started = true;
            game.menuOpen = false;
            game.confirmRestart = false;
            game.pref = prefFixture;
            AddVisualFixtures();
            string prereq;
            bool prepared = PrepareReplayState(state, out prereq);
            AddCase("RS" + state + "-PRE", "第七态前置 " + names[state - 1], "前置事实成立",
                prereq + "; synthetic=true", prepared);

            PerturbBeforeReplay();
            bool accepted = game.Replay();
            AddCase("RS" + state + "-CALL", "实际 game.Replay() " + names[state - 1], "返回 true",
                "returned=" + Bool(accepted) + "; phase=" + game.CurrentDayPhase, accepted);

            if (!accepted)
            {
                AddCase("RS" + state + "-RESET", "Replay 后基线", "SelectCat 与完整基线",
                    "Replay rejected; no reset", false);
                continue;
            }

            string failures = BaselineFailures();
            AddCase("RS" + state + "-RESET", "Replay 后完整基线", "SelectCat; 200/8/4/0; 五锁; 0评0榜0钱; 手锅地物动态清; 输入/平板/菜单/购物车清",
                failures.Length == 0 ? BaselineFacts() : failures, failures.Length == 0);
            string keep = RetainedFacts();
            AddCase("RS" + state + "-KEEP", "Replay 保留对象与设置", "同 model/world/root/CC; pref 同 MemoryStore; 人物/镜头复位",
                keep, keep.StartsWith("OK", StringComparison.Ordinal));
        }
    }

    static bool PrepareReplayState(int state, out string actual)
    {
        KitchenModel model = game.model;
        switch (state)
        {
            case 1:
            {
                var held = new Item(Kind.Plate);
                var floorItem = new Item(Kind.FoldedCake);
                model.held = held;
                var go = new GameObject("M3D3 synthetic floor item");
                go.transform.SetParent(game.transform, false);
                var floor = go.AddComponent<FloorTarget>();
                floor.item = floorItem;
                List<FloorTarget> floors = FloorList(game);
                floors.Add(floor);
                model.onFloor.Add(floorItem);
                pendingDestroy.Add(go);
                actual = "held=" + ItemText(model.held) + "; onFloor=" + model.onFloor.Count
                         + "; floorItems=" + floors.Count + "; distinct="
                         + Bool(!ReferenceEquals(model.held, floorItem));
                return model.held != null && floors.Count == 1 && model.onFloor.Count == 1
                       && ReferenceEquals(model.onFloor[0], floorItem)
                       && ReferenceEquals(floors[0].item, floorItem)
                       && !ReferenceEquals(model.held, floorItem);
            }
            case 2:
            {
                bool started = model.StartWash();
                actual = "StartWash=" + Bool(started) + "; running=" + Bool(model.wash.Running);
                return started && model.wash.Running;
            }
            case 3:
            {
                model.pan = new Item(Kind.OpenCake);
                model.bakeTime = game.settings.bakingStageSeconds * 4f + 1f;
                actual = "pan=" + ItemText(model.pan) + "; bake=" + Float(model.bakeTime) + "; fire=" + Bool(model.IsFire);
                return model.pan != null && model.IsFire;
            }
            case 4:
            {
                game.cart.Add(SupplySku.Flour);
                string reason;
                bool submitted = game.cart.TrySubmit(model.commerce, out reason);
                actual = "submit=" + Bool(submitted) + "; boxWaiting=" + Bool(model.commerce.BoxWaiting)
                         + "; balance=" + model.balance + "; reason=" + reason;
                return submitted && model.commerce.BoxWaiting;
            }
            case 5:
            {
                bool added = AddReviewFixture(model, 0);
                actual = "reviewAdded=" + Bool(added) + "; count=" + model.reviews.Count
                         + "; unread=" + Bool(model.reviews.HasUnread);
                return added && model.reviews.HasUnread;
            }
            case 6:
            {
                bool a = DeliverCurrentOrder(model) && model.Press(Spot.Delivery);
                bool b = DeliverCurrentOrder(model) && model.Press(Spot.Delivery);
                bool c = DeliverCurrentOrder(model);
                actual = "firstTwo=" + Bool(a && b) + "; thirdDelivered=" + Bool(c)
                         + "; phase=" + game.CurrentDayPhase + "; money=" + model.moneyOnTable
                         + "; ranking=" + model.ranking;
                return a && b && c && game.CurrentDayPhase == DayPhase.AwaitFinalMoney && model.ranking == 999;
            }
            case 7:
            {
                bool a = DeliverCurrentOrder(model) && model.Press(Spot.Delivery);
                bool b = DeliverCurrentOrder(model) && model.Press(Spot.Delivery);
                bool c = DeliverCurrentOrder(model) && model.Press(Spot.Delivery);
                actual = "allPaid=" + Bool(a && b && c) + "; phase=" + game.CurrentDayPhase
                         + "; done=" + Bool(model.book.Done);
                return a && b && c && game.CurrentDayPhase == DayPhase.EndOptions && model.book.Done;
            }
        }
        actual = "unknown state";
        return false;
    }

    static void PerturbBeforeReplay()
    {
        if (world != null && world.cat != null)
        {
            world.cat.position = KitchenWorld.StartPosition + new Vector3(1.25f, 0f, -0.75f);
            world.cat.rotation = Quaternion.Euler(0f, 47f, 0f);
        }
        SetField(game, "yaw", 41f);
        SetField(game, "pitch", 67f);
        SetField(game, "verticalSpeed", -4.5f);
        SetField(game, "lastPanStage", 3);
        game.menuOpen = true;
        game.tablet.OpenApp(TabletApp.Reviews);
        game.cart.Add(SupplySku.Flour);
    }

    static void AddVisualFixtures()
    {
        Transform[] roots = DynamicRoots();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null) continue;
            var go = new GameObject("M3D3 synthetic visual");
            go.transform.SetParent(roots[i], false);
            pendingDestroy.Add(go);
        }
    }

    static void RunCacheChecks()
    {
        game.started = true;
        game.menuOpen = false;
        game.confirmRestart = false;
        KitchenModel model = game.model;
        AddReviewFixture(model, 0);
        AddReviewFixture(model, 1);
        AddReviewFixture(model, 2);

        game.tablet.OpenApp(TabletApp.Reviews);
        game.tabletView.Refresh(true);
        // 复制冻结样本：Replay -> ResetRoundView 会 Clear 原列表，持引用会让旧样本凭空消失。
        List<string> r1Ids = new List<string>(RowIds(game.tabletView));
        List<RectTransform> r1Rows = new List<RectTransform>(RowViews(game.tabletView));
        string r1 = model.reviews.RoundId;
        bool built1 = r1Ids.Count == 3 && AllStartWith(r1Ids, r1 + "-");
        AddCase("CACHE-01", "R1 三条评价打开平板", "rows=3; 均属 R1",
            "round=" + r1 + "; rows=" + r1Ids.Count + "; ids=" + Join(r1Ids), built1);

        game.tablet.Close();
        bool accepted = game.Replay();
        string r2 = model.reviews.RoundId;
        for (int i = 0; i < r1Rows.Count; i++)
            if (r1Rows[i] != null) pendingDestroy.Add(r1Rows[i].gameObject);

        AddReviewFixture(model, 0);
        AddReviewFixture(model, 1);
        AddReviewFixture(model, 2);
        game.tablet.OpenApp(TabletApp.Reviews);
        game.tabletView.Refresh(true);
        List<string> r2Ids = RowIds(game.tabletView);

        bool oldGone = true;
        for (int i = 0; i < r1Rows.Count; i++)
            if (r1Rows[i] != null && r1Rows[i].gameObject.activeSelf) oldGone = false;

        bool allR2 = r2Ids.Count == 3 && AllStartWith(r2Ids, r2 + "-");
        bool noOverlap = true;
        for (int i = 0; i < r2Ids.Count; i++)
            for (int k = 0; k < r1Ids.Count; k++)
                if (r2Ids[i] == r1Ids[k]) noOverlap = false;

        AddCase("CACHE-02", "Replay 后 R2 同条数重建", "accepted; old rows inactive; rowIds 全属 R2; 无 R1 残留",
            "accepted=" + Bool(accepted) + "; r1=" + r1 + "; r2=" + r2
            + "; oldGone=" + Bool(oldGone) + "; rows=" + r2Ids.Count
            + "; ids=" + Join(r2Ids) + "; overlap=" + Bool(!noOverlap),
            accepted && oldGone && allR2 && noOverlap);

        game.tablet.Close();
        game.tabletView.Refresh(false);
    }

    static void RunGateAndRestartChecks()
    {
        // Restart 正式模式走同一 Replay。
        game.started = true;
        AddReviewFixture(game.model, 0);
        int resetsBefore = resetFacts.Count;
        game.Restart();
        string restartFacts = resetFacts.Count > resetsBefore ? FactText(resetFacts[resetFacts.Count - 1]) : "NO_EVENT";
        AddCase("GATE-01", "正式 Restart 与 Replay 同路径", "回到 SelectCat; RoundResetCompleted replayAccepted=true",
            "phase=" + game.CurrentDayPhase + "; started=" + Bool(game.started) + "; facts=" + restartFacts,
            game.CurrentDayPhase == DayPhase.SelectCat && !game.started
            && resetFacts.Count > resetsBefore && resetFacts[resetFacts.Count - 1].replayAccepted);

        // 松键门：只查布尔与纯查询拒收，不声称物理键盘实测。
        SetField(game, "playerStartInputGate", true);
        bool gate = (bool)GetField(game, "playerStartInputGate");
        bool canConfirm = game.CanConfirmPlayer(PlayerId.OrangeWhite);
        AddCase("GATE-02", "开局松键门可读且 CanConfirm 拒收", "gate=true; CanConfirm=false; 非物理键盘实测",
            "gate=" + Bool(gate) + "; canConfirm=" + Bool(canConfirm)
            + "; note=FormalBlocked 同样会拒收，未隔离", gate && !canConfirm);
        SetField(game, "playerStartInputGate", false);

        string rid = game.model.reviews.RoundId;
        string cid = game.model.commerce.RoundId;
        bool repeat = game.Replay();
        AddCase("GATE-03", "重复 Replay 拒收且 RoundId 不递增", "false; review/commerce RoundId 不变",
            "returned=" + Bool(repeat) + "; review=" + rid + "->" + game.model.reviews.RoundId
            + "; commerce=" + cid + "->" + game.model.commerce.RoundId,
            !repeat && rid == game.model.reviews.RoundId && cid == game.model.commerce.RoundId);

        RoundResetFacts last = resetFacts.Count == 0 ? default(RoundResetFacts) : resetFacts[resetFacts.Count - 1];
        bool factOk = resetFacts.Count > 0
                      && !string.IsNullOrEmpty(last.previousRoundId)
                      && last.roundId != last.previousRoundId
                      && last.roundId == game.model.reviews.RoundId
                      && last.selectedPlayerId == PlayerId.OrangeWhite
                      && last.formalWorld && last.replayAccepted;
        AddCase("GATE-04", "RoundResetCompleted 事实接口", "previous/round 不同; selected=OrangeWhite; formal/replayAccepted=true; D4/D5 未实现",
            "count=" + resetFacts.Count + "; " + FactText(last), factOk);
    }

    static void OnRoundResetCompleted(RoundResetFacts facts)
    {
        resetFacts.Add(facts);
    }

    static void VerifyDeferredDestroy()
    {
        int active = 0;
        for (int i = 0; i < pendingDestroy.Count; i++)
        {
            GameObject go = pendingDestroy[i];
            if (go != null && go.activeSelf) active++;
        }
        AddCase("CLEANUP-01", "等待 " + DestroyWaitFrames + " 帧后复核 Destroy", "所有记录对象 inactive 或已销毁",
            "pending=" + pendingDestroy.Count + "; stillActive=" + active, active == 0);

        // 最终模型仍应停在 Replay 后的 SelectCat 基线，且 review/commerce 同回合。
        string failures = BaselineFailures();
        AddCase("CLEANUP-02", "最终基线", "SelectCat 基线；review/commerce RoundId 一致",
            failures.Length == 0 && game.model.reviews.RoundId == game.model.commerce.RoundId
                ? BaselineFacts() : failures + "; review=" + game.model.reviews.RoundId + "; commerce=" + game.model.commerce.RoundId,
            failures.Length == 0 && game.model.reviews.RoundId == game.model.commerce.RoundId);
    }

    static string BaselineFailures()
    {
        var failed = new List<string>();
        KitchenModel model = game.model;
        if (model == null) return "model=null";
        if (game.CurrentDayPhase != DayPhase.SelectCat) failed.Add("phase=" + game.CurrentDayPhase);
        if (game.started) failed.Add("started=true");
        if (game.SelectedPlayerId != PlayerId.OrangeWhite) failed.Add("selected=" + game.SelectedPlayerId);
        if (game.ConfirmedPlayerId.HasValue) failed.Add("confirmed=" + game.ConfirmedPlayerId.Value);
        if (game.PlayerStartsAccepted != 0) failed.Add("accepted=" + game.PlayerStartsAccepted);
        if (game.menuOpen) failed.Add("menuOpen=true");
        if (game.confirmRestart) failed.Add("confirmRestart=true");
        if (game.tablet.IsOpen) failed.Add("tabletOpen=true");
        if (!game.cart.IsEmpty) failed.Add("cartLines=" + game.cart.LineCount);
        if (model.book.index != 0) failed.Add("book=" + model.book.index);
        if (model.balance != 200) failed.Add("balance=" + model.balance);
        if (model.flourStock != 8) failed.Add("flour=" + model.flourStock);
        if (model.potatoStock != 4) failed.Add("potato=" + model.potatoStock);
        if (Ingredients.All != null)
        {
            for (int i = 0; i < Ingredients.All.Length; i++)
            {
                Ingredient id = Ingredients.All[i].id;
                if (id == Ingredient.Potato) continue;
                int count;
                model.shelfStock.TryGetValue(id, out count);
                if (count != 0) failed.Add(id + "=" + count);
            }
        }
        if (model.commerce == null) failed.Add("commerce=null");
        else
        {
            if (model.commerce.LockedCount != 5) failed.Add("locks=" + model.commerce.LockedCount);
            if (model.commerce.UnlockedCount != 1) failed.Add("unlocked=" + model.commerce.UnlockedCount);
            if (model.commerce.BoxWaiting) failed.Add("boxWaiting=true");
        }
        if (model.reviews.Count != 0) failed.Add("reviews=" + model.reviews.Count);
        if (model.ranking != 0) failed.Add("ranking=" + model.ranking);
        if (model.moneyOnTable != 0) failed.Add("moneyOnTable=" + model.moneyOnTable);
        if (model.wash.Running) failed.Add("washRunning=true");
        if (model.held != null) failed.Add("held=" + ItemText(model.held));
        if (model.pan != null) failed.Add("pan=" + ItemText(model.pan));
        if (model.onFloor.Count != 0) failed.Add("onFloor=" + model.onFloor.Count);
        if (FloorList(game).Count != 0) failed.Add("floorItems=" + FloorList(game).Count);
        if (game.pref != prefFixture) failed.Add("prefReplaced");
        else
        {
            if (!ReferenceEquals(game.pref.Store, storeFixture)) failed.Add("storeReplaced");
            if (game.pref.lightsOn) failed.Add("lightsOn=true");
            if (game.pref.bgmOn) failed.Add("bgmOn=true");
            if (game.pref.musicVolume != 35) failed.Add("volume=" + game.pref.musicVolume);
        }
        Transform[] roots = DynamicRoots();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null) { failed.Add("root[" + i + "]=null"); continue; }
            int active = ActiveChildren(roots[i]);
            if (active != 0) failed.Add("root[" + i + "].activeChildren=" + active);
        }
        if (world == null || world.cat == null) failed.Add("cat=null");
        else
        {
            if ((world.cat.position - KitchenWorld.StartPosition).sqrMagnitude > 0.0001f)
                failed.Add("catPos=" + world.cat.position.ToString("F3"));
            if (Quaternion.Angle(world.cat.rotation, Quaternion.identity) > 0.01f)
                failed.Add("catRot=" + world.cat.rotation.eulerAngles.ToString("F1"));
        }
        if (Mathf.Abs(Yaw()) > 0.0001f) failed.Add("yaw=" + Float(Yaw()));
        if (Mathf.Abs(Pitch() - 30f) > 0.0001f) failed.Add("pitch=" + Float(Pitch()));
        if (Mathf.Abs(VerticalSpeed()) > 0.0001f) failed.Add("verticalSpeed=" + Float(VerticalSpeed()));
        if (LastPanStage() != 0) failed.Add("lastPanStage=" + LastPanStage());
        if (game.tablet.Current != TabletApp.Desktop) failed.Add("tabletApp=" + game.tablet.Current);
        if (!game.M3ModalOpen) failed.Add("M3ModalOpen=false");
        return string.Join("; ", failed.ToArray());
    }

    static string BaselineFacts()
    {
        KitchenModel m = game.model;
        return "phase=" + game.CurrentDayPhase + "; started=" + Bool(game.started)
               + "; selected=" + game.SelectedPlayerId + "; confirmed=null; accepted=0"
               + "; book=" + m.book.index + "; balance=" + m.balance + "; flour=" + m.flourStock
               + "; potato=" + m.potatoStock + "; locks=" + m.commerce.LockedCount
               + "; reviews=" + m.reviews.Count + "; ranking=" + m.ranking + "; money=" + m.moneyOnTable
               + "; held=null; pan=null; onFloor=" + m.onFloor.Count + "; floorItems=" + FloorList(game).Count
               + "; wash=" + Bool(m.wash.Running) + "; modal=" + Bool(game.M3ModalOpen)
               + "; pref=35/lightsOff/bgmOff";
    }

    static string RetainedFacts()
    {
        var bad = new List<string>();
        if (game.model != originalModel) bad.Add("model");
        if (game.world != world) bad.Add("world");
        if (world == null) bad.Add("worldNull");
        else
        {
            if (world.formalPlayerRoot != originalPlayerRoot) bad.Add("playerRoot");
            if (world.cat != originalCat) bad.Add("cat");
            if (world.formalController != originalController) bad.Add("controller");
            Transform[] roots = DynamicRoots();
            for (int i = 0; i < roots.Length && i < originalRoots.Length; i++)
                if (roots[i] != originalRoots[i]) bad.Add("root" + i);
        }
        if (game.pref != prefFixture) bad.Add("pref");
        if (game.pref != null && !ReferenceEquals(game.pref.Store, storeFixture)) bad.Add("store");
        if (Mathf.Abs(Yaw()) > 0.0001f) bad.Add("yaw");
        if (Mathf.Abs(Pitch() - 30f) > 0.0001f) bad.Add("pitch");
        if (world != null && world.cat != null && (world.cat.position - KitchenWorld.StartPosition).sqrMagnitude > 0.0001f)
            bad.Add("catPos");
        return bad.Count == 0
            ? "OK model/world/playerRoot/cat/controller/7roots retained; pref+MemoryStore retained; yaw=0 pitch=30 catPos=start"
            : "changed: " + string.Join(",", bad.ToArray());
    }

    static string ModelFacts(KitchenModel m)
    {
        if (m == null) return "model=null";
        return "round=" + m.reviews.RoundId + "; book=" + m.book.index + "; balance=" + m.balance
               + "; reviews=" + m.reviews.Count + "; ranking=" + m.ranking + "; money=" + m.moneyOnTable
               + "; held=" + ItemText(m.held) + "; pan=" + ItemText(m.pan)
               + "; onFloor=" + m.onFloor.Count + "; wash=" + Bool(m.wash.Running);
    }

    static bool AddReviewFixture(KitchenModel model, int orderIndex)
    {
        if (orderIndex < 0 || orderIndex >= Orders.All.Length) return false;
        OrderDef order = Orders.All[orderIndex];
        var entry = new ReviewEntry(
            model.reviews.ReviewIdOf(order.id), order.id, ReviewStore.CustomerIdOf(order.id),
            order.customer, 5, "synthetic fixture", ReviewStore.PhotoKeyOf(order.id),
            false, false, false, 0f, model.reviews.Count + 1, CopyCakes(order.cakes), false);
        return model.reviews.Add(entry);
    }

    static Ingredient[][] CopyCakes(Ingredient[][] source)
    {
        if (source == null) return new Ingredient[0][];
        var copy = new Ingredient[source.Length][];
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] == null) { copy[i] = new Ingredient[0]; continue; }
            copy[i] = new Ingredient[source[i].Length];
            Array.Copy(source[i], copy[i], source[i].Length);
        }
        return copy;
    }

    static bool AwaitDoesNotBlockRaycasts(out string detail)
    {
        Transform panel = FindActiveDeep(endView.transform, "AwaitPanel");
        if (panel == null) { detail = "AwaitPanel missing"; return false; }
        int badGraphics = 0;
        Graphic[] graphics = panel.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            if (graphics[i] != null && graphics[i].raycastTarget) badGraphics++;
        int badGroups = 0;
        CanvasGroup[] groups = panel.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < groups.Length; i++)
            if (groups[i] != null && (groups[i].blocksRaycasts || groups[i].interactable)) badGroups++;
        detail = "panel=" + panel.name + "; graphicsRaycast=" + badGraphics
                 + "; groupBlocking=" + badGroups + "; active=" + Bool(panel.gameObject.activeInHierarchy)
                 + "; fallback=" + Bool(!endView.FormalPageInstalled);
        return badGraphics == 0 && badGroups == 0;
    }

    static Transform FindActiveDeep(Transform root, string name)
    {
        if (root == null) return null;
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].name == name && all[i].gameObject.activeInHierarchy) return all[i];
        return null;
    }

    static Button FindActiveButton(Transform root, string name)
    {
        if (root == null) return null;
        Button found = null;
        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null || button.gameObject.name != name || !button.gameObject.activeInHierarchy) continue;
            if (found != null && found != button) return null;
            found = button;
        }
        return found;
    }

    static bool HasRuntimeListener(UnityEventBase evt, string methodName, Type ownerType)
    {
        if (evt == null) return false;
        // Unity 2022.3：UnityEventBase.m_Calls 是 InvokableCallList，不能 cast 成 IList。
        // 运行时 AddListener 的记录在 InvokableCallList.m_RuntimeCalls 里，每个 call 的
        // 委托字段（InvokableCall.Delegate / InvokableCall<T>.Delegate）才是真实绑定。
        // 只读反射，绝不 Invoke Quit。
        object callList = GetField(evt, "m_Calls");
        if (callList != null)
        {
            if (InvokableListHasListener(GetField(callList, "m_RuntimeCalls"), methodName, ownerType)) return true;
            if (InvokableListHasListener(GetField(callList, "m_PersistentCalls"), methodName, ownerType)) return true;
        }
        int persistent = evt.GetPersistentEventCount();
        for (int i = 0; i < persistent; i++)
        {
            if (evt.GetPersistentMethodName(i) != methodName) continue;
            UnityEngine.Object target = evt.GetPersistentTarget(i);
            if (target != null && ownerType.IsInstanceOfType(target)) return true;
        }
        return false;
    }

    static bool InvokableListHasListener(object calls, string methodName, Type ownerType)
    {
        IEnumerable list = calls as IEnumerable;
        if (list == null) return false;
        foreach (object call in list)
        {
            if (call == null) continue;
            Type type = call.GetType();
            while (type != null && type != typeof(object))
            {
                FieldInfo[] fields = type.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int i = 0; i < fields.Length; i++)
                {
                    if (!typeof(Delegate).IsAssignableFrom(fields[i].FieldType)) continue;
                    Delegate del = fields[i].GetValue(call) as Delegate;
                    if (del == null) continue;
                    Delegate[] listeners = del.GetInvocationList();
                    for (int k = 0; k < listeners.Length; k++)
                    {
                        Delegate item = listeners[k];
                        if (item == null || item.Method == null || item.Method.Name != methodName) continue;
                        if (item.Target != null && ownerType.IsInstanceOfType(item.Target)) return true;
                    }
                }
                type = type.BaseType;
            }
        }
        return false;
    }

    static List<RectTransform> RowViews(TabletView view) { return GetFieldList<RectTransform>(view, "reviewRows"); }

    static List<string> RowIds(TabletView view) { return GetFieldList<string>(view, "reviewRowIds"); }

    static List<FloorTarget> FloorList(KitchenGame owner)
    {
        List<FloorTarget> list = GetField(owner, "floorItems") as List<FloorTarget>;
        return list ?? new List<FloorTarget>();
    }

    static List<T> GetFieldList<T>(object target, string name)
    {
        List<T> list = GetField(target, name) as List<T>;
        return list ?? new List<T>();
    }

    static object GetField(object target, string name)
    {
        if (target == null) return null;
        FieldInfo field = FindField(target.GetType(), name);
        return field == null ? null : field.GetValue(target);
    }

    static void SetField(object target, string name, object value)
    {
        if (target == null) return;
        FieldInfo field = FindField(target.GetType(), name);
        if (field != null) field.SetValue(target, value);
    }

    static FieldInfo FindField(Type type, string name)
    {
        while (type != null)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) return field;
            type = type.BaseType;
        }
        return null;
    }

    static float Yaw() { return (float)GetField(game, "yaw"); }
    static float Pitch() { return (float)GetField(game, "pitch"); }
    static float VerticalSpeed() { return (float)GetField(game, "verticalSpeed"); }
    static int LastPanStage() { return (int)GetField(game, "lastPanStage"); }

    static bool ReferencesItem(KitchenModel model, Item item)
    {
        if (model == null || item == null) return false;
        if (model.held == item || model.pan == item) return true;
        foreach (Item slot in model.slots.Values) if (slot == item) return true;
        foreach (Item floor in model.onFloor) if (floor == item) return true;
        return false;
    }

    static int ActiveChildren(Transform root)
    {
        int count = 0;
        foreach (Transform child in root)
            if (child != null && child.gameObject.activeSelf) count++;
        return count;
    }

    static bool AnyTextEquals(GameObject root, string value)
    {
        if (root == null || string.IsNullOrEmpty(value)) return false;
        Text[] texts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
            if (texts[i] != null && texts[i].text == value) return true;
        return false;
    }

    static bool AllStartWith(List<string> values, string prefix)
    {
        for (int i = 0; i < values.Count; i++)
            if (values[i] == null || !values[i].StartsWith(prefix, StringComparison.Ordinal)) return false;
        return true;
    }

    static string Join(List<string> values)
    {
        return values == null ? "" : string.Join(",", values.ToArray());
    }

    static string ItemText(Item item)
    {
        if (item == null) return "null";
        return item.kind + "#" + item.GetHashCode().ToString(CultureInfo.InvariantCulture);
    }

    static string FactText(RoundResetFacts facts)
    {
        return "previous=" + facts.previousRoundId + "; round=" + facts.roundId
               + "; selected=" + facts.selectedPlayerId + "; formal=" + Bool(facts.formalWorld)
               + "; replayAccepted=" + Bool(facts.replayAccepted);
    }

    static string Bool(bool value) { return value ? "true" : "false"; }

    static string Float(float value)
    {
        if (float.IsNaN(value)) return "NaN";
        if (float.IsInfinity(value)) return value > 0f ? "+Inf" : "-Inf";
        return value.ToString("0.0000", CultureInfo.InvariantCulture);
    }

    static void AddCase(string id, string input, string expect, string actual, bool ok)
    {
        result.cases.Add(new CheckRow
        {
            caseId = id,
            input = input,
            expect = expect,
            actual = actual,
            verdict = ok ? "PASS" : "FAIL",
        });
        if (!ok) result.issues.Add(id + ": expected=" + expect + "; actual=" + actual);
    }

    static void Finish(bool passed, string issue)
    {
        if (finishing) return;
        finishing = true;
        EnsureResult();
        EditorApplication.update -= Tick;
        result.passed = passed && result.issues.Count == 0;
        result.status = result.passed ? "PASS" : "FAIL";
        result.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        if (!string.IsNullOrEmpty(issue)) result.issues.Add(issue);
        try { SaveResult(result); }
        catch (Exception error)
        {
            Debug.LogError("M3_D3_PLAY_EVIDENCE_WRITE_FAILED " + error);
            result.passed = false;
            result.status = "FAIL";
        }

        SessionState.SetBool(FinishedKey, true);
        SessionState.SetBool(PassedKey, result.passed);
        Debug.Log("M3_D3_PLAY_CHECKS " + (result.passed ? "PASS" : "FAIL")
                  + " cases=" + result.cases.Count + " issues=" + result.issues.Count
                  + " V5/V6/V7=NOT_EXECUTED -> " + result.evidenceDirectory);
        EditorApplication.isPlaying = false;
    }

    static void FailSetup(string message)
    {
        EnsureResult();
        finishing = true;
        result.passed = false;
        result.status = "FAIL";
        result.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        result.issues.Add(message);
        try { SaveResult(result); } catch (Exception error) { Debug.LogError(error); }
        Debug.LogError(message);
        Debug.Log("M3_D3_PLAY_CHECKS_SETUP_FAIL V5/V6/V7=NOT_EXECUTED");
        EditorApplication.Exit(1);
    }

    static void EnsureResult()
    {
        if (result != null) return;
        string dir = SessionState.GetString(EvidenceKey, EvidenceDirectory());
        result = NewResult(dir);
    }

    static Result NewResult(string dir)
    {
        var r = new Result();
        r.evidenceDirectory = Path.GetFullPath(dir);
        r.unity = Application.unityVersion;
        r.startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        return r;
    }

    static string EvidenceDirectory()
    {
        string custom = ArgValue("-evidence-dir");
        if (!string.IsNullOrEmpty(custom)) return Path.GetFullPath(custom);
        return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-D3/play-checks"));
    }

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static void SaveResult(Result r)
    {
        Directory.CreateDirectory(r.evidenceDirectory);
        File.WriteAllText(Path.Combine(r.evidenceDirectory, "m3-d3-play-checks.csv"), CsvReport(r), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(r.evidenceDirectory, "m3-d3-play-checks.json"), JsonReport(r), new UTF8Encoding(false));
    }

    static string CsvReport(Result r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("caseId,input,expect,actual,verdict");
        for (int i = 0; i < r.cases.Count; i++)
        {
            CheckRow row = r.cases[i];
            sb.AppendLine(Csv(row.caseId) + "," + Csv(row.input) + "," + Csv(row.expect) + ","
                          + Csv(row.actual) + "," + Csv(row.verdict));
        }
        return sb.ToString();
    }

    static string JsonReport(Result r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"status\": " + Json(r.status) + ",");
        sb.AppendLine("  \"checkType\": " + Json(r.checkType) + ",");
        sb.AppendLine("  \"synthetic_prerequisites\": " + Bool(r.synthetic_prerequisites) + ",");
        sb.AppendLine("  \"v5\": " + Json(r.v5) + ",");
        sb.AppendLine("  \"v6\": " + Json(r.v6) + ",");
        sb.AppendLine("  \"v7\": " + Json(r.v7) + ",");
        sb.AppendLine("  \"scenePath\": " + Json(r.scenePath) + ",");
        sb.AppendLine("  \"unity\": " + Json(r.unity) + ",");
        sb.AppendLine("  \"startedAt\": " + Json(r.startedAt) + ",");
        sb.AppendLine("  \"finishedAt\": " + Json(r.finishedAt) + ",");
        sb.AppendLine("  \"formalIssues\": " + Json(r.formalIssues) + ",");
        sb.AppendLine("  \"a2Issues\": " + Json(r.a2Issues) + ",");
        sb.AppendLine("  \"syntheticFixtures\": " + Json(r.syntheticFixtures) + ",");
        sb.AppendLine("  \"notes\": " + Json(r.notes) + ",");
        sb.AppendLine("  \"passed\": " + Bool(r.passed) + ",");
        sb.AppendLine("  \"cases\": [");
        for (int i = 0; i < r.cases.Count; i++)
        {
            CheckRow row = r.cases[i];
            sb.Append("    { \"caseId\": " + Json(row.caseId) + ", \"input\": " + Json(row.input)
                      + ", \"expect\": " + Json(row.expect) + ", \"actual\": " + Json(row.actual)
                      + ", \"verdict\": " + Json(row.verdict) + " }");
            sb.AppendLine(i + 1 == r.cases.Count ? "" : ",");
        }
        sb.AppendLine("  ],");
        sb.AppendLine("  \"issues\": [");
        for (int i = 0; i < r.issues.Count; i++)
        {
            sb.Append("    " + Json(r.issues[i]));
            sb.AppendLine(i + 1 == r.issues.Count ? "" : ",");
        }
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        return sb.ToString();
    }

    static string Csv(string value)
    {
        string text = value ?? string.Empty;
        var sb = new StringBuilder(text.Length + 2);
        sb.Append('"');
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"') sb.Append('"');
            sb.Append(c);
        }
        sb.Append('"');
        return sb.ToString();
    }

    static string Json(string value)
    {
        if (value == null) return "null";
        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '\\': sb.Append('\\').Append('\\'); break;
                case '"': sb.Append('\\').Append('"'); break;
                case '\n': sb.Append('\\').Append('n'); break;
                case '\r': sb.Append('\\').Append('r'); break;
                case '\t': sb.Append('\\').Append('t'); break;
                default:
                    if (c < ' ')
                        sb.Append('\\').Append('u').Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
