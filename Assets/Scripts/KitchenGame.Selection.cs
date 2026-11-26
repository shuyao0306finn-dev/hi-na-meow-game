using System;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D2：四猫选择与“确认后开局”的唯一核心边界。
    ///
    /// 选择阶段只改 <see cref="SelectedPlayerId"/>，不碰模型、经济、运动根或玩家 visual；
    /// 只有 <see cref="ConfirmPlayer(PlayerId)"/> 在正式资源门和选猫页表现都就绪时，
    /// 才替换 visual、复核正式绑定，并把 started 置真。D3 的结束页、返回选猫与重开清场不在这里实现。
    /// </summary>
    public partial class KitchenGame
    {
        const string DefaultPlayerDisplayName = "新老板";
        string playerSelectionIssue = string.Empty;
        bool playerStartInputGate;

        /// <summary>当前四卡所选外观。默认橘白；UI 只能经 <see cref="SelectPlayer(PlayerId)"/> 改写。</summary>
        public PlayerId SelectedPlayerId { get; private set; } = PlayerId.OrangeWhite;

        /// <summary>D2 只做默认名兜底；中文命名输入不在本期。</summary>
        public string PlayerDisplayName => string.IsNullOrEmpty(namedPlayer) ? DefaultPlayerDisplayName : namedPlayer;

        /// <summary>店名只读自模型店铺档案；模型尚未建立或店名为空时回落冻结默认名。</summary>
        public string ShopDisplayName
        {
            get
            {
                if (model != null && model.shop != null && !string.IsNullOrWhiteSpace(model.shop.shopName))
                    return model.shop.shopName;
                return ShopProfile.DefaultName;
            }
        }

        /// <summary>
        /// 正式选猫页的显示条件。刻意不依赖 FormalReady / FormalIssues：
        /// 83 项正式资源缺件时页面仍显示四卡契约页，只禁止确认，不禁止选择与退出。
        /// </summary>
        public bool PlayerSelectionOpen => !started && (formalWorld || OpeningUiEnabled && openingSelectionShown);

        /// <summary>
        /// 真正完成开局确认的运行外观 ID。初始为 null，只有所选 id 的 visual 已替换成功、
        /// 正式门与选猫页门再次全部通过后才写入；不能把 SelectedPlayerId 当成运行事实。
        /// </summary>
        public PlayerId? ConfirmedPlayerId { get; private set; }

        /// <summary>本回合已成功通过确认开局的次数；D2 内成功最多一次。</summary>
        public int PlayerStartsAccepted { get; private set; }

        /// <summary>
        /// 可读诊断，不提供写入入口。先返回最近一次选择/确认被拒的具体原因；
        /// 没有新失败时按当前正式资源与选猫页状态给出缺件说明。
        /// </summary>
        public string PlayerSelectionIssue
        {
            get
            {
                if (!string.IsNullOrEmpty(playerSelectionIssue)) return playerSelectionIssue;
                if (OpeningUiEnabled)
                    return CatModels.Player(SelectedPlayerId) ? string.Empty : "这只猫的厨房角色模型缺失。";
                if (!formalWorld) return "选猫页只在正式场景中可用。";
                if (started) return string.Empty;
                if (FormalBlocked)
                {
                    int count = FormalIssues == null ? 0 : FormalIssues.Length;
                    if (count > 0) return "正式资源未就绪（" + count + " 项）：" + FormalIssues[0];
                    return "正式资源未就绪，当前不能确认开始营业。";
                }
                if (catSelectionView == null) return "选猫页尚未安装，当前不能确认开始营业。";
                if (catSelectionView.Owner != this) return "选猫页未绑定当前游戏，当前不能确认开始营业。";
                if (!catSelectionView.PresentationReady) return "选猫页资源未就绪，当前不能确认开始营业。";
                return string.Empty;
            }
        }

        /// <summary>
        /// 只记录四卡选择。非法 id 或非选择阶段一律拒绝，当前选择保持不变。
        /// 缺件、缺 A1 页面时仍允许选择，让契约页能正常呈现与退出。
        /// </summary>
        public bool SelectPlayer(PlayerId id)
        {
            if (!PlayerSelectionOpen) return false;
            if (!IsValidPlayerId(id))
            {
                playerSelectionIssue = "无效的角色 ID：" + (int)id + "；当前选择保持不变。";
                return false;
            }

            SelectedPlayerId = id;
            playerSelectionIssue = string.Empty;
            return true;
        }

        /// <summary>
        /// 纯查询：id 必须有效且等于当前选择，正式绑定必须已就绪，选猫页必须自报 PresentationReady。
        /// 不替换 visual、不写 started，也不改模型。
        /// </summary>
        public bool CanConfirmPlayer(PlayerId id)
        {
            if (playerStartInputGate) return false;
            if (!PlayerSelectionOpen || PlayerStartsAccepted != 0 || ConfirmedPlayerId.HasValue) return false;
            if (!IsValidPlayerId(id) || id != SelectedPlayerId) return false;
            if (OpeningUiEnabled)
                return CatModels.Player(id) && world && world.catVisual && (fishOpening || SelectionViewOwnedAndReady());
            if (!FormalReady || FormalBlocked) return false;
            if (model == null || !model.EconomyEnabled) return false;
            if (world == null || world.formalPlayerRoot == null) return false;
            if (!SelectionViewOwnedAndReady()) return false;
            return true;
        }

        /// <summary>
        /// 正式开局的唯一确认入口。只替换 playerRoot 下的 visual，不重建运动根、不调用模型 Reset。
        /// 替换后若正式门变为阻塞，则保持 started=false 并返回失败；全部通过才允许开始营业。
        /// </summary>
        public bool ConfirmPlayer(PlayerId id)
        {
            if (!CanConfirmPlayer(id))
            {
                if (!OpeningUiEnabled) ExplainConfirmationFailure(id);
                return false;
            }

            if (!formalWorld && !ReplaceIntegratedPlayer(SelectedPlayerId)) return false;
            if (formalWorld) ReplacePlayerVisual(SelectedPlayerId);
            if (formalWorld && (!FormalReady || FormalBlocked))
            {
                playerSelectionIssue = "所选外观替换后正式资源未就绪；营业未开始。";
                return false;
            }
            if (!SelectionViewOwnedAndReady())
            {
                playerSelectionIssue = "所选外观替换后选猫页未绑定本游戏或表现未就绪；营业未开始。";
                return false;
            }

            // 到这里才产生开局事实。上面的失败路径都保留 ConfirmedPlayerId=null / started=false / 模型原状。
            ConfirmedPlayerId = SelectedPlayerId;
            started = true;
            if (model != null && model.EconomyEnabled) model.BeginPreOpenDay();
            BeginFirstDay();
            PlayerStartsAccepted++;
            menuOpen = false;
            confirmRestart = false;
            tablet.Close();
            playerSelectionIssue = string.Empty;

            // UI 点击或键盘确认可能和 F/E/确认键同帧；开局面板消失后先等这些键全部松开。
            playerStartInputGate = true;
            blockHeldKey = true;
            if (world != null) world.SetCustomerVisible(false);
            if (world != null && world.door != null) world.door.SetOpened(false);
            RefreshVisuals(true);
            RefreshCursor();
            return true;
        }

        /// <summary>
        /// 开局确认后的输入释放门。返回 true 表示 F/E/确认键尚未全部松开，调用方只需
        /// 把本帧厨房 F/E 输入视为未按下；它本身不是暂停源，模型 Tick 与既有 PauseGate 照旧。
        /// 只由正式确认路径启用，旧开场与旧烟测不经过这里。
        /// </summary>
        bool PlayerStartInputShouldHold()
        {
            if (!playerStartInputGate) return false;
            if (PlayerStartKeysHeld()) return true;
            playerStartInputGate = false;
            return false;
        }

        static bool PlayerStartKeysHeld()
        {
            return Input.GetKey(KeyCode.F) ||
                   Input.GetKey(KeyCode.E) ||
                   Input.GetKey(KeyCode.Return) ||
                   Input.GetKey(KeyCode.KeypadEnter) ||
                   Input.GetKey(KeyCode.Space);
        }

        void ExplainConfirmationFailure(PlayerId id)
        {
            if (!PlayerSelectionOpen) return;
            if (!IsValidPlayerId(id))
            {
                playerSelectionIssue = "无效的角色 ID：" + (int)id + "；营业未开始。";
                return;
            }
            if (id != SelectedPlayerId)
            {
                playerSelectionIssue = "确认角色与当前选择不一致；营业未开始。";
                return;
            }
            if (PlayerStartsAccepted != 0)
            {
                playerSelectionIssue = "本回合已经确认过开局；重复确认已忽略。";
                return;
            }
            if (!FormalReady || FormalBlocked)
            {
                int count = FormalIssues == null ? 0 : FormalIssues.Length;
                playerSelectionIssue = count > 0
                    ? "正式资源未就绪（" + count + " 项）：" + FormalIssues[0]
                    : "正式资源未就绪；营业未开始。";
                return;
            }
            if (model == null || !model.EconomyEnabled)
            {
                playerSelectionIssue = "正式经济模式未启用；营业未开始。";
                return;
            }
            if (world == null || world.formalPlayerRoot == null)
            {
                playerSelectionIssue = "正式玩家运动根未绑定；营业未开始。";
                return;
            }
            if (catSelectionView == null)
            {
                playerSelectionIssue = "选猫页尚未安装；营业未开始。";
                return;
            }
            if (catSelectionView.Owner != this)
            {
                playerSelectionIssue = "选猫页未绑定当前游戏；营业未开始。";
                return;
            }
            if (!catSelectionView.PresentationReady)
                playerSelectionIssue = "选猫页资源未就绪；营业未开始。";
        }

        bool SelectionViewOwnedAndReady()
        {
            return catSelectionView != null &&
                   catSelectionView.Owner == this &&
                   catSelectionView.PresentationReady;
        }

        static bool IsValidPlayerId(PlayerId id)
        {
            switch (id)
            {
                case PlayerId.Cow:
                case PlayerId.Siamese:
                case PlayerId.Tabby:
                case PlayerId.OrangeWhite:
                    return true;
                default:
                    return false;
            }
        }
    }
}
