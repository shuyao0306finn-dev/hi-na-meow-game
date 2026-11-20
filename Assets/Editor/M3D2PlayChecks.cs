using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// M3-D2 Play Mode 验收入口。只读真实 M3Main 的运行态：不保存场景、不改模型，
/// 不把自动点击当作真人美术验收；V3/V7 始终 NOT_EXECUTED。
/// </summary>
public static class M3D2PlayChecks
{
    public const string M3MainScenePath = "Assets/Scenes/M3Main.unity";
    const string StartedKey = "MeowKitchen.M3D2Play.Started";
    const string FinishedKey = "MeowKitchen.M3D2Play.Finished";
    const string PassedKey = "MeowKitchen.M3D2Play.Passed";
    const string EvidenceKey = "MeowKitchen.M3D2Play.Evidence";
    const int ReadyFrameLimit = 600;
    const int StableFramesAfterBind = 3;

    public sealed class CheckRow
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    sealed class Result
    {
        public bool passed;
        public bool internalFailure;
        public string status;
        public string scenePath;
        public string evidenceDirectory;
        public string startedAt;
        public string finishedAt;
        public int framesWaited;
        public string formalWorld = "";
        public string economyEnabled = "";
        public string formalBlocked = "";
        public string formalIssueCount = "";
        public string selectionOpen = "";
        public string presentationReady = "";
        public string started = "";
        public string confirmedPlayer = "";
        public string startsAccepted = "";
        public string confirmInteractable = "";
        public string quitInteractable = "";
        public string businessDeltaAtOneSecond = "";
        public string baselineModel = "";
        public string finalModel = "";
        public string skipReason = "SKIPPED: 本入口未做离屏截图；自动点击不是 V3/V7 真人验收证据。";
        public readonly List<CheckRow> cases = new List<CheckRow>();
        public readonly List<string> issues = new List<string>();
    }

    sealed class ModelSnapshot
    {
        public float waitingTime;
        public float bakeTime;
        public string inventory = "";
        public string progressAndMoney = "";
        public string commerce = "";

        public static ModelSnapshot Capture(KitchenGame owner)
        {
            KitchenModel model = owner == null ? null : owner.model;
            var snap = new ModelSnapshot();
            if (model == null)
            {
                snap.inventory = "MODEL_NULL";
                snap.progressAndMoney = "MODEL_NULL";
                snap.commerce = "MODEL_NULL";
                return snap;
            }

            snap.waitingTime = model.waitingTime;
            snap.bakeTime = model.bakeTime;

            var inv = new StringBuilder();
            inv.Append("flour=").Append(model.flourStock);
            int shelfEntries = 0;
            if (Ingredients.All != null)
            {
                foreach (IngredientDef def in Ingredients.All)
                {
                    if (def == null) continue;
                    int count;
                    model.shelfStock.TryGetValue(def.id, out count);
                    inv.Append(';').Append(def.id).Append('=').Append(count);
                    shelfEntries++;
                }
            }
            int occupiedSlots = 0;
            foreach (Item item in model.slots.Values) if (item != null) occupiedSlots++;
            inv.Append(";shelfEntries=").Append(shelfEntries);
            inv.Append(";slots=").Append(occupiedSlots);
            inv.Append(";floor=").Append(model.onFloor == null ? -1 : model.onFloor.Count);
            inv.Append(";held=").Append(ItemFingerprint(model.held));
            inv.Append(";pan=").Append(ItemFingerprint(model.pan));
            snap.inventory = inv.ToString();

            var core = new StringBuilder();
            core.Append("balance=").Append(model.balance);
            core.Append(";moneyOnTable=").Append(model.moneyOnTable);
            core.Append(";stars=").Append(model.stars);
            core.Append(";bookIndex=").Append(model.book == null ? -1 : model.book.index);
            core.Append(";served=").Append(model.served ? '1' : '0');
            core.Append(";settled=").Append(model.settled ? '1' : '0');
            core.Append(";message=").Append(model.message ?? "");
            snap.progressAndMoney = core.ToString();

            var commerce = new StringBuilder();
            if (model.commerce == null)
            {
                commerce.Append("commerce=null");
            }
            else
            {
                commerce.Append("locked=").Append(model.commerce.LockedCount);
                commerce.Append(";unlocked=").Append(model.commerce.UnlockedCount);
                commerce.Append(";round=").Append(model.commerce.RoundId ?? "");
                commerce.Append(";boxWaiting=").Append(model.commerce.BoxWaiting ? '1' : '0');
                commerce.Append(";events=").Append(model.commerce.events == null ? -1 : model.commerce.events.Count);
            }
            snap.commerce = commerce.ToString();
            return snap;
        }

        public bool SameInventory(ModelSnapshot other)
        {
            return other != null && inventory == other.inventory;
        }

        public bool SameProgressAndMoney(ModelSnapshot other)
        {
            return other != null && progressAndMoney == other.progressAndMoney;
        }

        public bool SameCommerce(ModelSnapshot other)
        {
            return other != null && commerce == other.commerce;
        }

