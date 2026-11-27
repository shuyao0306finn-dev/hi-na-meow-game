using System;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D3 / 冻结点②：首日阶段、两态文案、结束页导航与正式回合重开。
    ///
    /// 阶段只读 <see cref="DayFlowState"/>；本文件不收款、不评分、不标已读。
    /// 选择页、结束页和重开确认共用 <see cref="M3ModalOpen"/>，营业暂停仍只由
    /// <see cref="PauseGate"/> 合成。正式重开不重建世界、场景或正式静态绑定。
    /// </summary>
    public partial class KitchenGame
    {
        /// <summary>
        /// 将来的 D4/D5 参与口：正式回合清理完成后通知一次旧/新回合 ID。
        /// 本期只发事实，不保存引导或音频状态，也不实现 D4/D5。
        /// </summary>
        public event Action<RoundResetFacts> RoundResetCompleted;

        /// <summary>
        /// 旧模式保持 Playing；正式未确认开局为 SelectCat；正式营业中只委托只读事实。
        /// </summary>
        public DayPhase CurrentDayPhase
        {
            get
            {
                var phase=DayFlowState.EvaluatePhase(model, started, model != null && model.DayOpen);
                return phase==DayPhase.EndOptions&&businessSummaryDismissed?DayPhase.Closing:phase;
            }
        }

        /// <summary>M4-D1：顾客显隐、订单 HUD 与交付门禁只读这一个开门事实。</summary>
        public bool BusinessOpen { get { return model != null && model.DayOpen; } }

        /// <summary>
        /// M4-D1/D2：开门的唯一判定点。D1 先冻结规则；D2 的门碰撞体只调用这里。
        /// 拒绝路径零修改，成功后才显示顾客、订单并开始等待计时。
        /// </summary>
        public bool TryOpenDoor()
        {
            if (model == null || !model.EconomyEnabled || !started) return false;
            if (CurrentDayPhase != DayPhase.PreOpen) return false;
            if (M3ModalOpen || menuOpen || tablet.IsOpen || ColdStorageOpen) return false;
            if (!FirstDayCanOpenDoor)
            {
                model.message = firstDay.Stage == PreOpenStage.Practice || firstDay.Stage == PreOpenStage.Move
                    ? "先把开门前练习做完，或点「跳过教学」；完成/跳过后才能开门。"
                    : "先把王大锤的开场和命名走完。";
                return false;
            }
            if(model.Business!=null&&model.Business.data.completedDay==0){
                if(businessSaves.TryRead(out var previous,out _)&&previous.rules.runId!=model.Business.data.runId)supersededBusinessRun=previous.rules.runId;
                if(!SaveBusinessCheckpoint("Opening"))return false;
            }
            if (!model.TryOpenDay()) return false;

            BeginCustomerArrival();
            model.message = model.WaitingForCustomer ? "顾客正在走向点单台。" : model.OrderLine();
            if (world != null) world.SetCustomerVisible(true);
            if (world != null && world.door != null) world.door.SetOpened(true);
            RefreshVisuals(true);
            RefreshCursor();
            return true;
        }

        /// <summary>
        /// M4-D3：EndOptions 的唯一结转入口。先把 nextDayApplied 置位再执行，
        /// 双击/连按只会成功一次；失败不吞库存、不重复加钱。
        /// </summary>
        public bool TryStartNextDay()
        {
            if (model == null || model.dayRuntime.nextDayApplied || !CanStartNextBusinessDay) return false;
            if (CurrentDayPhase != DayPhase.EndOptions && CurrentDayPhase != DayPhase.Closing) return false;

            model.dayRuntime.nextDayApplied = true;
            if (!model.BeginNextDay())
            {
                model.dayRuntime.nextDayApplied = false;
                return false;
            }

            firstDay.Reset();
            if(world!=null&&world.cat&&world.IsOutdoorPosition(world.cat.position)){
                Teleport(world.SpawnPosition);world.cat.rotation=world.SpawnRotation;yaw=world.SpawnRotation.eulerAngles.y;MoveCamera(true);
            }
            ResetCookbook();
            customerArrival?.PreserveDepartureOrReset();
            closingExploration=false;
            businessSummaryDismissed=businessPresentationCleared=false;
            model.dayRuntime.nextDayApplied=false;
            businessTutorial.Reset();
            tutorial.Reset(CurrentTutorialRoundId());
            tablet.Close();
            menuOpen = false;
            confirmRestart = false;
            playerStartInputGate = true;
            blockHeldKey = true;
            if (world != null)
            {
                if(customerArrival?.Leaving!=true)world.SetCustomerVisible(false);
                if (world.door != null&&customerArrival?.Leaving!=true) world.door.SetOpened(false);
            }
            RefreshVisuals(true);
            RefreshCursor();
            return true;
        }

        /// <summary>
        /// 正式选择页、结束页或重开确认打开时唯一的新增 PauseGate 输入。
        /// 平板、菜单和失焦仍各自保留原暂停语义。
        /// </summary>
        public bool M3ModalOpen
        {
            get
            {
                if (!formalWorld && !OpeningUiEnabled) return false;
                DayPhase phase = CurrentDayPhase;
                return phase == DayPhase.SelectCat || phase == DayPhase.EndOptions || phase==DayPhase.Bankrupt || BusinessSaveBlocked || confirmRestart;
            }
        }

        /// <summary>末款未收 / 已收两态文案；店名由核心按当前店铺档案格式化。</summary>
        public string DayEndMessage
        {
            get
            {
                DayPhase phase = CurrentDayPhase;
                if (phase == DayPhase.AwaitFinalMoney) return DayFlowState.EndUnpaidText;
                if (phase == DayPhase.EndOptions) return DayFlowState.FormatPaidText(ShopDisplayName);
                return string.Empty;
            }
        }

        /// <summary>结束页固定首日名次文案；只在两个日末阶段返回内容。</summary>
        public string DayRankMessage
        {
            get
            {
                if (!DayFlowState.IsEndPhase(CurrentDayPhase)) return string.Empty;
                int position = model != null && model.ranking > 0
                    ? model.ranking
                    : KitchenModel.TopRankingPosition;
                return DayFlowState.FormatRankText(position, ShopDisplayName);
            }
        }

        /// <summary>正式营业开始后，两个日末阶段均显示结束页；旧模式不显示。</summary>
        public bool EndStateVisible
        {
            get
            {
                return (formalWorld || OpeningUiEnabled) && started && DayFlowState.IsEndPhase(CurrentDayPhase);
            }
        }

        /// <summary>只把平板导航到评价页；不标已读、不另盖结束层。</summary>
        public bool OpenEndReviews()
        {
            return OpenEndApp(TabletApp.Reviews);
        }

        /// <summary>只把平板导航到排行榜；不改变排名、不标已读。</summary>
        public bool OpenEndRanking()
        {
            return OpenEndApp(TabletApp.Ranking);
        }

        /// <summary>
        /// 正式重开的唯一受理门。已确认开局后七个运行态都可调用一次；第一次清理后
        /// 回到 SelectCat，ConfirmedPlayerId/PlayerStartsAccepted 已清零，再次调用拒收。
        /// 运行时正式资源断链不回滚已确认事实，因此这里的清理不以 FormalBlocked 为前提。
        /// </summary>
        public bool Replay()
        {
            if(IsBankrupt||BusinessSaveBlocked)return false;
            if (OpeningUiEnabled) return ReplayOpeningShift();
            if (!formalWorld || model == null || !FormalRoundCanReset) return false;
            ResetFormalRound(true);
            return true;
        }

        /// <summary>
        /// 给诊断/未来回合参与方的显式清理入口。与 Replay 共用已确认回合门，
        /// 未确认的 SelectCat 不会被这里绕过；事件标记为诊断路径。
        /// </summary>
        public void ResetRoundAndReturnToSelection()
        {
            if (!formalWorld || model == null || !FormalRoundCanReset) return;
            ResetFormalRound(false);
        }

        bool FormalRoundCanReset
        {
            get
            {
                return started || ConfirmedPlayerId.HasValue || PlayerStartsAccepted > 0;
            }
        }

        bool OpenEndApp(TabletApp app)
        {
            if (CurrentDayPhase != DayPhase.EndOptions || tablet == null) return false;
            if (!tablet.OpenApp(app)) return false;
            RefreshCursor();
            return true;
        }

        void ResetFormalRound(bool replayAccepted)
        {
            string previousRoundId = model.reviews != null ? model.reviews.RoundId : string.Empty;

            // KitchenModel.Reset 保留为业务重置的唯一实现；这里只补回合外状态。
            ResetCookbook();
            ResetBusinessVisualPresentation();
            model.Reset();
            if (model.shop != null)
            {
                model.shop.shopName = ShopProfile.DefaultName;
                model.shop.coverKey = ShopProfile.DefaultCoverKey;
                model.shop.ownerName = ShopProfile.DefaultOwnerName;
            }

            SelectedPlayerId = PlayerId.OrangeWhite;
            ConfirmedPlayerId = null;
            PlayerStartsAccepted = 0;
            playerSelectionIssue = string.Empty;

            menuOpen = false;
            confirmRestart = false;
            tablet.Close();
            cart.Reset();
            // TabletView 的内部重建缓存跨回合保留；B 的复位接口必须在关闭平板、
            // 清购物车之后调用，否则旧轮评价行与 ID 会继续显示。
            if (tabletView != null) tabletView.ResetRoundView();

            ClearFormalRoundVisuals();
            ResetFormalPlayerAndCamera();

            started = false;
            playerStartInputGate = true;
            blockHeldKey = true;

            if (audioSource != null) audioSource.Stop();
            if (pref != null) ApplyBgm(pref.bgmOn, pref.musicVolume);

            RefreshVisuals(true);
            MoveCamera(true);
            RefreshCursor();

            RoundResetFacts facts = new RoundResetFacts(
                previousRoundId,
                model.reviews != null ? model.reviews.RoundId : string.Empty,
                SelectedPlayerId,
                formalWorld,
                replayAccepted);
            RaiseRoundResetCompleted(facts);
        }

        void ClearFormalRoundVisuals()
        {
            for (int i = floorItems.Count - 1; i >= 0; i--)
            {
                FloorTarget floor = floorItems[i];
                if (floor == null) continue;
                floor.gameObject.SetActive(false);
                Destroy(floor.gameObject);
            }
            floorItems.Clear();

            if (world != null)
            {
                ClearFormalRoot(world.viewRoot);
                ClearFormalRoot(world.heldAnchor);
                ClearFormalRoot(world.foodRoot);
                ClearFormalRoot(world.washRoot);
                ClearFormalRoot(world.formalEffectRoot);
                ClearFormalRoot(world.formalSupplyRoot);
                ClearFormalRoot(world.formalPaymentRoot);
            }

            focus = null;
            floorFocus = null;
            visualKey = string.Empty;
            if (highlight != null) highlight.gameObject.SetActive(false);
        }

        void ResetFormalPlayerAndCamera()
        {
            CharacterController movement = controller;
            if (world != null && world.formalController != null) movement = world.formalController;

            if (world != null && world.cat != null)
            {
                if (movement != null) movement.enabled = false;
                world.cat.position = KitchenWorld.StartPosition;
                world.cat.rotation = Quaternion.identity;
                if (movement != null) movement.enabled = true;
            }
            controller = movement;

            yaw = 0f;
            pitch = 30f;
            verticalSpeed = 0f;
            Array.Clear(lastPanStage, 0, lastPanStage.Length);
        }

        void RaiseRoundResetCompleted(RoundResetFacts facts)
        {
            Action<RoundResetFacts> handlers = RoundResetCompleted;
            if (handlers == null) return;
            Delegate[] list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try
                {
                    ((Action<RoundResetFacts>)list[i])(facts);
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
            }
        }
    }
}
