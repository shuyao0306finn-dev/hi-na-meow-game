using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M4-T1/T2：首日教程的游戏层接线。导演只读事实；这里负责模态输入门、
    /// 移动采样、练习清理请求与开门门禁，并把 UI 挂在现有 Canvas 上。
    /// </summary>
    public partial class KitchenGame
    {
        public readonly FirstDayDirector firstDay = new FirstDayDirector();
        public readonly BusinessTutorialState businessTutorial = new BusinessTutorialState();
        public FirstDayTutorialView firstDayView;
        bool firstDayInitialized;
        bool practiceLedgerSnapshot;
        internal float explorationElapsed;
        internal const float ExplorationSeconds = 10f;
        int practiceFlourStart;
        int practicePotatoStart;

        public FirstDayDirector FirstDay { get { return firstDay; } }
        public BusinessTutorialState BusinessTutorial { get { return businessTutorial; } }
        public bool FirstDayActive { get { return TutorialRuntimeEnabled && started && firstDay.Active; } }
        public bool FirstDayModalOpen { get { return TutorialRuntimeEnabled && (artistTutorial ? artistTutorial.ModalOpen : firstDay.ModalOpen); } }
        public bool FirstDayCanOpenDoor { get { return !BusinessSaveBlocked && (model.BusinessDay>1 || model.Business!=null&&model.Business.data.allTeachingSkipped || !TutorialRuntimeEnabled || !firstDay.Active || firstDay.CanOpenDoor); } }

        void InitializeFirstDay()
        {
            if (firstDayInitialized) return;
            firstDayInitialized = true;
            firstDay.Reset();
            businessTutorial.Reset();
            tutorial.BindFirstDay(firstDay);
            RoundResetCompleted += HandleFirstDayRoundReset;
        }

        void HandleFirstDayRoundReset(RoundResetFacts facts)
        {
            customerArrival?.Reset();
            if (world && world.door) world.door.SetOpened(false);
            firstDay.Reset();
            explorationElapsed = 0f;
            practiceLedgerSnapshot = false;
            if (businessTutorial != null) businessTutorial.Reset();
            if (firstDayView != null) firstDayView.RefreshNow();
        }

        public void InstallFirstDayTutorial(Canvas canvas, CanvasScaler scaler)
        {
            if (canvas == null || firstDayView != null) return;
            if (OpeningUiEnabled && openingUiAssets.tutorial) { InstallArtistTutorial(canvas); return; }
            var go = new GameObject(FirstDayTutorialView.RootName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) SetLayerRecursive(go, uiLayer);
            firstDayView = go.AddComponent<FirstDayTutorialView>();
            firstDayView.Bind(this, canvas, scaler);
        }

        /// <summary>正式确认选猫后开始首日；非正式/旧开场不创建导演。</summary>
        void BeginFirstDay()
        {
            if (!TutorialRuntimeEnabled) return;
            explorationElapsed = 0f;
            firstDay.Begin();
            if (artistTutorial) artistTutorial.Begin();
            practiceLedgerSnapshot = false;
            if (businessTutorial != null) businessTutorial.Reset();
            tutorial.BindFirstDay(firstDay);
            blockHeldKey = true;
            if (firstDayView != null) firstDayView.RefreshNow();
            RefreshCursor();
        }

        /// <summary>空格/点击只续一个对白气泡；读完当前行后显示名字输入框。</summary>
        public bool FirstDayAdvanceDialogue()
        {
            if (!FirstDayModalOpen) return false;
            bool changed = firstDay.AdvanceDialogue();
            if (changed)
            {
                blockHeldKey = true;
                if (firstDayView != null) firstDayView.RefreshNow();
                RefreshCursor();
            }
            return changed;
        }

        /// <summary>
        /// 命名唯一写入口。老板名写入运行态，店名写入模型店铺档案；重复确认只返回成功，不覆盖旧值。
        /// 输入聚焦时 F/E/空格由 InputField 吃掉，本方法只处理确认。
        /// </summary>
        public bool FirstDayConfirmName(string text)
        {
            if (!TutorialRuntimeEnabled || !firstDay.ModalOpen || firstDay.NameField == FirstDayNameField.None)
                return false;

            string clean;
            string reason;
            bool ok;
            if (firstDay.NameField == FirstDayNameField.Boss)
            {
                ok = firstDay.TryConfirmBossName(text, out clean, out reason);
                if (ok) namedPlayer = clean;
            }
            else
            {
                ok = firstDay.TryConfirmShopName(text, out clean, out reason);
                if (ok && model != null && model.shop != null) model.shop.shopName = clean;
            }

            if (!ok)
            {
                if (firstDayView != null) firstDayView.SetNameError(reason);
                return false;
            }

            if (model != null && model.shop != null) model.shop.ownerName = firstDay.BossName;
            if (firstDayView != null)
            {
                firstDayView.SetNameError(string.Empty);
                firstDayView.RefreshNow();
            }
            // 店名确认后整段模态结束；老板名确认后还要继续 TXT-OPEN-03，因此仍保持模态。
            if (!firstDay.ModalOpen)
            {
                playerStartInputGate = true;
                blockHeldKey = true;
            }
            RefreshCursor();
            return true;
        }

        /// <summary>跳过按钮与 F 操作输入分离：第一次点击只进入二次确认。</summary>
        public bool FirstDayRequestSkip()
        {
            if (!TutorialRuntimeEnabled || !firstDay.Active) return false;
            bool skipped = firstDay.RequestSkipPractice();
            if (skipped) ApplyFirstDayPracticeCleanup();
            blockHeldKey = true;
            if (firstDayView != null) firstDayView.RefreshNow();
            RefreshCursor();
            return skipped;
        }

        /// <summary>每帧推进练习事实；清理请求在同一帧落到模型，失败路径不推进阶段。</summary>
        void TickFirstDay()
        {
            if (!TutorialRuntimeEnabled || !firstDay.Active) return;
            if (firstDay.Stage == PreOpenStage.Practice) { firstDay.Tick(model); if (artistTutorial && firstDay.Step == PracticeStep.Recycle) firstDay.CompletePractice(); }
            ApplyFirstDayPracticeCleanup();
        }

        void ApplyFirstDayPracticeCleanup()
        {
            if (!firstDay.NeedsPracticeCleanup || model == null) return;
            RecordPracticeTeachingCost();
            model.ClearPracticeItems();
            foreach (var loose in floorItems) if (loose) Destroy(loose.gameObject);
            floorItems.Clear();
            firstDay.MarkPracticeCleanupApplied();
            SavePreOpenStage("ReadyToOpen");
            RefreshVisuals(true);
            if (firstDayView != null) firstDayView.RefreshNow();
        }

        /// <summary>移动采样只在 Move 阶段累计；位移与视角变化由调用方按帧差提供。</summary>
        void ObserveFirstDayMovement(Vector3 before, Vector3 after, float yawDeltaDegrees, float elapsedSeconds = -1f)
        {
            if (!TutorialRuntimeEnabled || !firstDay.Active || firstDay.Stage != PreOpenStage.Move) return;
            if (Paused) return;
            explorationElapsed += Mathf.Max(0f, elapsedSeconds < 0f ? Time.deltaTime : elapsedSeconds);
            Vector3 delta = after - before;
            delta.y = 0f;
            if (!firstDay.ObserveMovement(delta.magnitude, Mathf.Abs(yawDeltaDegrees), explorationElapsed >= ExplorationSeconds, requireMovement: !artistTutorial)) return;
            if (model != null)
            {
                practiceFlourStart = model.flourStock;
                practicePotatoStart = model.potatoStock;
                practiceLedgerSnapshot = true;
            }
            blockHeldKey = true;
            if (firstDayView != null) firstDayView.RefreshNow();
        }

        /// <summary>练习开始时的面粉/土豆快照换算为实际教学成本；标准各一份 = 15。</summary>
        void RecordPracticeTeachingCost()
        {
            if (!practiceLedgerSnapshot || model == null) return;
            int usedFlour = Mathf.Max(0, practiceFlourStart - model.flourStock);
            int usedPotato = Mathf.Max(0, practicePotatoStart - model.potatoStock);
            int cost = usedFlour * KitchenModel.TeachingFlourUnitCost + usedPotato * KitchenModel.TeachingPotatoUnitCost;
            model.RecordTeachingCost(cost);
            practiceLedgerSnapshot = false;
        }

        /// <summary>营业中空格只推进教程气泡；平板/菜单/冷冻柜打开或火情时不消费。</summary>
        public bool AdvanceBusinessTutorialBubble()
        {
            if (!TutorialRuntimeEnabled || FirstDayModalOpen || Paused) return false;
            if (CurrentDayPhase != DayPhase.Playing || !businessTutorial.Active) return false;
            return businessTutorial.AdvanceBubble();
        }

        /// <summary>模态（开场/命名）只吃空格续气泡；F/E 在 Paused 早退后不会进入场景。</summary>
        void UpdateFirstDayModalInput()
        {
            if (!FirstDayModalOpen || firstDayView == null) return;
            if (firstDay.Stage != PreOpenStage.OpeningDialogue) return;
            if (!firstDayView.ModalInputReady) return;
            if (Input.GetKeyDown(KeyCode.Space)) FirstDayAdvanceDialogue();
        }
    }
}
