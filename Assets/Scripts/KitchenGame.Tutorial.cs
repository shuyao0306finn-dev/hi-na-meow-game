using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D4 基线 / M4-C2：正式模式非强制引导的唯一游戏层集成点。
    /// C2 只落文件、不接入 Awake/Update/HUD；T1/T2 才调用 InitializeTutorial/RefreshTutorial。
    ///
    /// 状态选择仍由 <see cref="TutorialState"/> 负责；本文件只处理正式门、帧采样、
    /// 当前可见快照、回合重置和 HUD 只读数据。旧模式不创建提示、不采样、不改 NextStep。
    /// </summary>
    public partial class KitchenGame
    {
        public readonly TutorialState tutorial = new TutorialState();
        TutorialHint displayedTutorial;
        bool tutorialInitialized;

        /// <summary>核心最近一次明确允许 HUD 显示的提示；暂停/阻塞时为 null。</summary>
        public TutorialHint DisplayedTutorial { get { return displayedTutorial; } }
        public bool TutorialDisplayed { get { return displayedTutorial != null; } }

        /// <summary>正式模式刷新入口的调用次数，供 Editor runtime 夹具核对早退路径确实采样。</summary>
        public int TutorialSampleCount { get; private set; }

        /// <summary>本回合成交的新提示次数；重复显示同一条不会再增加。</summary>
        public int TutorialPresentationCount { get; private set; }

        void InitializeTutorial()
        {
            if (tutorialInitialized) return;
            tutorialInitialized = true;
            displayedTutorial = null;
            tutorial.Reset(CurrentTutorialRoundId());
            RoundResetCompleted += HandleTutorialRoundReset;
        }

        void DisposeTutorial()
        {
            if (!tutorialInitialized) return;
            tutorialInitialized = false;
            RoundResetCompleted -= HandleTutorialRoundReset;
            displayedTutorial = null;
        }

        void HandleTutorialRoundReset(RoundResetFacts facts)
        {
            // D3 已完成业务重置并产生新回合 ID；这里立即清旧集合、本回合计数与游戏层快照。
            displayedTutorial = null;
            TutorialPresentationCount = 0;
            tutorial.Reset(facts.roundId);
        }

        /// <summary>
        /// 显式采样一次正式教程事实。生产 Update 传 <see cref="Paused"/>，失焦回调在
        /// 失焦当帧强制隐藏；Editor 夹具可传指定暂停值，但本方法不会写 started、
        /// PauseGate、menu/tablet 或模型。
        ///
        /// Refresh 只选提示；只有正式营业且 HUD 确实可用时，才由这里调用 PresentCurrent。
        /// 返回值为本轮 HUD 可展示的快照，被业务门隐藏时返回 null。
        /// </summary>
        public TutorialHint RefreshTutorial(bool paused)
        {
            if (!formalWorld)
            {
                displayedTutorial = null;
                return null;
            }

            TutorialSampleCount++;
            if (model == null)
            {
                displayedTutorial = null;
                return null;
            }

            // 先按传入的暂停事实更新状态。阻塞、未开局、日末等只关闭显示，
            // 不把提示记入已播集合，恢复后由下一帧模型事实重新选择。
            TutorialHint selected = tutorial.Refresh(model, paused);
            if (!TutorialPresentationAllowed(paused))
            {
                displayedTutorial = null;
                return null;
            }

            displayedTutorial = selected != null && !string.IsNullOrEmpty(selected.text)
                ? selected
                : null;
            if (displayedTutorial == null) return null;

            if (tutorial.PresentCurrent()) TutorialPresentationCount++;
            return displayedTutorial;
        }

        /// <summary>正式营业中的营业卡显示门；即时火情仍显示模型安全事实，不用提示覆盖。</summary>
        bool TutorialBusinessCardVisible()
        {
            if (!formalWorld) return true;
            if (model == null || !started || FormalBlocked) return false;
            if (Paused || CurrentDayPhase != DayPhase.Playing) return false;
            return true;
        }

        bool TutorialPresentationAllowed(bool paused)
        {
            if (model == null || !started || FormalBlocked) return false;
            if (CurrentDayPhase != DayPhase.Playing) return false;
            // 生产传入的 paused 与当前唯一 PauseGate 都必须放行；夹具不能绕过真实暂停。
            if (paused || Paused) return false;
            if (model.IsFire) return false;
            // PresentCurrent 只能在核心明确知道显示层可用时发生，绘制本身永不消费集合。
            bool hudAvailable = (hudView != null && hudView.isActiveAndEnabled)
                || cookingHud != null
                || (firstDayView != null && firstDayView.isActiveAndEnabled);
            if (!hudAvailable) return false;
            return true;
        }

        string CurrentTutorialRoundId()
        {
            if (model == null) return string.Empty;
            if (model.reviews != null && !string.IsNullOrEmpty(model.reviews.RoundId))
                return model.reviews.RoundId;
            if (model.commerce != null && !string.IsNullOrEmpty(model.commerce.RoundId))
                return model.commerce.RoundId;
            return string.Empty;
        }
    }
}
