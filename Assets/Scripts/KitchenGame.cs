using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame : MonoBehaviour
    {
        public PrototypeConfig settings = new PrototypeConfig();
        /// <summary>
        /// M2-U2：是否以正式经济模式开局（五项教学解锁、订货箱、禁止负余额、交付盘不回收）。
        /// 默认 false —— 旧 25 组与 -prototype-smoke 必须继续走旧试作模式，
        /// 否则 200/8/4 与"三单 700"这些 M0/M1 冻结断言会被经济模式打乱。
        /// 场景里勾上它、或带 -economy 参数启动，就进正式模式。
        /// </summary>
        public bool economyMode;
        /// <summary>
        /// D1 准备期：只走 manifest 正式资源绑定，禁止 Build/Shape/MakeCat 占位回退。
        /// 默认 false，既有正常模式行为不变。
        /// </summary>
        public bool formalWorld;
        public KitchenModel model;
        public KitchenWorld world;
        public bool started, menuOpen, automated;
        /// <summary>U1：平板桌面与五软件（冻结点③）。</summary>
        public readonly TabletState tablet = new TabletState();
        /// <summary>U2：平板订货页的购物车。只存界面数量，不改钱和库存。</summary>
        public readonly TabletCart cart = new TabletCart();
        /// <summary>U1：本机设置。挂在游戏上而不是 KitchenModel 上 —— 重开回合不清设置。</summary>
        public LocalSettings pref;
        public bool confirmRestart;
        /// <summary>S2：平板五软件的 uGUI 视图（由 <see cref="KitchenUi"/> 在 <c>Awake</c> 里装起来）。</summary>
        public TabletView tabletView;
        /// <summary>S3：常驻 HUD 与失焦遮罩；仅消费模型及交互快照。</summary>
        public HudView hudView;
        /// <summary>S4：开场与暂停菜单（含重开二次确认）的 uGUI 视图。</summary>
        public ShiftMenuView introView, pauseView;
        CharacterController controller;
        StationTarget focus;
        FloorTarget floorFocus;
        DoorInteractable doorFocus;
        readonly List<FloorTarget> floorItems = new List<FloorTarget>();
        float yaw, pitch=30, verticalSpeed;
        bool blockHeldKey;
        string visualKey="";
        Transform highlight;
        SceneStationBinding activeModelBinding;
        Transform activeHighlightedItem;
        static readonly Color ItemHighlightColor = new Color(.78f,.84f,.18f);
        SceneOrderSheetBinding sheetFocus;
        readonly List<Renderer> selectedModelRenderers = new List<Renderer>();
        readonly Dictionary<Renderer, Material[]> modelBaseMaterials = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Material, Material> modelHighlightMaterials = new Dictionary<Material, Material>();
        AudioSource audioSource, bgmSource;
        AudioClip clickClip, finishClip, warningClip, bgmLoop;
        readonly int[] lastPanStage = new int[KitchenModel.BakingSpots.Length];
        public Spot? FocusedBakingSpot => focus && KitchenModel.IsBakingSpot(focus.spot) ? focus.spot : (Spot?)null;
        Animation catMotion;
        string currentCatMotion = "Idle";
        float catActionUntil;
        float nextIdleThought;
        /// <summary>
        /// U1：整局唯一的暂停判定。四条营业时钟（待客 / 烘饼 / 加工 / 洗碗）都靠这一个值停，
        /// 不许在别处再写第二份 `timeScale` 或 `if(paused)`。公式见冻结点③ / PauseGate。
        /// </summary>
        public PauseInputs Inputs { get { return new PauseInputs { started = started, menuOpen = menuOpen, tabletOpen = tablet.IsOpen, m3ModalOpen = M3ModalOpen, coldStorageOpen = ColdStorageOpen, openingModalOpen = FirstDayModalOpen, cookbookOpen = CookbookOpen, focused = Application.isFocused || tutorialIntegrationCheck && cookbookDiagnosticFocus, automated = automated }; } }
        public bool Paused => PauseGate.IsPaused(Inputs);
        void Awake()
        {
            Application.targetFrameRate=60; Application.runInBackground=true;
            // M2-U2：-economy 启动参数可覆盖场景里的开关，方便独立播放器验正式模式。

            automated=Array.IndexOf(Environment.GetCommandLineArgs(),"-prototype-smoke")>=0;
            m2Smoke=Array.IndexOf(Environment.GetCommandLineArgs(),"-m2-smoke")>=0;
#if UNITY_EDITOR
            automated |= UnityEditor.SessionState.GetBool("MeowKitchen.PlaySmoke",false);
            m2Smoke |= UnityEditor.SessionState.GetBool("MeowKitchen.M2Smoke",false);
#endif
            bool wantEconomy = formalWorld || (economyMode && !automated) || Array.IndexOf(Environment.GetCommandLineArgs(),"-economy")>=0;
            bool artCheck = Array.IndexOf(Environment.GetCommandLineArgs(),"-art-interaction-check")>=0;
            // The older diagnostic suites still exercise the original inventory contract.
            model=new KitchenModel(settings, null, wantEconomy, shareSingleBowl: formalWorld || (!automated && !m2Smoke));
            model.useChilledFoodLayout = !formalWorld;
            world=gameObject.AddComponent<KitchenWorld>();
            if(formalWorld) world.BuildDiagnosticHost();
            else { world.Build(); controller=world.cat.GetComponent<CharacterController>(); }
            // 诊断宿主不生成 catVisual，此时 catMotion 保持 null，动作调用处均已判空。
            catMotion=world.catVisual ? world.catVisual.GetComponentInChildren<Animation>(true) : null;
            if(!formalWorld) yaw=world.SpawnRotation.eulerAngles.y;
            audioSource=gameObject.AddComponent<AudioSource>(); audioSource.volume=.25f;
            clickClip=Tone(620,.07f); finishClip=Tone(860,.17f); warningClip=Tone(340,.24f);
            // bgmLoop/bgmSource stay as compatibility fields for historical checks, but
            // the generated loop is no longer created or played. BGM is owned by KitchenAudioManager.
            bool openingSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-opening-ui-smoke") >= 0;
            bool audioSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-audio-smoke") >= 0;
            cookingHudCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-cooking-hud-check") >= 0;
            settingsUiCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-settings-ui-check") >= 0;
            titleVideoCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-title-video-check") >= 0;
            fridgeCollisionCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-fridge-collision-check") >= 0;
            tutorialIntegrationCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-tutorial-integration-check") >= 0;
            pref = tutorialIntegrationCheck || openingSmoke || audioSmoke || cookingHudCheck || settingsUiCheck || titleVideoCheck || fridgeCollisionCheck ? new LocalSettings(new MemoryStore()) : new LocalSettings();
            InitializeAudio();
            ApplyLights(pref.lightsOn);
            ApplyBgm(pref.bgmOn,pref.musicVolume);
            if(!formalWorld) {
                RefreshVisuals(); MoveCamera(true);
            }
            // S2：uGUI 骨架由这里拉起来（I-30 —— 场景每次被 Prepare() 重建，prefab 不能摆进场景）。
            // 放在光标逻辑之前：RefreshCursor 依赖 tablet.IsOpen，而 UI 本身不改任何状态。
            if (artCheck && !formalWorld) automated = true;
            tabletView=KitchenUi.Install(this,transform);
            InitializeFirstDay();
            InitializeTutorial();
            if(formalWorld) InitializeFormalWorld();
            // 正式模式的缺件 gate 优先于一切旧 smoke 开关；旧模式分支保持原样。
            InstallPanEffects();
            InitializeBusinessPersistence();
            // 诊断/旧烟测直接进营业，不经过新选猫确认；显式开门，避免被 PreOpen 门禁挡住。
            if(!formalWorld && artCheck) { automated=true; started=true; if(model!=null) model.SetBusinessOpen(true); StartCoroutine(RunArtInteractionCheck()); }
            else if(!formalWorld && m2Smoke) { automated=true; started=true; if(model!=null) model.SetBusinessOpen(true); StartCoroutine(RunM2Smoke()); }
            else if(!formalWorld && automated && !panPreview) { started=true; if(model!=null) model.SetBusinessOpen(true); StartCoroutine(RunSmoke()); }
            else RefreshCursor();
            if (tutorialIntegrationCheck) StartCoroutine(RunTutorialIntegrationCheck());
            if (openingSmoke) StartCoroutine(RunOpeningUiCheck());
            if (cookingHudCheck) StartCoroutine(RunCookingHudCheck());
            if (settingsUiCheck) StartCoroutine(RunSettingsUiCheck());
            if (titleVideoCheck) StartCoroutine(RunTitleVideoCheck());
            if (fridgeCollisionCheck) StartCoroutine(RunFridgeCollisionCheck());
            // Any state prepared during Awake is the startup baseline; never ring a
            // historical customer bell or replay a status cue on scene rebuild.
            RebaselineAudioScene();

        }
        void Update()
        {
            TickBusinessPersistence();
            // 开局确认/重开后的松键门必须先于 automated / FormalBlocked 早退，
            // 否则残留的按住键会在页面恢复后直接漏进厨房；它本身不是暂停源。
            bool startInputHold = (formalWorld || OpeningUiEnabled) && PlayerStartInputShouldHold();
            // Audio sees every early exit, including focus loss, modals and diagnostic
            // modes; SetScenePaused freezes positional loops while UI/music continue.
            ObserveAudioFrame();
            UpdatePanPreview();
            if (tutorialIntegrationCheck || cookingHudCheck || settingsUiCheck || titleVideoCheck || fridgeCollisionCheck) return;
            if(automated) return;
            if (HandleCookbookInput()) return;
            if(formalWorld && FormalBlocked) { RefreshCursor(); return; }
            // M4-T1：开场/命名模态只处理空格续气泡；F/E/移动由 Paused 门挡住。
            if (FirstDayModalOpen) { if(!artistTutorial) UpdateFirstDayModalInput(); RefreshCursor(); return; }
            // T4：营业中空格只续教程气泡；F/E 仍照常进入取放/加工。
            if (!artistTutorial && formalWorld && Input.GetKeyDown(KeyCode.Space) && !Paused) AdvanceBusinessTutorialBubble();
            // U1：Esc 的优先级固定 —— 重开确认 → 平板（软件内先回桌面，桌面再关）→ 暂停菜单。
            // 平板吃掉的那一次 Esc 不得再传给厨房，避免"关平板同时弹菜单"。
            if(Input.GetKeyDown(KeyCode.Escape)) {
                if (tabletPhotos && tabletPhotos.TryBack()) { RefreshCursor(); return; }
                if (OpeningUiEnabled && !started) { openingMenu.Back(); return; }
                if (ColdStorageOpen) { CloseColdStorage(); return; }
                if(ClosingExploring&&!tablet.IsOpen&&!menuOpen){ReturnToClosingOptions();endShiftView?.Refresh();return;}
                if(CurrentDayPhase==DayPhase.EndOptions&&!tablet.IsOpen){CloseDayLedger();artistTutorial?.Sync();return;}
                bool consumed=tablet.Back();
                if(!consumed) {
                    HandlePauseEscape();
                }
                RefreshCursor();
            }
            // U1：Tab 只开关平板；未实现「实际显示才清未读」前不清任何已读状态（那归 U2）。
            if(started && !menuOpen && !ColdStorageOpen && Input.GetKeyDown(KeyCode.Tab)) { if(tabletPhotos) tabletPhotos.Close(); tablet.Toggle(); RefreshCursor(); }
            // 松键事实已在 Update 入口采样；这里只消费，不再新增暂停源。
            if(Paused) { if(panWorkEffects) panWorkEffects.SetPaused(true); if(highlight) highlight.gameObject.SetActive(false); SetModelHighlight(null); return; }
            bool sampleFirstDayMove = TutorialRuntimeEnabled && firstDay.Active && firstDay.Stage == PreOpenStage.Move
                && world != null && world.cat != null;
            Vector3 firstDayBefore = sampleFirstDayMove ? world.cat.position : Vector3.zero;
            float firstDayYawBefore = yaw;
            bool pointer=Input.GetMouseButton(1);
            RefreshCursor();
            if(!pointer && Cursor.lockState==CursorLockMode.Locked) { yaw+=Input.GetAxis("Mouse X")*2.1f; pitch=ClampCameraPitch(pitch-Input.GetAxis("Mouse Y")*1.6f); }
            float dt=Time.deltaTime;
            if (!processingLocked || !Input.GetKey(KeyCode.F)) FindFocus();
            bool f=Input.GetKey(KeyCode.F), down=Input.GetKeyDown(KeyCode.F);
            if(startInputHold) { f=false; down=false; }
            if(!f) blockHeldKey=false;
            bool working=false;
            if(!pointer) {
                working=ApplyInteraction(f,down,!startInputHold && Input.GetKeyDown(KeyCode.E),dt);
                if(!working) MovePlayer(dt);
            }
            if (sampleFirstDayMove && world != null && world.cat != null)
                ObserveFirstDayMovement(firstDayBefore, world.cat.position, Mathf.DeltaAngle(firstDayYawBefore, yaw));
            if (pointer) {
                SetCatMotion("Idle");
                if (!Paused) StopAudioWork("pointer-view");
            }
            RecordBusinessVisualWork(working);
            PresentWorkEffects();
            TickCustomerArrival(PauseGate.BusinessDelta(dt,Paused));
            model.Tick(PauseGate.BusinessDelta(dt,Paused),false);
            TickFirstDay();
            ObserveAudioNow();
            RefreshVisuals();
        }
        bool ApplyInteraction(bool f, bool down, bool foldDown, float dt)
        {
            bool working=false;
            activeProcessingSpot=null; processingEffectOrigin=null;
            processingLocked=false;
            ResetAudioWorkFrame();
            StationTarget station = StationInteraction;
            // M4-D2：开店前对准店门短按 F；只有 TryOpenDoor 能写开门事实。
            if(down && !blockHeldKey && doorFocus != null && CurrentDayPhase == DayPhase.PreOpen) {
                if (TryOpenDoor()) { Sound(finishClip); TriggerCatAction("Celebrate"); }
                blockHeldKey=true;
                CommitAudioWorkFrame();
                return true;
            }
            // M4-S1：正式模式在仓库冷冻柜入口按 F 打开整页；旧模式仍走原货架取料。
            if(down && !blockHeldKey && TryOpenColdStorageAt(station)) {
                blockHeldKey=true;
                CommitAudioWorkFrame();
                return true;
            }
            if(down && !blockHeldKey) {
                // M2-W1：水槽走独立的短按入口。StartWash 自己判断手里有没有东西、
                // 是否正在洗，所以这里只需要把这一次按键消费掉。
                if(sheetFocus!=null) {
                    tablet.OpenApp(TabletApp.Supply);
                    RefreshCursor();
                    blockHeldKey=true;
                } else if(station!=null && station.spot==Spot.DishSink) {
                    if(model.StartWash()) { Sound(clickClip); TriggerCatAction("Use"); }
                    blockHeldKey=true;
                } else if(station!=null) {
                    if (!model.CanHold(station.spot))
                    {
                        Spot spot = station.spot;
                        bool filling = model.CanWorkPlate(model.At(spot));
                        bool collecting = spot == Spot.Delivery && model.moneyOnTable > 0;
                        bool pouring = KitchenModel.IsBakingSpot(spot) && model.held?.kind == Kind.Batter;
                        if (BlocksGenericStationDrop(spot))
                            model.message = "这里是加工器具。请把物件放到旁边的空台面。";
                        else if (model.Press(spot))
                        {
                            // Pickup/putdown/cash/customer entry owns this success. The
                            // legacy feedback tone remains only for unlisted successes.
                            if (!ObserveAudioNow()) Sound(clickClip);
                            TriggerCatAction(pouring ? "TurnPan" : filling ? "AddFilling" : collecting ? "Celebrate" : "Use");
                        }
                        blockHeldKey = true;
                    }
                } else if(floorFocus!=null) {
                    if(!CanWorkLooseItem) {
                        if (model.TryTapFilling(floorFocus.item)) { Sound(clickClip); TriggerCatAction("AddFilling"); }
                        else if(model.held==null) { PickFloor(); TriggerCatAction("Use"); }
                        else if(model.PutInPlate(floorFocus.item)) { Sound(clickClip); TriggerCatAction("Use"); }
                        else if(model.held.kind==Kind.Plate && KitchenModel.IsCake(floorFocus.item)) {
                            if (model.PutCakeInHeldPlate(floorFocus.item)) { RemoveLooseItem(); Sound(clickClip); TriggerCatAction("Use"); }
                        } else model.message="这里已有物件。先空出手，或换一块空台面。";
                        blockHeldKey=true;
                    }
                } else if(model.held!=null) {
                    if (countertopAimed || groundAimed) PlaceAtAim();
                    else if (formalWorld) DropToFloor();
                    else model.message = "对准附近的空台面或空地再放下。";
                    if(model.held==null) TriggerCatAction("Use");
                    blockHeldKey=true;
                }
            }
            if(f && !blockHeldKey && station!=null && model.CanHold(station.spot)) {
                FaceProcessingTarget(station.Placement());
                if (station.spot == Spot.Board || KitchenModel.IsStove(station.spot) || KitchenModel.IsBakingSpot(station.spot) || station.spot==Spot.Mixing || station.spot==Spot.Water) {
                    activeProcessingSpot=station.spot; processingEffectOrigin=station.Placement();
                }
                catActionUntil = 0;
                SetCatMotion(model.CanWorkPlate(model.At(station.spot)) ? "AddFilling" : station.spot == Spot.Board ? "PanChop" : "CookingLook");
                string before=model.held!=null?model.held.Name:"";
                Item audioItem=model.At(station.spot);
                Kind audioKindBefore=audioItem!=null?audioItem.kind:Kind.Bowl;
                bool audioWorkCalled=audioItem!=null && dt>0f;
                model.Work(station.spot,dt); working=true;
                bool audioCompleted=!model.CanHold(station.spot);
                if(audioWorkCalled) ObserveActualWork(station.spot,audioItem,audioKindBefore,audioCompleted);
                if(!model.CanHold(station.spot) || (model.held!=null && before!=model.held.Name)) { blockHeldKey=true; Sound(finishClip); }
            }
            if(f && !blockHeldKey && CanWorkLooseItem) {
                FaceProcessingTarget(floorFocus.transform.position);
                catActionUntil = 0;
                bool mixing = floorFocus.onCountertop && model.CanMix(floorFocus.item);
                SetCatMotion(mixing ? "CookingLook" : "AddFilling");
                Item audioMixItem=mixing?floorFocus.item:null;
                Kind audioMixKind=audioMixItem!=null?audioMixItem.kind:Kind.Bowl;
                if (mixing) { activeProcessingSpot=Spot.Mixing; processingEffectOrigin=floorFocus.transform.position; model.WorkMix(floorFocus.item,dt); } else model.WorkPlate(floorFocus.item,dt);
                working=true;
                if(mixing && dt>0f) ObserveActualCreamWork(audioMixItem,audioMixKind,!model.CanMix(floorFocus.item));
                if(!CanWorkLooseItem) { blockHeldKey=true; Sound(finishClip); }
            }
            if(foldDown) {
                bool folded=station!=null ? model.Fold(station.spot) : model.FoldPlate(floorFocus!=null ? floorFocus.item : model.held);
                if(folded) { Sound(clickClip); TriggerCatAction("Use"); }
            }
            processingLocked = working && (station != null ? model.CanHold(station.spot) : CanWorkLooseItem);
            CommitAudioWorkFrame();
            return working;
        }
        void LateUpdate()
        {
            if(panWorkEffects&&model!=null)panWorkEffects.PresentFires(world,model,Paused);
            UpdateWaterBowlVisibility();
            RefreshBusinessVisualReceivers();
            if (world == null || world.cat == null || world.cameraView == null || automated) return;
            if (!formalWorld) world.UpdateHeldAnchorPose();
            if (tabletPhotos && tabletPhotos.IsOpen) return;
            MoveCamera(false);
        }
        void MovePlayer(float dt)
        {
            Vector3 input=new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")); input=Vector3.ClampMagnitude(input,1);
            bool running=Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool slow=Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            DrivePlayer(input, running, slow, dt);
        }
        void DrivePlayer(Vector3 input, bool running, bool slow, float dt)
        {
            if(controller==null || world==null || world.cat==null || processingLocked) return;
            Vector3 move=Quaternion.Euler(0,yaw,0)*input;
            float speed=running ? 4.5f : slow ? 1.7f : 3.1f;
            if (move.sqrMagnitude > .01f)
            {
                catActionUntil = 0;
                nextIdleThought = Time.time + 14f;
                if (running) SetCatMotion(model.held == null ? "Run" : "CarryRun");
                else PlayCatWalk(slow ? .6f : 1f);
            }
            else if (Time.time >= catActionUntil)
            {
                if (nextIdleThought <= 0) nextIdleThought = Time.time + 14f;
                if (model.held == null && Time.time >= nextIdleThought) TriggerCatAction("Think");
                else SetCatMotion("Idle");
            }
            if(move.sqrMagnitude>.01f) world.cat.rotation=Quaternion.Slerp(world.cat.rotation,Quaternion.LookRotation(move),12*dt);
            verticalSpeed=controller.isGrounded?-2:verticalSpeed-20*dt;
            Vector3 horizontal=move*(speed*dt);
            // Before each actual opening, movement cannot cross into the outdoor footprint.
            // Completed days retain outdoor access for the owner's closing exploration.
            if(world.usingKitchenArt&&!model.DayOpen&&model.Business?.Closed!=true&&world.IsOutdoorPosition(world.cat.position+horizontal))horizontal=Vector3.zero;
            if(world.usingKitchenArt && !world.TryArtFloor(world.cat.position+horizontal,out _)) horizontal=Vector3.zero;
            controller.Move(horizontal+Vector3.up*(verticalSpeed*dt));
        }
        void PlayCatWalk(float speed)
        {
            if (!catMotion) return;

            AnimationState start = catMotion["WalkStart"];
            if (currentCatMotion == "WalkStart")
            {
                if (catMotion.IsPlaying("WalkStart") && start.time < start.length)
                {
                    start.speed = speed * start.length / .9f;
                    return;
                }
            }
            else if (currentCatMotion != "Walk" && currentCatMotion != "Run" && currentCatMotion != "CarryRun")
            {
                start.time = 0f;
                // Use the full take as a short transition so sustained movement reaches the gait loop.
                SetCatMotion("WalkStart", speed * start.length / .9f);
                return;
            }

            SetCatMotion("Walk", speed);
        }

        void SetCatMotion(string state, float speed = 1f)
        {
            if (!catMotion || Time.time < catActionUntil) return;
            AnimationState clip = catMotion[state];
            if (clip == null) return;
            clip.speed = speed;
            if (currentCatMotion == state && catMotion.IsPlaying(state)) return;
            catMotion.CrossFade(state, .14f);
            currentCatMotion = state;
        }
        void TriggerCatAction(string state)
        {
            if (!catMotion || catMotion.GetClip(state) == null) return;
            catMotion.Stop(state);
            catMotion.CrossFade(state, .08f);
            currentCatMotion = state;
            catActionUntil = Time.time + catMotion.GetClip(state).length;
            nextIdleThought = catActionUntil + 14f;
        }
        void MoveCamera(bool immediate)
        {
            if(world==null || world.cat==null || world.cameraView==null) return;
            Vector3 pivot=world.cat.position+Vector3.up*1.3f;
            Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
            // Stay below the artist's ceiling; the old graybox has no roof.
            Vector3 offset=rotation*new Vector3(.85f,.15f,world.usingKitchenArt?-2.2f:-3.7f);
            float length=offset.magnitude;
            if(Physics.SphereCast(pivot,.18f,offset.normalized,out RaycastHit hit,length,~(1<<2),QueryTriggerInteraction.Ignore)) length=Mathf.Max(.5f,hit.distance-.1f);
            Vector3 desired=pivot+offset.normalized*length;
            world.cameraView.transform.position=immediate?desired:Vector3.Lerp(world.cameraView.transform.position,desired,16*Time.unscaledDeltaTime);
            world.cameraView.transform.rotation=rotation;
        }
        float ClampCameraPitch(float value) => Mathf.Clamp(value, 8f, world.usingKitchenArt ? 74f : 58f);
        bool ClearInteractionLine(Vector3 target)
        {
            Vector3 eye=world.cat.position+Vector3.up*1.05f;
            Vector3 delta=target-eye;
            return !Physics.Raycast(eye,delta.normalized,Mathf.Max(0,delta.magnitude-.025f),~(1<<2),QueryTriggerInteraction.Ignore);
        }
        void FindFocus()
        {
            focus=null; floorFocus=null; sheetFocus=null; doorFocus=null;
            countertopAimed=false; groundAimed=false;
            if(world==null || world.cat==null || world.cameraView==null) { if(highlight) highlight.gameObject.SetActive(false); return; }
            // M4-D2：门碰撞体只在开店前参与射线；旧模式与开门后都不能挡住工位选择。
            if (world.door != null) {
                Collider doorCollider = world.door.GetComponent<Collider>();
                bool doorShouldBlock = CurrentDayPhase == DayPhase.PreOpen;
                if (doorCollider != null && doorCollider.enabled != doorShouldBlock) doorCollider.enabled = doorShouldBlock;
            }
            Ray ray=world.cameraView.ViewportPointToRay(new Vector3(.5f,.5f));
            if(Physics.Raycast(ray,out RaycastHit hit,9,~(1<<2),QueryTriggerInteraction.Collide)) {
                StationTarget candidate=hit.collider.GetComponentInParent<StationTarget>();
                var appliance=hit.collider.GetComponentInParent<KitchenApplianceTarget>();if(appliance)candidate=appliance.station;
                // An appliance's visible hit point is its interaction target. Its own
                // body must not occlude a line to a separate front-centre marker.
                if(appliance ? !hit.collider.isTrigger&&CanReachAppliance(appliance,hit.point) : candidate && FlatDistance(candidate.position,world.cat.position)<2.6f && (!candidate.binding || ClearInteractionLine(candidate.AimPosition))) focus=candidate;
                FloorTarget floor=hit.collider.GetComponentInParent<FloorTarget>();
                if(floor && FlatDistance(floor.transform.position,world.cat.position)<2.3f) floorFocus=floor;
                SceneOrderSheetBinding sheet=hit.collider.GetComponentInParent<SceneOrderSheetBinding>();
                if(sheet && FlatDistance(hit.point,world.cat.position)<2.6f && ClearInteractionLine(hit.point)) sheetFocus=sheet;
                DoorInteractable doorHit=hit.collider.GetComponentInParent<DoorInteractable>();
                if(doorHit && CurrentDayPhase==DayPhase.PreOpen && FlatDistance(doorHit.transform.position,world.cat.position)<3.2f && ClearInteractionLine(doorHit.AimPosition)) doorFocus=doorHit;
            }
            // A broad table trigger can sit in front of a visible appliance. Only
            // promote the first solid surface; walls and other assets still stop it.
            if(!floorFocus&&!sheetFocus&&!doorFocus&&(!focus||IsGeneralSurfaceStation(focus.spot)&&model.At(focus.spot)==null)&&
                Physics.Raycast(ray,out RaycastHit solid,9,~(1<<2),QueryTriggerInteraction.Ignore)) {
                var appliance=solid.collider.GetComponentInParent<KitchenApplianceTarget>();
                if(appliance && CanReachAppliance(appliance,solid.point)) { focus=appliance.station;floorFocus=null;sheetFocus=null;doorFocus=null; }
            }
            LookPastSurfaceMarker(ray);
            DetectPlacementSurface(ray);
            if (doorFocus != null) {
                SetModelHighlight(null, doorFocus.transform);
                if (highlight) highlight.gameObject.SetActive(false);
                return;
            }
            if (!formalWorld) { UpdateArtHighlight(); return; }
            SetModelHighlight(focus ? focus.sceneBinding : null);
            bool useModelHighlight=selectedModelRenderers.Count>0;
            // 正式模式不生成程序化描边框（highlight 为 null），只走美术模型高亮。
            if(highlight) highlight.gameObject.SetActive(focus!=null && !useModelHighlight);
            if(highlight && focus && !useModelHighlight) {
                SceneStationBinding binding=focus.sceneBinding;
                bool customOutline=binding && binding.overrideHighlight;
                Material outlineMaterial=world.Mat(customOutline?binding.highlightColor:new Color(.92f,.7f,.25f));
                for(int i=0;i<highlight.childCount;i++) {
                    Transform edge=highlight.GetChild(i);
                    edge.GetComponent<Renderer>().sharedMaterial=outlineMaterial;
                    Vector3 size=edge.localScale;
                    if(i<2) size.z=customOutline ? .08f : .035f;
                    else size.x=customOutline ? .08f : .035f;
                    edge.localScale=size;
                }
                if(focus.binding) {
                    highlight.position=focus.Placement();
                    highlight.rotation=focus.transform.rotation;
                    highlight.localScale=new Vector3(focus.binding.outlineSize.x/1.8f,1f,focus.binding.outlineSize.y/1.16f);
                } else if(binding && binding.overrideHighlight) {
                    highlight.position=binding.transform.TransformPoint(binding.highlightCenter);
                    highlight.rotation=binding.transform.rotation;
                    highlight.localScale=new Vector3(binding.highlightSize.x/1.8f,1f,binding.highlightSize.y/1.16f);
                } else {
                    // 正式工位按场景配置的台面高度抬高描边，旧工位沿用固定高度。
                    highlight.position=focus.position+Vector3.up*(focus.formalBinding?focus.counterHeight+.075f:1.115f);
                    highlight.rotation=focus.transform.rotation;
                    highlight.localScale=new Vector3(focus.spot==Spot.Trash || focus.spot==Spot.ExtinguisherShelf?.5f:1,1,1);
                }
            }
        }
        bool CanReachAppliance(KitchenApplianceTarget appliance,Vector3 point)
        {
            if(!appliance || !appliance.station || FlatDistance(point,world.cat.position)>=2.6f)return false;
            Vector3 eye=world.cat.position+Vector3.up*1.05f,delta=point-eye;
            foreach(var obstruction in Physics.RaycastAll(eye,delta.normalized,Mathf.Max(0,delta.magnitude-.025f),~(1<<2),QueryTriggerInteraction.Ignore)) {
                var node=obstruction.collider.transform;
                if(node.IsChildOf(appliance.transform)||node.IsChildOf(world.cat))continue;
                return false;
            }
            return true;
        }
        void UpdateArtHighlight()
        {
            if (sheetFocus) { SetModelHighlight(null); return; }
            if (floorFocus) { SetModelHighlight(null, floorFocus.transform); return; }
            StationTarget station = StationInteraction;
            if (!station) { SetModelHighlight(null); return; }
            if((KitchenModel.IsKitchenFridge(station.spot)||KitchenModel.IsColdStorageEntry(station.spot))&&station.binding){SetModelHighlight(null,station.binding.transform.parent);return;}
            Transform stock = world.StockVisual(station);
            if (stock) { SetModelHighlight(null, stock); return; }
            if (world.placedVisuals.TryGetValue(station.spot, out GameObject visibleItem))
            {
                SetModelHighlight(null, visibleItem.transform);
                return;
            }
            if (station.spot == Spot.PlateShelf && station.binding && model.At(Spot.PlateShelf)?.kind == Kind.Plate)
            {
                SetModelHighlight(null, station.binding.transform.parent);
                return;
            }
            if (station.sceneBinding && station.sceneBinding.highlightModels != null && station.sceneBinding.highlightModels.Length > 0)
            {
                SetModelHighlight(station.sceneBinding);
                return;
            }
            Spot spot = station.spot;
            bool smallAsset = !IsGeneralSurfaceStation(spot) && spot != Spot.Filling2 && spot != Spot.Delivery &&
                spot != Spot.SupplyWindow && spot != Spot.DishSink && spot != Spot.Water;
            SetModelHighlight(null, smallAsset && station.binding ? station.transform.parent : null);
        }

        void SetModelHighlight(SceneStationBinding binding, Transform item = null)
        {
            if(activeModelBinding==binding && activeHighlightedItem==item) return;
            foreach(Renderer renderer in selectedModelRenderers)
                if(renderer) renderer.sharedMaterials=modelBaseMaterials[renderer];
            selectedModelRenderers.Clear();
            modelBaseMaterials.Clear();
            activeModelBinding=binding;
            activeHighlightedItem=item;
            if (item)
            {
                HighlightRenderers(item, ItemHighlightColor, true);
                return;
            }
            if(!binding || world.kitchenArtRoot==null) return;
            if ((binding.spot == Spot.BowlShelf || binding.spot == Spot.PlateShelf) &&
                world.placedVisuals.TryGetValue(binding.spot, out var placed))
            {
                HighlightRenderers(placed.transform, binding.highlightColor);
                return;
            }
            if(binding.highlightModels==null) return;
            foreach(string modelName in binding.highlightModels)
            {
                Transform source = world.kitchenArtRoot.Find(modelName);
                if(source) HighlightRenderers(source, binding.highlightColor);
            }
        }
        void HighlightRenderers(Transform source, Color tint, bool blended = false)
        {
            foreach(Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
            {
                if(!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.GetComponent<TextMesh>() || modelBaseMaterials.ContainsKey(renderer)) continue;
                Material[] originals=renderer.sharedMaterials;
                var glowing=new Material[originals.Length];
                for(int i=0;i<originals.Length;i++)
                    glowing[i]=HighlightMaterial(originals[i],tint,blended);
                modelBaseMaterials.Add(renderer,originals);
                renderer.sharedMaterials=glowing;
                selectedModelRenderers.Add(renderer);
            }
        }
        Material HighlightMaterial(Material original,Color tint,bool blended)
        {
            if(!original) return null;
            if(!modelHighlightMaterials.TryGetValue(original,out Material glowing))
            {
                glowing=new Material(original);
                glowing.name=original.name+" · selected";
                glowing.EnableKeyword("_EMISSION");
                modelHighlightMaterials.Add(original,glowing);
            }
            if(glowing.HasProperty("_EmissionColor")) glowing.SetColor("_EmissionColor",tint*(blended ? .16f : 1.5f));
            if(glowing.HasProperty("_Color"))
                glowing.SetColor("_Color",Color.Lerp(original.GetColor("_Color"),tint,.45f));
            return glowing;
        }
        static float FlatDistance(Vector3 a,Vector3 b) { a.y=b.y=0; return Vector3.Distance(a,b); }
        public void DropToFloor()
        {
            if(formalWorld) { DropToFloorFormal(); return; }
            Vector3 p=world.cat.position+world.cat.forward*.85f;
            if (!world.TryArtFloor(p,out Vector3 ground)) { model.message="脚前没有可放置的地面。"; return; }
            p=ground+Vector3.up*.025f;
            if(Physics.CheckSphere(p+Vector3.up*.4f,.28f,~(1<<2),QueryTriggerInteraction.Ignore)) { model.message="脚前没有安全空位，请换一处放下。"; return; }
            foreach(var other in floorItems) if(FlatDistance(other.transform.position,p)<.65f) { model.message="这里已有物件，换个空位。"; return; }
            GameObject visual=world.ItemVisual(model.held,null,p); var floor=visual.AddComponent<FloorTarget>(); floor.item=model.held;
            var box=visual.AddComponent<BoxCollider>(); box.center=Vector3.up*.3f; box.size=new Vector3(.65f,.7f,.65f); box.isTrigger=true;
            floorItems.Add(floor); model.onFloor.Add(model.held); model.held=null; model.message="已放到脚前地面，低头对准后按 F 可拿回；散饼要先装盘才能加料和对折。"; ObserveAudioNow();
        }
        void PickFloor()
        {
            model.held=floorFocus.item;
            RemoveLooseItem();
            ObserveAudioNow();
        }
        void RemoveLooseItem()
        {
            model.onFloor.Remove(floorFocus.item);
            floorItems.Remove(floorFocus);
            floorFocus.gameObject.SetActive(false);
            Destroy(floorFocus.gameObject);
            floorFocus=null;
        }
        void Clear(Transform t) { foreach(Transform c in t) { c.gameObject.SetActive(false); Destroy(c.gameObject); } }
        public void RefreshVisuals(bool force=false)
        {
            if(formalWorld) { RefreshFormalVisuals(force); return; }
            world.RefreshStockDisplays(model);
            string key=ItemKey(model.held)+"|"+model.moneyOnTable+"|arrival:"+model.WaitingForCustomer+"|order:"+model.book.index+":"+model.served+":"+model.settled;
            // M2-W1：洗碗演出也要进缓存键，否则烟雾在 2 秒里只画第一帧、散不去。
            foreach (Spot spot in KitchenModel.BakingSpots) key+="|pan:"+model.PanPhase(spot);
            key+="|box:"+model.commerce.BoxWaiting;
            key+="|wash:"+(model.wash.Running?model.wash.Elapsed.ToString("0.00"):"-");
            foreach(var s in model.slots) key+="|"+s.Key+":"+ItemKey(s.Value);
            foreach(var f in floorItems) key+="|floor:"+ItemKey(f.item);
            if(!force && key==visualKey) return; visualKey=key;
            world.ShowOrder(model.DayOpen && !model.WaitingForCustomer ? model.book.Current : null);
            if (artistTutorial && customerArrival == null) world.SetCustomerVisible(model.DayOpen);
            SetModelHighlight(null);
            Clear(world.viewRoot); Clear(world.heldAnchor); Clear(world.foodRoot); Clear(world.washRoot);
            world.placedVisuals.Clear();
            foreach (var pair in model.slots)
            {
                Item item = pair.Value;
                if (item == null) continue;
                // The existing dish stack represents the empty plate at this station.
                if (!model.MustWashPlates && world.usingKitchenArt && pair.Key == Spot.PlateShelf && item.kind == Kind.Plate && item.cakes.Count == 0) continue;
                world.placedVisuals[pair.Key] = world.ItemVisual(item, world.viewRoot, world.stations[pair.Key].Placement(), pair.Key);
            }
            foreach(var f in floorItems) {
                Clear(f.transform); world.ItemVisual(f.item,f.transform,Vector3.zero); f.name=f.item.Name;
                if (f.onCountertop) FitLooseItemCollider(f);
            }
            if(model.held!=null) { var obj=world.ItemVisual(model.held,world.heldAnchor,Vector3.zero); obj.transform.localScale=Vector3.one*.8f; }
            foreach (Spot spot in KitchenModel.BakingSpots) {
                Item cake=model.CakeInPan(spot);
                if(cake==null) continue;
                var visual=world.ItemVisual(cake,world.foodRoot,world.stations[spot].Placement());
                visual.transform.localScale=Vector3.one*.56f;
                if(model.FireAt(spot)&&!panWorkEffects) world.StatusMarker("起火",visual.transform,Vector3.up*.42f);
            }
            if (model.commerce.BoxWaiting)
                world.DrawSupplyCarton();

            world.DrawPayment(model.moneyOnTable);
        }
        static string ItemKey(Item item)
        {
            if(item==null) return "-";
            string key=item.kind+":"+item.burnt+":"+item.contents.Count;
            // 加料外观按食材区分，不同食材同样份数也算不同外观
            foreach(Ingredient added in item.contents) key+="+"+added;
            foreach(Item cake in item.cakes) key+="["+ItemKey(cake)+"]";
            return key;
        }
        public void Restart()
        {
            // 正式回合统一走 Replay（回 SelectCat）；旧模式完整保留原重开语义。
            if(formalWorld) { Replay(); return; }
            RestartLegacy();
        }
        void RestartLegacy()
        {
            processingLocked=false;
            if(panWorkEffects) panWorkEffects.Present(world, null, false, false);
            ResetCookbook();
            model.Reset(); ResetAudioScene("legacy-restart"); foreach(var f in floorItems) if(f) Destroy(f.gameObject); floorItems.Clear();
            if(controller!=null) controller.enabled=false;
            if(world!=null && world.cat!=null) { world.cat.SetPositionAndRotation(world.SpawnPosition,world.SpawnRotation); }
            if(controller!=null) controller.enabled=true;
            yaw=world.SpawnRotation.eulerAngles.y; pitch=30; verticalSpeed=0; Array.Clear(lastPanStage,0,lastPanStage.Length); started=true; menuOpen=confirmRestart=false; tablet.Close(); blockHeldKey=true;
            catActionUntil = 0; nextIdleThought = 0; SetCatMotion("Idle");
            // M2-U2：重开不清设置，但购物车属于本轮（未下单的数量必须一起清掉）。
            cart.Reset();
            RefreshVisuals(true); MoveCamera(true); RefreshCursor();
        }
        /// <summary>
        /// U1 / 冻结点③：店灯开关。只改主光强度与环境光，不改任何计时或规则；
        /// 关灯后仍要能靠熟 / 焦的颜色与提示音辨认（`V12` 判，不在这里保证）。
        /// </summary>
        public void ApplyLights(bool on)
        {
            if(world!=null && world.sunLight!=null) world.sunLight.intensity=on?KitchenWorld.SunIntensityOn:KitchenWorld.SunIntensityOff;
            var ambient=on?KitchenWorld.AmbientOn:KitchenWorld.AmbientOff;
            RenderSettings.ambientLight=new Color(ambient,ambient*1.057f,ambient*1.028f);
        }
        /// <summary>
        /// 旧界面保留环境音乐总线；新版设置通过 AudioListener 统一控制音乐和 SFX。
        /// 音量换算唯一口径 = percent / 100（误差 ≤0.0001）。
        /// </summary>
        public void ApplyBgm(bool on,int percent)
        {
            // SettingsMasterAudio is the BGM-only settings store. Sound effects stay on
            // KitchenAudioManager's independent sources.
            if(settingsUi) { on=NiniUI.Integration.SettingsMasterAudio.Enabled; percent=NiniUI.Integration.SettingsMasterAudio.Volume; }
            if(AudioManager==null) return;
            AudioManager.SetMusicEnabled(on,LocalSettings.VolumeFromPercent(percent));
        }
        public void SetLights(bool on) { pref.lightsOn=on; pref.Save(); ApplyLights(on); }
        public void SetBgm(bool on)
        {
            if(settingsUi) { NiniUI.Integration.SettingsMasterAudio.SetEnabled(on); ApplyBgm(on,pref.musicVolume); return; }
            pref.bgmOn=on; pref.Save(); ApplyBgm(on,pref.musicVolume);
        }
        public bool SetMusicVolume(int percent)
        {
            if(settingsUi)
            {
                if(percent<0||percent>100)return false;
                NiniUI.Integration.SettingsMasterAudio.SetVolume(percent);
                ApplyBgm(NiniUI.Integration.SettingsMasterAudio.Enabled,percent);
                return true;
            }
            if(!pref.SetMusicVolume(percent)) return false;
            ApplyBgm(pref.bgmOn,pref.musicVolume); return true;
        }
        Texture2D pawCursor;
        bool pawCursorApplied;
        internal static readonly Vector2 PawCursorHotspot = new Vector2(24,6);
        void SetCursor(bool locked) {
            if (!pawCursorApplied) {
                pawCursor = Resources.Load<Texture2D>("UI/CatPawCursor");
                if (pawCursor) { Cursor.SetCursor(pawCursor,PawCursorHotspot,CursorMode.Auto); pawCursorApplied=true; }
            }
            Cursor.lockState=locked?CursorLockMode.Locked:CursorLockMode.None; Cursor.visible=!locked;
        }
        void OnApplicationFocus(bool focused)
        {
            RefreshCursor(focused);
            if(hudView!=null) hudView.Refresh(focused);
            if(AudioManager!=null) AudioManager.SetScenePaused(!focused || Paused);
        }

        /// <summary>HUD 读取交互目标的唯一入口，不暴露或修改工位选择状态。</summary>
        public HudState ReadHudState()
        {
            var state = new HudState { interactionVisible = started && !Paused };
            if(model==null) return state;
            if (doorFocus != null && CurrentDayPhase == DayPhase.PreOpen) {
                state.target = "店门";
                state.hint = "F · 开门营业";
                return state;
            }
            StationTarget station = StationInteraction;
            state.target = sheetFocus ? "订货板" : station ? station.title : floorFocus ? floorFocus.item.Name :
                countertopAimed ? "空台面" : groundAimed ? "地面" : "对准台面或物件";
            if(floorFocus && floorFocus.item.kind==Kind.Plate && floorFocus.item.cakes.Count>1) {
                int index=KitchenModel.TargetIndex(floorFocus.item);
                state.target+="　·　"+(index>0?"目标第 "+index+" / "+floorFocus.item.cakes.Count+" 份":"两份都已对折");
            }
            state.hint = sheetFocus ? "F · 打开订货" : station ? (BlocksGenericStationDrop(station.spot) ? "请放到旁边的空台面" : model.Hint(station.spot)) : floorFocus ? model.ItemHint(floorFocus.item)
                : model.held == null ? "靠近物件，把画面中央的小点对准它" : countertopAimed || groundAimed ? "F · 放下" + model.held.Name
                : "对准附近的空台面或空地";
            if(station && model.CanHold(station.spot)) {
                state.workVisible=true;
                state.workProgress=model.Progress(station.spot);
            } else if(CanWorkLooseItem) {
                state.workVisible=true;
                bool mixing = floorFocus.onCountertop && model.CanMix(floorFocus.item);
                Item work = mixing ? floorFocus.item : model.held;
                state.workProgress=work.progress/model.ProcessingDuration(work);
                if (mixing) state.hint = "按住 F · " + model.MixWorkName(floorFocus.item) + "（松开保留进度）";
            }
            return state;
        }
        void OnDestroy() {
            ResetCookbook();
            if(cookbook)Destroy(cookbook.gameObject);
            DisposeAudio();
            if(audioSource!=null) audioSource.Stop();
            if(bgmSource!=null) bgmSource.Stop();
            SetModelHighlight(null);
            foreach(Material material in modelHighlightMaterials.Values) if(material) Destroy(material);
            Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);
            Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
        }
        void Sound(AudioClip clip) { if(audioSource && clip) audioSource.PlayOneShot(clip); }
        AudioClip Tone(float frequency,float duration)
        {
            int count=(int)(22050*duration); float[] data=new float[count];
            for(int i=0;i<count;i++) data[i]=Mathf.Sin(2*Mathf.PI*frequency*i/22050f)*Mathf.Sin(Mathf.PI*i/count)*.22f;
            AudioClip clip=AudioClip.Create("Generated feedback",count,1,22050,false); clip.SetData(data,0); return clip;
        }
    }
}