        public bool TimersClose(ModelSnapshot other)
        {
            return other != null
                && Mathf.Abs(waitingTime - other.waitingTime) <= 0.0001f
                && Mathf.Abs(bakeTime - other.bakeTime) <= 0.0001f;
        }

        public string TimerText()
        {
            return "waiting=" + Float(waitingTime) + ";bake=" + Float(bakeTime);
        }

        static string ItemFingerprint(Item item)
        {
            if (item == null) return "-";
            return item.kind + ":" + (item.burnt ? "burnt" : "raw")
                + ":contents=" + (item.contents == null ? -1 : item.contents.Count)
                + ":cakes=" + (item.cakes == null ? -1 : item.cakes.Count);
        }
    }

    static Result result;
    static KitchenGame game;
    static CatSelectionView selectionView;
    static int enteredPlayFrame = -1;
    static int readySinceFrame = -1;
    static int lastFrame = -1;
    static bool finishing;

    [MenuItem("Meow Kitchen/M3-D2/Run Play Checks")]
    static void RunMenu() { RunCore(false); }

    public static void Run() { RunCore(true); }

    static void RunCore(bool allowProcessExit)
    {
        if (Application.isPlaying)
        {
            FailSetup("请先退出 Play Mode，再运行 M3-D2 Play 检查。", allowProcessExit);
            return;
        }

        string dir = EvidenceDirectory();
        Directory.CreateDirectory(dir);
        result = NewResult(dir);
        game = null;
        selectionView = null;
        enteredPlayFrame = -1;
        readySinceFrame = -1;
        lastFrame = -1;
        finishing = false;
        EditorApplication.update -= Tick;
        SessionState.SetBool(StartedKey, false);
        SessionState.SetBool(FinishedKey, false);
        SessionState.SetBool(PassedKey, false);
        SessionState.SetString(EvidenceKey, dir);
        SessionState.SetBool("MeowKitchen.M3D2Play.AllowExit", allowProcessExit);

        if (!File.Exists(M3MainScenePath))
        {
            FailSetup("真实 M3Main 场景不存在：" + M3MainScenePath, allowProcessExit);
            return;
        }

        try
        {
            EditorSceneManager.OpenScene(M3MainScenePath, OpenSceneMode.Single);
            KitchenGame[] games = UnityEngine.Object.FindObjectsOfType<KitchenGame>();
            if (games.Length != 1)
            {
                FailSetup("M3Main 中 KitchenGame 数量应为 1，实际 " + games.Length + "。", allowProcessExit);
                return;
            }
            if (!games[0].formalWorld)
            {
                FailSetup("M3Main 的 KitchenGame.formalWorld 应为 true。", allowProcessExit);
                return;
            }

            SessionState.SetBool(StartedKey, true);
            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            FailSetup("M3-D2 Play 检查准备失败：" + error, allowProcessExit);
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
        bool allowExit = SessionState.GetBool("MeowKitchen.M3D2Play.AllowExit", true);
        SessionState.SetBool(StartedKey, false);
        EditorApplication.playModeStateChanged -= OnPlayState;
        Debug.Log("M3_D2_PLAY_CHECKS_EXIT " + (passed ? "PASS" : "FAIL"));
        if (allowExit || Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
    }

    static void Tick()
    {
        EnsureResult();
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

        selectionView = game.catSelectionView;
        bool ready = selectionView != null
            && selectionView.Owner == game
            && selectionView.Canvas != null
            && selectionView.Scaler != null;
        if (!ready)
        {
            readySinceFrame = -1;
            if (enteredPlayFrame >= 0 && Time.frameCount - enteredPlayFrame > ReadyFrameLimit)
                Finish(false, "超时：KitchenGame.catSelectionView 未绑定本局游戏或缺少 Canvas/Scaler。");
            return;
        }

        if (readySinceFrame < 0) readySinceFrame = Time.frameCount;
        if (Time.frameCount - readySinceFrame < StableFramesAfterBind) return;
        if (Time.frameCount <= lastFrame) return;
        lastFrame = Time.frameCount;

        try { RunChecks(); }
        catch (Exception error) { Finish(false, "检查执行异常：" + error); }
    }

    static void RunChecks()
    {
        KitchenModel model = game.model;
        result.framesWaited = Time.frameCount - enteredPlayFrame;
        result.scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        result.formalWorld = Bool(game.formalWorld);
        result.economyEnabled = Bool(model != null && model.EconomyEnabled);
        result.formalBlocked = Bool(game.FormalBlocked);
        result.formalIssueCount = game.FormalIssues == null ? "0" : game.FormalIssues.Length.ToString();
        result.selectionOpen = Bool(game.PlayerSelectionOpen);
        result.presentationReady = Bool(selectionView.PresentationReady);
        result.started = Bool(game.started);
        result.confirmedPlayer = game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null";
        result.startsAccepted = game.PlayerStartsAccepted.ToString();

        AddCase("ENTRY-01", "EnteredPlayMode 后读取活动场景", M3MainScenePath,
            result.scenePath, result.scenePath == M3MainScenePath);
        AddCase("GAME-01", "真实场景中的 KitchenGame 数量与 formalWorld", "1; formalWorld=true",
            "1; formalWorld=" + Bool(game.formalWorld), game.formalWorld);
        AddCase("GAME-02", "正式模式必须启用经济模型", "model!=null; EconomyEnabled=true; commerce.Enabled=true",
            "model=" + Bool(model != null)
            + "; EconomyEnabled=" + Bool(model != null && model.EconomyEnabled)
            + "; commerce.Enabled=" + Bool(model != null && model.commerce != null && model.commerce.Enabled),
            model != null && model.EconomyEnabled && model.commerce != null && model.commerce.Enabled);
        AddCase("PAGE-01", "正式资源/A1 缺件仍打开四卡选择页", "formalWorld && !started; PlayerSelectionOpen=true",
            "formalWorld=" + Bool(game.formalWorld) + "; started=" + Bool(game.started)
            + "; open=" + Bool(game.PlayerSelectionOpen),
            game.formalWorld && !game.started && game.PlayerSelectionOpen);
        AddCase("PAGE-02", "选猫视图确属本局并已安装", "Owner==game; Canvas!=null; Scaler!=null",
            "OwnerSame=" + Bool(selectionView.Owner == game)
            + "; Canvas=" + Bool(selectionView.Canvas != null)
            + "; Scaler=" + Bool(selectionView.Scaler != null),
            selectionView.Owner == game && selectionView.Canvas != null && selectionView.Scaler != null);
        AddCase("PAGE-03", "当前 A1 缺件导致正式确认不可用，但页面仍可诊断",
            "PresentationReady=false; DeliveryIssues>0",
            "PresentationReady=" + Bool(selectionView.PresentationReady)
            + "; DeliveryIssues=" + (selectionView.DeliveryIssues == null ? -1 : selectionView.DeliveryIssues.Count),
            !selectionView.PresentationReady
            && selectionView.DeliveryIssues != null
            && selectionView.DeliveryIssues.Count > 0);

        AddCase("SELECT-01", "初始选择与确认事实", "Selected=OrangeWhite; Confirmed=null; Accepted=0",
            "Selected=" + game.SelectedPlayerId
            + "; Confirmed=" + (game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null")
            + "; Accepted=" + game.PlayerStartsAccepted,
            game.SelectedPlayerId == PlayerId.OrangeWhite
            && !game.ConfirmedPlayerId.HasValue
            && game.PlayerStartsAccepted == 0);

        // 只在本视图自己的子树里找按钮/文字：Canvas 下还有旧 Intro / Pause 等同名节点，
        // 整 Canvas 搜索会把它们当成重复项而误报；不放宽 FindUniqueButton 的唯一性。
        Transform uiRoot = selectionView.transform;
        bool playerNameOk = game.PlayerDisplayName == "新老板" && AnyTextContains(uiRoot, "新老板");
        bool shopNameOk = game.ShopDisplayName == ShopProfile.DefaultName
            && game.ShopDisplayName == "我的蛋烘糕店"
            && AnyTextContains(uiRoot, "我的蛋烘糕店");
        AddCase("NAME-01", "玩家默认名来自只读核心并显示在页面", "新老板",
            game.PlayerDisplayName + "; UI=" + Bool(AnyTextContains(uiRoot, "新老板")), playerNameOk);
        AddCase("NAME-02", "店名读模型店铺档案并显示在页面", "我的蛋烘糕店",
            game.ShopDisplayName + "; UI=" + Bool(AnyTextContains(uiRoot, "我的蛋烘糕店")), shopNameOk);

        PauseInputs pauseInputs = game.Inputs;
        float businessDelta = PauseGate.BusinessDelta(1f, game.Paused);
        result.businessDeltaAtOneSecond = Float(businessDelta);
        AddCase("PAUSE-01", "选择页是唯一 m3ModalOpen，营业时钟不前进",
            "Paused=true; m3ModalOpen=true; BusinessDelta(1s)=0",
            "Paused=" + Bool(game.Paused)
            + "; m3ModalOpen=" + Bool(pauseInputs.m3ModalOpen)
            + "; BusinessDelta(1s)=" + Float(businessDelta),
            game.Paused && pauseInputs.m3ModalOpen && Mathf.Abs(businessDelta) <= 0.0001f);

        string pauseTruthDetail;
        bool pauseTruthOk = PauseTruthTable(out pauseTruthDetail);
        AddCase("PAUSE-02", "旧 PauseInputs 32 例真值表 + 新增 m3ModalOpen=true 恒暂停",
            "m3=false: 32/32 与原公式一致; m3=true: 32/32 恒暂停且 dt=0",
            pauseTruthDetail, pauseTruthOk);

        string cursorTruthDetail;
        bool cursorTruthOk = CursorTruthTable(out cursorTruthDetail);
        AddCase("CURSOR-01", "旧 UiCursorState 64 例真值表 + 新增 m3ModalOpen=true 恒解锁",
            "m3=false: 64/64 与原公式一致; m3=true: 64/64 不锁光标",
            cursorTruthDetail, cursorTruthOk);

        Button confirm = FindUniqueButton(uiRoot, "ConfirmButton");
        Button quit = FindUniqueButton(uiRoot, "QuitButton");
        bool canConfirm = game.CanConfirmPlayer(game.SelectedPlayerId);
        bool confirmAvailable = confirm != null && confirm.interactable;
        result.confirmInteractable = Bool(confirmAvailable);
        AddCase("CONFIRM-01", "缺 D1/A1 门时确认按钮不可用",
            "ConfirmButton 存在且 interactable=false; CanConfirmPlayer=false",
            "ConfirmButton=" + Bool(confirm != null)
            + "; interactable=" + (confirm == null ? "missing" : Bool(confirm.interactable))
            + "; CanConfirmPlayer=" + Bool(canConfirm),
            confirm != null && !confirm.interactable && !canConfirm);
        AddCase("CONFIRM-02", "拒绝时提供只读文字诊断",
            "PlayerSelectionIssue 非空",
            game.PlayerSelectionIssue ?? "", !string.IsNullOrEmpty(game.PlayerSelectionIssue));

        ModelSnapshot baselineModel = ModelSnapshot.Capture(game);
        result.baselineModel = BaselineText(baselineModel);
        string baselineControls = ControlFingerprint(game);
        int confirmExceptions = 0;
        if (confirm != null)
        {
            for (int i = 0; i < 10; i++)
            {
                try { confirm.onClick.Invoke(); }
                catch (Exception error)
                {
                    confirmExceptions++;
                    result.issues.Add("CONFIRM-03 invoke " + (i + 1) + " exception: " + error.GetType().Name + ": " + error.Message);
                }
            }
        }
        ModelSnapshot afterTenConfirms = ModelSnapshot.Capture(game);
        bool tenConfirmsModelSame = baselineModel.TimersClose(afterTenConfirms)
            && baselineModel.SameInventory(afterTenConfirms)
            && baselineModel.SameProgressAndMoney(afterTenConfirms)
            && baselineModel.SameCommerce(afterTenConfirms);
        bool confirmTenRejected = confirm != null
            && confirmExceptions == 0
            && !game.started
            && !game.ConfirmedPlayerId.HasValue
            && game.PlayerStartsAccepted == 0
            && ControlFingerprint(game) == baselineControls
            && tenConfirmsModelSame;
        AddCase("CONFIRM-03", "绕过 interactable 连续点击确认 10 次",
            "0 次开局; started=false; Confirmed=null; Accepted=0; 无异常; 模型不变",
            "attempts=10; exceptions=" + confirmExceptions
            + "; started=" + Bool(game.started)
            + "; Confirmed=" + (game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null")
            + "; Accepted=" + game.PlayerStartsAccepted
            + "; modelSame=" + Bool(tenConfirmsModelSame),
            confirmTenRejected);

        bool canDirectConfirm = game.CanConfirmPlayer(game.SelectedPlayerId);
        bool directConfirm = false;
        try { directConfirm = game.ConfirmPlayer(game.SelectedPlayerId); }
        catch (Exception error) { result.issues.Add("CONFIRM-04 exception: " + error.Message); }
        AddCase("CONFIRM-04", "直接调用 D2 核心确认仍被正式门拒绝", "CanConfirm=false; ConfirmPlayer=false; 不变",
            "CanConfirm=" + Bool(canDirectConfirm)
            + "; ConfirmPlayer=" + Bool(directConfirm)
            + "; started=" + Bool(game.started)
            + "; Accepted=" + game.PlayerStartsAccepted,
            !canDirectConfirm && !directConfirm && !game.started && game.PlayerStartsAccepted == 0);

        bool canStartCommand = game.CanDispatch(M3UiCommand.StartShift);
        bool startCommand = false;
        try { startCommand = game.DispatchUiCommand(M3UiCommand.StartShift); }
        catch (Exception error) { result.issues.Add("START-01 exception: " + error.Message); }
        AddCase("START-01", "正式 StartShift 必须经 ConfirmPlayer，不能绕门", "CanDispatch=false; Dispatch=false; 不变",
            "CanDispatch=" + Bool(canStartCommand)
            + "; Dispatch=" + Bool(startCommand)
            + "; started=" + Bool(game.started)
            + "; Confirmed=" + (game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null"),
            !canStartCommand && !startCommand && !game.started && !game.ConfirmedPlayerId.HasValue);

        bool restartThrew = false;
        try { game.Restart(); }
        catch (Exception error)
        {
            restartThrew = true;
            result.issues.Add("RESTART-01 exception: " + error.Message);
        }
        AddCase("RESTART-01", "正式选择期公开 Restart 不得绕过正式/确认门", "无异常; 回合/模型/started 全不变",
            "exception=" + Bool(restartThrew)
            + "; started=" + Bool(game.started)
            + "; Confirmed=" + (game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null")
            + "; ControlStateSame=" + Bool(ControlFingerprint(game) == baselineControls),
            !restartThrew && !game.started && !game.ConfirmedPlayerId.HasValue
            && game.PlayerStartsAccepted == 0 && ControlFingerprint(game) == baselineControls);

        PlayerId selectedBeforeInvalid = game.SelectedPlayerId;
        ModelSnapshot beforeInvalid = ModelSnapshot.Capture(game);
        string controlsBeforeInvalid = ControlFingerprint(game);
        bool invalidAccepted = false;
        try { invalidAccepted = game.SelectPlayer((PlayerId)999); }
        catch (Exception error) { result.issues.Add("SELECT-02 exception: " + error.Message); }
        ModelSnapshot afterInvalid = ModelSnapshot.Capture(game);
        bool invalidNoSideEffect = !invalidAccepted
            && game.SelectedPlayerId == selectedBeforeInvalid
            && baselineModel.TimersClose(afterInvalid)
            && baselineModel.SameInventory(afterInvalid)
            && baselineModel.SameProgressAndMoney(afterInvalid)
            && baselineModel.SameCommerce(afterInvalid)
            && ControlFingerprint(game) == controlsBeforeInvalid
            && !game.started && !game.ConfirmedPlayerId.HasValue
            && game.PlayerStartsAccepted == 0;
        AddCase("SELECT-02", "非法 PlayerId 直接拒绝、不改选择且无模型副作用",
            "SelectPlayer=false; 选择/模型/开局事实全不变",
            "SelectPlayer=" + Bool(invalidAccepted)
            + "; before=" + selectedBeforeInvalid
            + "; after=" + game.SelectedPlayerId
            + "; modelSame=" + Bool(baselineModel.SameInventory(afterInvalid)
                && baselineModel.SameProgressAndMoney(afterInvalid)
                && baselineModel.SameCommerce(afterInvalid))
            + "; controlsSame=" + Bool(ControlFingerprint(game) == controlsBeforeInvalid),
            invalidNoSideEffect);

        AddCase("SNAP-01", "拒绝路径后营业计时不变", "计时与检查前完全一致",
            "before{" + baselineModel.TimerText() + "} after{" + ModelSnapshot.Capture(game).TimerText() + "}",
            baselineModel.TimersClose(ModelSnapshot.Capture(game)));
        AddCase("SNAP-02", "拒绝路径后库存、余额、订单进度不变", "库存/余额/订单/现金流完全一致",
            "inventorySame=" + Bool(baselineModel.SameInventory(ModelSnapshot.Capture(game)))
            + "; progressSame=" + Bool(baselineModel.SameProgressAndMoney(ModelSnapshot.Capture(game))),
            baselineModel.SameInventory(ModelSnapshot.Capture(game))
            && baselineModel.SameProgressAndMoney(ModelSnapshot.Capture(game)));
        ModelSnapshot afterReject = ModelSnapshot.Capture(game);
        bool fiveLocks = model != null && model.commerce != null
            && model.commerce.LockedCount == 5 && model.commerce.UnlockedCount == 1;
        AddCase("LOCK-01", "正式开局前五项教学锁不变", "locked=5; unlocked=1; RoundId/事件流不变",
            afterReject.commerce,
            fiveLocks && baselineModel.SameCommerce(afterReject));

        AddCase("CARD-00", "四卡 ID 列表与顺序",
            "Cow,Siamese,Tabby,OrangeWhite（互不重复）",
            PlayerIdsText(),
            M3SelectionAssets.AllPlayerIds != null
            && M3SelectionAssets.AllPlayerIds.Length == 4
            && M3SelectionAssets.AllPlayerIds[0] == PlayerId.Cow
            && M3SelectionAssets.AllPlayerIds[1] == PlayerId.Siamese
            && M3SelectionAssets.AllPlayerIds[2] == PlayerId.Tabby
            && M3SelectionAssets.AllPlayerIds[3] == PlayerId.OrangeWhite
            && new HashSet<PlayerId>(M3SelectionAssets.AllPlayerIds).Count == 4);

        ModelSnapshot beforeCards = ModelSnapshot.Capture(game);
        Button[] cards = new Button[4];
        bool cardsExist = true;
        bool cardsDistinct = true;
        bool cardsInteractable = true;
        var seenButtons = new HashSet<int>();
        PlayerId[] ids = { PlayerId.Cow, PlayerId.Siamese, PlayerId.Tabby, PlayerId.OrangeWhite };
        for (int i = 0; i < ids.Length; i++)
        {
            PlayerId id = ids[i];
            Button card = FindUniqueButton(uiRoot, "Card_" + id, id.ToString());
            cards[i] = card;
            if (card == null) cardsExist = false;
            else
            {
                if (!seenButtons.Add(card.GetInstanceID())) cardsDistinct = false;
                if (!card.interactable) cardsInteractable = false;
            }
        }
        AddCase("CARD-01", "四张选择按钮存在、互不复用且可用",
            "4 unique Buttons; interactable=true",
            "exist=" + Bool(cardsExist) + "; distinct=" + Bool(cardsDistinct)
            + "; interactable=" + Bool(cardsInteractable),
            cardsExist && cardsDistinct && cardsInteractable);

        bool ownerSame = selectionView.Owner == game;
        bool callbacksOk = cardsExist && ownerSame;
        var callbackActual = new StringBuilder();
        for (int i = 0; i < ids.Length; i++)
        {
            PlayerId id = ids[i];
            PlayerId arrange = id == PlayerId.Cow ? PlayerId.OrangeWhite : PlayerId.Cow;
            bool arranged = game.SelectPlayer(arrange);
            if (cards[i] == null || !arranged)
            {
                callbacksOk = false;
                callbackActual.Append(id).Append("=missing_or_arrange_failed;");
                continue;
            }
            try { cards[i].onClick.Invoke(); }
            catch (Exception error)
            {
                callbacksOk = false;
                result.issues.Add("CARD-02 " + id + " exception: " + error.Message);
            }
            bool hit = game.SelectedPlayerId == id;
            if (!hit) callbacksOk = false;
            callbackActual.Append(id).Append('=')
                .Append(hit ? "PASS" : "FAIL:" + game.SelectedPlayerId)
                .Append(';');
        }
        AddCase("CARD-02", "逐一点击四卡，回调写入同一 game.SelectedPlayerId",
            "Cow,Siamese,Tabby,OrangeWhite 四击全中; Owner==game",
            "OwnerSame=" + Bool(ownerSame) + "; " + callbackActual, callbacksOk);
        AddCase("CARD-03", "四卡选择不触碰模型/经济/开局事实", "模型快照不变; started=false; Confirmed=null",
            "inventorySame=" + Bool(beforeCards.SameInventory(ModelSnapshot.Capture(game)))
            + "; progressSame=" + Bool(beforeCards.SameProgressAndMoney(ModelSnapshot.Capture(game)))
            + "; commerceSame=" + Bool(beforeCards.SameCommerce(ModelSnapshot.Capture(game)))
            + "; started=" + Bool(game.started)
            + "; Confirmed=" + (game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null"),
            beforeCards.SameInventory(ModelSnapshot.Capture(game))
            && beforeCards.SameProgressAndMoney(ModelSnapshot.Capture(game))
            && beforeCards.SameCommerce(ModelSnapshot.Capture(game))
            && !game.started && !game.ConfirmedPlayerId.HasValue
            && game.PlayerStartsAccepted == 0);
        AddCase("CARD-04", "四卡之后默认橘白仍是当前选择且确认仍不可用",
            "Selected=OrangeWhite; ConfirmButton interactable=false; CanConfirm=false",
            "Selected=" + game.SelectedPlayerId
            + "; interactable=" + (confirm == null ? "missing" : Bool(confirm.interactable))
            + "; CanConfirm=" + Bool(game.CanConfirmPlayer(game.SelectedPlayerId)),
            game.SelectedPlayerId == PlayerId.OrangeWhite
            && confirm != null && !confirm.interactable
            && !game.CanConfirmPlayer(game.SelectedPlayerId));

        bool canQuit = game.CanDispatch(M3UiCommand.Quit);
        bool quitUsable = quit != null && quit.interactable && canQuit;
        result.quitInteractable = quit != null ? Bool(quit.interactable) : "missing";
        AddCase("QUIT-01", "退出按钮存在且可用；本检查绝不触发退出",
            "QuitButton!=null; interactable=true; CanDispatch(Quit)=true; invoked=false",
            "QuitButton=" + Bool(quit != null)
            + "; interactable=" + (quit == null ? "missing" : Bool(quit.interactable))
            + "; CanDispatch=" + Bool(canQuit)
            + "; invoked=false",
            quitUsable);

        ModelSnapshot finalModel = ModelSnapshot.Capture(game);
        result.finalModel = BaselineText(finalModel);
        result.started = Bool(game.started);
        result.confirmedPlayer = game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null";
        result.startsAccepted = game.PlayerStartsAccepted.ToString();
        AddCase("FINAL-01", "全部拒绝路径结束后仍未开局",
            "started=false; Confirmed=null; Accepted=0; selection=OrangeWhite",
            "started=" + Bool(game.started)
            + "; Confirmed=" + (game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "null")
            + "; Accepted=" + game.PlayerStartsAccepted
            + "; selection=" + game.SelectedPlayerId,
            !game.started && !game.ConfirmedPlayerId.HasValue
            && game.PlayerStartsAccepted == 0 && game.SelectedPlayerId == PlayerId.OrangeWhite);

        AddCase("META-01", "自动检查边界", "V3=NOT_EXECUTED; V7=NOT_EXECUTED",
            "V3=NOT_EXECUTED; V7=NOT_EXECUTED", true);
        result.cases.Add(new CheckRow
        {
            caseId = "SHOT-01",
            input = "1280x720 / 1440x900 / 1920x1080 离屏诊断截图",
            expect = "可选诊断，不构成 V3/V7 或美术验收",
            actual = "SKIPPED: 本入口未注入 Runtime 截图探针；自动点击不是真人证据。",
            verdict = "SKIPPED",
        });

        Finish(result.issues.Count == 0, null);
    }

    static void Finish(bool passed, string issue)
    {
        if (finishing) return;
        finishing = true;
        EnsureResult();
        EditorApplication.update -= Tick;
        result.passed = passed && result.issues.Count == 0;
        result.internalFailure = !string.IsNullOrEmpty(issue);
        result.status = result.passed ? "PASS" : "FAIL";
        result.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        if (!string.IsNullOrEmpty(issue)) result.issues.Add(issue);
        try { WriteEvidence(result); }
        catch (Exception error)
        {
            Debug.LogError("M3_D2_PLAY_EVIDENCE_WRITE_FAILED " + error);
            result.internalFailure = true;
            result.passed = false;
            result.status = "FAIL";
        }

        SessionState.SetBool(FinishedKey, true);
        SessionState.SetBool(PassedKey, result.passed);
        Debug.Log("M3_D2_PLAY_CHECKS " + (result.passed ? "PASS" : "FAIL")
            + " cases=" + result.cases.Count + " issues=" + result.issues.Count
            + " V3=NOT_EXECUTED V7=NOT_EXECUTED -> " + result.evidenceDirectory);
        EditorApplication.isPlaying = false;
    }

    static void FailSetup(string message, bool allowProcessExit)
    {
        EnsureResult();
        finishing = true;
        result.passed = false;
        result.internalFailure = true;
        result.status = "FAIL";
        result.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        result.issues.Add(message);
        try { WriteEvidence(result); } catch (Exception error) { Debug.LogError(error); }
        Debug.LogError(message);
        Debug.Log("M3_D2_PLAY_CHECKS_SETUP_FAIL V3=NOT_EXECUTED V7=NOT_EXECUTED");
        if (allowProcessExit || Application.isBatchMode) EditorApplication.Exit(1);
    }

    static void EnsureResult()
    {
        if (result != null) return;
        string dir = SessionState.GetString(EvidenceKey, EvidenceDirectory());
        result = NewResult(dir);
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

    static Result NewResult(string dir)
    {
        return new Result
        {
            status = "RUNNING",
            scenePath = "",
            evidenceDirectory = Path.GetFullPath(dir),
            startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        };
    }

    static string EvidenceDirectory()
    {
        string custom = ArgValue("-evidence-dir");
        if (!string.IsNullOrEmpty(custom)) return Path.GetFullPath(custom);
        return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-D2/play-checks"));
    }

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static Button FindUniqueButton(Transform root, params string[] names)
    {
        if (root == null || names == null) return null;
        Button found = null;
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            bool match = false;
            for (int i = 0; i < names.Length; i++)
                if (string.Equals(button.gameObject.name, names[i], StringComparison.Ordinal)) { match = true; break; }
            if (!match) continue;
            if (found != null && found != button) return null;
            found = button;
        }
        return found;
    }

    static bool AnyTextContains(Transform root, string value)
    {
        if (root == null || string.IsNullOrEmpty(value)) return false;
        foreach (Text text in root.GetComponentsInChildren<Text>(true))
            if (text != null && !string.IsNullOrEmpty(text.text) && text.text.Contains(value)) return true;
        return false;
    }

    static string ControlFingerprint(KitchenGame owner)
    {
        return "started=" + Bool(owner.started)
            + ";menuOpen=" + Bool(owner.menuOpen)
            + ";confirmRestart=" + Bool(owner.confirmRestart)
            + ";tabletOpen=" + Bool(owner.tablet != null && owner.tablet.IsOpen)
            + ";acceptedCommands=" + owner.UiCommandsAccepted
            + ";lastCommand=" + owner.LastUiCommand
            + ";selected=" + owner.SelectedPlayerId
            + ";confirmed=" + (owner.ConfirmedPlayerId.HasValue ? owner.ConfirmedPlayerId.Value.ToString() : "null")
            + ";startsAccepted=" + owner.PlayerStartsAccepted;
    }

    static string BaselineText(ModelSnapshot snap)
    {
        return "timers{" + snap.TimerText() + "} inventory{" + snap.inventory
            + "} progress{" + snap.progressAndMoney + "} commerce{" + snap.commerce + "}";
    }

    static string PlayerIdsText()
    {
        if (M3SelectionAssets.AllPlayerIds == null) return "null";
        var values = new string[M3SelectionAssets.AllPlayerIds.Length];
        for (int i = 0; i < values.Length; i++) values[i] = M3SelectionAssets.AllPlayerIds[i].ToString();
        return string.Join(",", values);
    }

    static string Bool(bool value) { return value ? "true" : "false"; }

    static bool PauseTruthTable(out string detail)
    {
        int legacyMatches = 0;
        int modalPaused = 0;
        string firstMismatch = "";
        for (int bits = 0; bits < 32; bits++)
        {
            var input = new PauseInputs
            {
                started = (bits & 1) != 0,
                menuOpen = (bits & 2) != 0,
                tabletOpen = (bits & 4) != 0,
                focused = (bits & 8) != 0,
                automated = (bits & 16) != 0,
                m3ModalOpen = false,
            };
            bool legacy = !input.started || input.menuOpen || input.tabletOpen
                || (!input.focused && !input.automated);
            if (PauseGate.IsPaused(input) == legacy) legacyMatches++;
            else if (firstMismatch.Length == 0)
                firstMismatch = "bits=" + bits + "; legacy=" + Bool(legacy)
                    + "; actual=" + Bool(PauseGate.IsPaused(input));

            input.m3ModalOpen = true;
            if (PauseGate.IsPaused(input) && Mathf.Abs(PauseGate.BusinessDelta(0.5f, input)) <= 0.0001f)
                modalPaused++;
            else if (firstMismatch.Length == 0)
                firstMismatch = "bits=" + bits + "; m3ModalOpen=true 未暂停或 dt!=0";
        }
        detail = "legacyMatches=" + legacyMatches + "/32; modalPaused=" + modalPaused + "/32"
            + (firstMismatch.Length == 0 ? "" : "; first=" + firstMismatch);
        return legacyMatches == 32 && modalPaused == 32;
    }

    static bool CursorTruthTable(out string detail)
    {
        int legacyMatches = 0;
        int modalUnlocked = 0;
        string firstMismatch = "";
        for (int bits = 0; bits < 64; bits++)
        {
            var state = new UiCursorState
            {
                started = (bits & 1) != 0,
                menuOpen = (bits & 2) != 0,
                tabletOpen = (bits & 4) != 0,
                focused = (bits & 8) != 0,
                automated = (bits & 16) != 0,
                rightButtonHeld = (bits & 32) != 0,
                m3ModalOpen = false,
            };
            bool legacy = !state.automated && state.started && !state.menuOpen
                && !state.tabletOpen && state.focused && !state.rightButtonHeld;
            if (UiCommandRules.CursorShouldLock(state) == legacy) legacyMatches++;
            else if (firstMismatch.Length == 0)
                firstMismatch = "bits=" + bits + "; legacy=" + Bool(legacy)
                    + "; actual=" + Bool(UiCommandRules.CursorShouldLock(state));

            state.m3ModalOpen = true;
            if (!UiCommandRules.CursorShouldLock(state)) modalUnlocked++;
            else if (firstMismatch.Length == 0)
                firstMismatch = "bits=" + bits + "; m3ModalOpen=true 仍锁光标";
        }
        detail = "legacyMatches=" + legacyMatches + "/64; modalUnlocked=" + modalUnlocked + "/64"
            + (firstMismatch.Length == 0 ? "" : "; first=" + firstMismatch);
        return legacyMatches == 64 && modalUnlocked == 64;
    }

    static string Float(float value)
    {
        if (float.IsNaN(value)) return "NaN";
        if (float.IsInfinity(value)) return value > 0f ? "+Inf" : "-Inf";
        return value.ToString("0.0000", CultureInfo.InvariantCulture);
    }

    static void WriteEvidence(Result r)
    {
        Directory.CreateDirectory(r.evidenceDirectory);
        File.WriteAllText(Path.Combine(r.evidenceDirectory, "m3-d2-play-checks.csv"), CsvReport(r), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(r.evidenceDirectory, "m3-d2-play-checks.json"), JsonReport(r), new UTF8Encoding(false));
    }

    static string CsvReport(Result r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("caseId,input,expect,actual,verdict");
        foreach (CheckRow row in r.cases)
            sb.AppendLine(Csv(row.caseId) + "," + Csv(row.input) + "," + Csv(row.expect) + "," + Csv(row.actual) + "," + Csv(row.verdict));
        return sb.ToString();
    }

    static string JsonReport(Result r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"status\": " + Json(r.status) + ",");
        sb.AppendLine("  \"scenePath\": " + Json(r.scenePath) + ",");
        sb.AppendLine("  \"unity\": " + Json(Application.unityVersion) + ",");
        sb.AppendLine("  \"framesWaited\": " + r.framesWaited + ",");
        sb.AppendLine("  \"startedAt\": " + Json(r.startedAt) + ",");
        sb.AppendLine("  \"finishedAt\": " + Json(r.finishedAt) + ",");
        sb.AppendLine("  \"formalWorld\": " + Json(r.formalWorld) + ",");
        sb.AppendLine("  \"economyEnabled\": " + Json(r.economyEnabled) + ",");
        sb.AppendLine("  \"formalBlocked\": " + Json(r.formalBlocked) + ",");
        sb.AppendLine("  \"formalIssueCount\": " + Json(r.formalIssueCount) + ",");
        sb.AppendLine("  \"playerSelectionOpen\": " + Json(r.selectionOpen) + ",");
        sb.AppendLine("  \"presentationReady\": " + Json(r.presentationReady) + ",");
        sb.AppendLine("  \"started\": " + Json(r.started) + ",");
        sb.AppendLine("  \"confirmedPlayerId\": " + Json(r.confirmedPlayer) + ",");
        sb.AppendLine("  \"playerStartsAccepted\": " + Json(r.startsAccepted) + ",");
        sb.AppendLine("  \"confirmInteractable\": " + Json(r.confirmInteractable) + ",");
        sb.AppendLine("  \"quitInteractable\": " + Json(r.quitInteractable) + ",");
        sb.AppendLine("  \"businessDeltaAtOneSecond\": " + Json(r.businessDeltaAtOneSecond) + ",");
        sb.AppendLine("  \"v3\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v7\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"screenshots\": \"SKIPPED\",");
        sb.AppendLine("  \"screenshotReason\": " + Json(r.skipReason) + ",");
        sb.AppendLine("  \"baselineModel\": " + Json(r.baselineModel) + ",");
        sb.AppendLine("  \"finalModel\": " + Json(r.finalModel) + ",");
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

    static string Csv(string value) { return "\"" + (value ?? "").Replace("\"", "\"\"") + "\""; }

    static string Json(string value)
    {
        if (value == null) return "null";
        var sb = new StringBuilder();
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
