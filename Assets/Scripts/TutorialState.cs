using System;
using System.Collections.Generic;
using System.Globalization;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D4 基线 / M4-C2 扩项：一条引导的静态定义。文本只保留策划原文与秒数占位符，
    /// 实际秒数在生成快照时从模型配置读取，避免文案与 8 秒烘饼、2 秒加工脱节。
    /// </summary>
    public sealed class TutorialHintDef
    {
        public readonly string id;
        public readonly string trigger;
        public readonly string completion;
        public readonly string textTemplate;
        public readonly bool supply;

        public TutorialHintDef(string id, string trigger, string completion, string textTemplate, bool supply)
        {
            this.id = id;
            this.trigger = trigger;
            this.completion = completion;
            this.textTemplate = textTemplate;
            this.supply = supply;
        }

        /// <summary>
        /// 只替换秒数占位符；其余字符保持策划原文。
        /// TUT-02/04 取 processingSeconds，TUT-03 取 bakingStageSeconds，
        /// TUT-07A 取 WashState.Duration（洗碗演出的真实模型秒数）。
        /// </summary>
        public string Text(KitchenModel model)
        {
            float processing = model == null || model.config == null ? 2f : model.config.processingSeconds;
            float baking = model == null || model.config == null ? 8f : model.config.bakingStageSeconds;
            string owner = model == null || model.shop == null || string.IsNullOrEmpty(model.shop.ownerName)
                ? ShopProfile.DefaultOwnerName : model.shop.ownerName;
            string shop = model == null || model.shop == null || string.IsNullOrEmpty(model.shop.shopName)
                ? ShopProfile.DefaultName : model.shop.shopName;
            int rank = model == null || model.ranking <= 0 ? 1 : model.ranking;
            return (textTemplate ?? string.Empty)
                .Replace("{proc}", Seconds(processing))
                .Replace("{bake}", Seconds(baking))
                .Replace("{wash}", Seconds(WashState.Duration))
                .Replace("{老板名}", owner)
                .Replace("{店名}", shop)
                .Replace("{名次}", "第" + rank + "名");
        }

        static string Seconds(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return "?";
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 一次采样的只读提示快照。包含触发/完成事实，便于自动检查逐 ID 对账；
    /// 本对象不持有模型，也不会改变模型。
    /// </summary>
    public sealed class TutorialHint
    {
        public readonly string id;
        public readonly string text;
        public readonly string trigger;
        public readonly string completion;
        public readonly string roundId;
        public readonly string orderId;
        public readonly string reviewId;
        public readonly int orderIndex;
        public readonly bool supply;

        public TutorialHint(string id, string text, string trigger, string completion, string roundId,
                            string orderId, string reviewId, int orderIndex, bool supply)
        {
            this.id = id ?? string.Empty;
            this.text = text ?? string.Empty;
            this.trigger = trigger ?? string.Empty;
            this.completion = completion ?? string.Empty;
            this.roundId = roundId ?? string.Empty;
            this.orderId = orderId ?? string.Empty;
            this.reviewId = reviewId ?? string.Empty;
            this.orderIndex = orderIndex;
            this.supply = supply;
        }

        public TutorialEventFact ToEventFact()
        {
            return new TutorialEventFact(id, text, trigger, completion, roundId, orderId, reviewId, orderIndex, supply);
        }

        public string ToJson()
        {
            return "{\"roundId\":" + ReviewStore.Q(roundId)
                 + ",\"id\":" + ReviewStore.Q(id)
                 + ",\"kind\":" + ReviewStore.Q(supply ? "TXT-SUP" : "TUT")
                 + ",\"orderIndex\":" + orderIndex.ToString(CultureInfo.InvariantCulture)
                 + ",\"orderId\":" + ReviewStore.Q(orderId)
                 + ",\"reviewId\":" + ReviewStore.Q(reviewId)
                 + ",\"trigger\":" + ReviewStore.Q(trigger)
                 + ",\"completion\":" + ReviewStore.Q(completion)
                 + ",\"text\":" + ReviewStore.Q(text)
                 + "}";
        }
    }

    /// <summary>HintPresented 的事件事实快照；字段与 tutorial-events.csv 一一对应。</summary>
    public sealed class TutorialEventFact
    {
        public readonly string id;
        public readonly string text;
        public readonly string trigger;
        public readonly string completion;
        public readonly string roundId;
        public readonly string orderId;
        public readonly string reviewId;
        public readonly int orderIndex;
        public readonly bool supply;

        public TutorialEventFact(string id, string text, string trigger, string completion, string roundId,
                                 string orderId, string reviewId, int orderIndex, bool supply)
        {
            this.id = id ?? string.Empty;
            this.text = text ?? string.Empty;
            this.trigger = trigger ?? string.Empty;
            this.completion = completion ?? string.Empty;
            this.roundId = roundId ?? string.Empty;
            this.orderId = orderId ?? string.Empty;
            this.reviewId = reviewId ?? string.Empty;
            this.orderIndex = orderIndex;
            this.supply = supply;
        }

        public string ToJson()
        {
            return "{\"roundId\":" + ReviewStore.Q(roundId)
                 + ",\"id\":" + ReviewStore.Q(id)
                 + ",\"kind\":" + ReviewStore.Q(supply ? "TXT-SUP" : "TUT")
                 + ",\"orderIndex\":" + orderIndex.ToString(CultureInfo.InvariantCulture)
                 + ",\"orderId\":" + ReviewStore.Q(orderId)
                 + ",\"reviewId\":" + ReviewStore.Q(reviewId)
                 + ",\"trigger\":" + ReviewStore.Q(trigger)
                 + ",\"completion\":" + ReviewStore.Q(completion)
                 + ",\"text\":" + ReviewStore.Q(text)
                 + "}";
        }
    }

    /// <summary>
    /// M3-D4 / 冻结点④：非强制引导的唯一纯状态入口。
    ///
    /// 规则：
    /// - 只读 KitchenModel 事实；不扣料、不交付、不收款、不解锁、不标已读，也不阻塞 F/E。
    /// - Refresh 只选提示，不写已播集合；真正显示时由调用方执行 PresentCurrent。
    ///   因此 GUI 每帧重绘不会消耗提示，也不会把下一条挤出来。
    /// - 暂停时 Refresh 返回 null 并清空当前快照，但保留 playedRoundId 与已播集合；
    ///   恢复后按当时模型事实重选，已播和已完成/过时的步骤直接跳过。
    /// - 每个回合每个 ID 最多 Present 成功一次；回合 ID 取 reviews.RoundId（与订货同源），
    ///   Refresh 发现换回合会自动清空已播集合，重开也提供显式 Reset。
    /// - 11 个实际 TUT ID 始终有定义；即使当前因已完成而不播，也能单独调用
    ///   IsTriggered / IsCompleted 验证。
    /// </summary>
    public sealed class TutorialState
    {
        /// <summary>M3-D4 已发布的 11 个营业内 ID；本文件不改号、不改义。</summary>
        public const int TutorialIdCount = 11;
        /// <summary>M4-C2 新增的开店前/冷柜/冰箱 ID；只追加，不占用旧号。</summary>
        public const int ChapterIdCount = 6;
        public const int AllIdCount = TutorialIdCount + ChapterIdCount;
        public const string SupplyHintId = "TXT-SUP-01";

        public static readonly string[] TutorialIds = {
            "TUT-01", "TUT-02", "TUT-03", "TUT-04", "TUT-05",
            "TUT-07A", "TUT-05B", "TUT-06", "TUT-07", "TUT-08", "TUT-09",
        };

        /// <summary>M4-C2 追加的开店前与冷柜/冰箱提示；旧 11 个 ID 保持原顺序。</summary>
        public static readonly string[] ChapterIds = {
            "TUT-00A", "TUT-00B", "TUT-00C", "TUT-00D", "TUT-COLD-01", "TUT-COLD-02",
        };

        /// <summary>
        /// 策划表 16.3 的 11 行。文本保留原文，只有秒数占位符由模型配置生成。
        /// 07A 按模型真实洗碗语义校准：空手短按 F 启动，等 2 秒，方盘产到手上。
        /// </summary>
        public static readonly TutorialHintDef[] Definitions = {
            new TutorialHintDef("TUT-01", "首单开始，空手", "大碗内有粉",
                "拿起面糊大碗，去货架取面粉。", false),
            new TutorialHintDef("TUT-02", "大碗有粉无水", "已制成一大碗面糊",
                "到水池接水，再到面糊台按住F加工{proc}秒。烟雾散开，面糊就好了。", false),
            new TutorialHintDef("TUT-03", "已有面糊、饼锅空", "已开始烘饼",
                "拿面糊大碗对准空锅按F。倒糊摊匀、起泡、熟、焦共四个阶段，每段{bake}秒，记得看火候。", false),
            new TutorialHintDef("TUT-04", "锅烘制，土豆未熟", "熟土豆丝完成",
                "拿土豆到菜板切丝，再放炒锅炒熟。每次按住F加工{proc}秒，烟雾散开就能看到结果。", false),
            new TutorialHintDef("TUT-05", "饼熟", "饼已离锅",
                "饼熟啦！先空出双爪，对准锅按F拿出。可以先放桌上，记得装进白色方盘再加料。", false),
            new TutorialHintDef("TUT-07A", "饼已出锅，尚无可用干净方盘", "已取得干净方盘",
                "先空出双手，到水槽按一下F。等{wash}秒洗完，干净方盘就到手上啦。", false),
            new TutorialHintDef("TUT-05B", "已有干净方盘，展开饼尚未装盘", "目标饼已装盘",
                "把展开的饼放进白色方盘，再拿小碗加料。", false),
            new TutorialHintDef("TUT-06", "盘内展开饼与装熟丝小碗可用", "该饼已对折",
                "拿小碗对准盘里的饼按住F加工{proc}秒加土豆丝，做好后按E对折。", false),
            new TutorialHintDef("TUT-07", "盘中所需饼均已对折", "订单已交付",
                "这盘做好啦，送到出餐窗口吧。", false),
            new TutorialHintDef("TUT-08", "桌面有款", "该笔已收",
                "客人付款啦，别忘了按F收起金色小鱼干。", false),
            new TutorialHintDef("TUT-09", "首条未读评论", "本条已读",
                "右上角平板有新消息，点开店铺评价看看。", false),
        };

        /// <summary>
        /// M4-C2 章节扩项。C2 只冻结 ID、触发/完成文字与优先级；实际 IsTriggered/IsCompleted
        /// 由 T1/T2 接入 FirstDayDirector 后补齐，C2 不读 KitchenModel、不写模型。
        /// </summary>
        public static readonly TutorialHintDef[] ChapterDefinitions = {
            new TutorialHintDef("TUT-00A", "开场确认完成", "移动 0.5 米且视角变化 15°",
                "先用 WASD 走两步，再转动鼠标看看厨房。", false),
            new TutorialHintDef("TUT-00B", "移动完成", "练习开始",
                "开工前先练一手：调面糊、烙一张饼、装盘加料再对折。", false),
            new TutorialHintDef("TUT-00C", "练习饼已对折", "练习饼已回收",
                "把练习饼放到回收点，放心，不会算进今天的账。", false),
            new TutorialHintDef("TUT-00D", "练习完成或已跳过", "已开门",
                "走到店门，对准门按 F 开门营业。", false),
            new TutorialHintDef("TUT-COLD-01", "第三单需要草莓与奶油", "已从冷冻柜取到整颗草莓和淡奶油",
                "空手去仓库冷冻柜拿一颗草莓，再拿空小碗取淡奶油。", false),
            new TutorialHintDef("TUT-COLD-02", "手持整颗草莓、神奇冰箱空闲", "已用空小碗取到草莓酱",
                "对准神奇的冰箱按 F 送草莓进去，再按住 F 两秒；变好后用空小碗接住。", false),
        };

        /// <summary>
        /// 第二单供给说明。它不是第 12 个 TUT，只把既有“免费学习 → 订货 → 收货”
        /// 说清楚；不调用 TryUnlock、TrySubmitOrder 或 TryReceiveBox。
        /// </summary>
        public static readonly TutorialHintDef SupplyDefinition = new TutorialHintDef(
            SupplyHintId,
            "第二单要用其他配菜，且尚未具备可用供给",
            "当前所需配料已解锁、库存齐且无待收箱",
            "第二单：Tab → 上新免费学习五项 → 订货下单。关平板后到补货窗按 F 收货。",
            true);

        readonly HashSet<string> played = new HashSet<string>(StringComparer.Ordinal);
        FirstDayDirector firstDay;
        string playedRoundId = string.Empty;
        TutorialHint current;
        string activeId = string.Empty;
        string reviewTargetId = string.Empty;
        string reviewTargetOrderId = string.Empty;
        bool paused;
        TutorialEventFact lastPresented;

        public event Action<TutorialEventFact> HintPresented;

        /// <summary>T1/T2：绑定首日导演后，TUT-00A..D 的触发/完成改由导演事实回答。</summary>
        public void BindFirstDay(FirstDayDirector director) { firstDay = director; }

        public TutorialHint Current { get { return current; } }
        public string CurrentId { get { return current == null ? string.Empty : current.id; } }
        public string CurrentHint { get { return current == null ? string.Empty : current.text; } }
        public string ActiveId { get { return activeId; } }
        public bool HasActive { get { return !string.IsNullOrEmpty(activeId); } }
        public string ReviewTargetId { get { return reviewTargetId; } }
        public bool IsPaused { get { return paused; } }
        public string PlayedRoundId { get { return playedRoundId; } }
        public int PlayedCount { get { return played.Count; } }
        public TutorialEventFact LastPresented { get { return lastPresented; } }

        /// <summary>本回合已播 ID 的稳定快照（按字典序），调用方不能改内部集合。</summary>
        public IReadOnlyCollection<string> PlayedIds
        {
            get
            {
                var copy = new List<string>(played);
                copy.Sort(StringComparer.Ordinal);
                return copy.AsReadOnly();
            }
        }

        public bool WasPlayed(string id)
        {
            return !string.IsNullOrEmpty(id) && played.Contains(id);
        }

        /// <summary>重开清场：已播集合、当前快照、未读目标与上次事件全部归零。</summary>
        public void Reset()
        {
            played.Clear();
            playedRoundId = string.Empty;
            current = null;
            activeId = string.Empty;
            reviewTargetId = string.Empty;
            reviewTargetOrderId = string.Empty;
            paused = false;
            lastPresented = null;
        }

        /// <summary>重开时若已知新回合 ID，可直接绑定；随后 Refresh 不会再次误清。</summary>
        public void Reset(string nextRoundId)
        {
            Reset();
            playedRoundId = string.IsNullOrEmpty(nextRoundId) ? string.Empty : nextRoundId;
        }

        /// <summary>
        /// 只读采样。已激活的提示在暂停时仅隐藏 Current，活动身份与已播集合都保留；
        /// 恢复后若事实仍适用，继续显示同一条。更高优先级的熟饼/付款/评价可接管。
        /// Refresh 不写已播集合；真正显示后调用 PresentCurrent。
        /// </summary>
        public TutorialHint Refresh(KitchenModel model, bool paused)
        {
            this.paused = paused;
            if (model == null)
            {
                current = null;
                return null;
            }

            if (paused)
            {
                // 只隐藏显示，不推进、不消耗 activeId 或 played。
                current = null;
                return null;
            }

            string round = RoundIdOf(model);
            if (!string.Equals(round, playedRoundId, StringComparison.Ordinal))
            {
                played.Clear();
                playedRoundId = round;
                activeId = string.Empty;
                reviewTargetId = string.Empty;
                reviewTargetOrderId = string.Empty;
                current = null;
            }

            // 火情由模型 HUD/场景负责；不保留旧营业教程，也不在这时新播。
            if (model.IsFire)
            {
                activeId = string.Empty;
                current = null;
                return null;
            }

            // 熟饼、收款、未读评价等更高优先级事实可以替换当前提示。
            string replacement = SelectCandidate(model, activeId, true);
            if (!string.IsNullOrEmpty(replacement))
            {
                Activate(replacement, model);
                current = MakeHint(replacement, model);
                return current;
            }

            if (!string.IsNullOrEmpty(activeId))
            {
                // 已激活提示不要求“首次触发”继续成立；例如拿起大碗后仍应显示到有粉。
                if (!IsCompleted(activeId, model) && IsActiveRelevant(activeId, model))
                {
                    current = MakeHint(activeId, model);
                    if (current != null) return current;
                }

                activeId = string.Empty;
                current = null;
            }

            string next = SelectCandidate(model, string.Empty, false);
            if (string.IsNullOrEmpty(next))
            {
                current = null;
                return null;
            }

            Activate(next, model);
            current = MakeHint(next, model);
            return current;
        }

        /// <summary>
        /// 仅在提示真正显示后调用。每回合同一 ID 第一次返回 true，之后返回 false；
        /// 它不会清空 activeId，因此后续 Refresh 仍保留这条提示直到完成或事实过期。
        /// </summary>
        public bool PresentCurrent()
        {
            if (current == null || string.IsNullOrEmpty(current.id)) return false;
            if (!played.Add(current.id)) return false;

            lastPresented = current.ToEventFact();
            Action<TutorialEventFact> handlers = HintPresented;
            if (handlers != null) handlers(lastPresented);
            return true;
        }

        /// <summary>
        /// 激活后的持续条件。与 IsTriggered 分开：首次触发可以依赖“空手”等入口事实，
        /// 激活后应允许玩家拿起大碗、接水等中间动作，直到完成或目标明确失效。
        /// </summary>
        public bool IsActiveRelevant(string id, KitchenModel model)
        {
            if (model == null || string.IsNullOrEmpty(id) || model.IsFire) return false;

            switch (id)
            {
                case "TUT-01":
                    return FirstOrderInProgress(model)
                        && model.pan == null
                        && !HasLooseCake(model)
                        && !HasPlatedCake(model)
                        && !HasKind(model, Kind.FlourBowl)
                        && !HasKind(model, Kind.WetBowl)
                        && !HasKind(model, Kind.Batter);
                case "TUT-02":
                    return FirstOrderInProgress(model)
                        && (HasKind(model, Kind.FlourBowl) || HasKind(model, Kind.WetBowl))
                        && !HasKind(model, Kind.Batter)
                        && model.pan == null
                        && !HasLooseCake(model)
                        && !HasPlatedCake(model);
                case "TUT-03":
                    return FirstOrderInProgress(model)
                        && model.pan == null
                        && HasKind(model, Kind.Batter)
                        && !HasLooseCake(model)
                        && !HasPlatedCake(model);
                case "TUT-04":
                    return model.pan != null
                        && model.bakeTime + 0.0001f < 2f * model.config.bakingStageSeconds
                        && !HasPreparedPotato(model);
                case "TUT-05":
                    return model.pan != null
                        && model.bakeTime + 0.0001f >= 2f * model.config.bakingStageSeconds
                        && model.bakeTime < 3f * model.config.bakingStageSeconds;
                case "TUT-07A":
                    return HasLooseOpenCake(model) && !HasCleanPlate(model);
                case "TUT-05B":
                    return HasCleanPlate(model)
                        && HasLooseOpenCake(model)
                        && !HasOpenCakeInPlate(model);
                case "TUT-06":
                    return HasOpenCakeInPlate(model)
                        && (HasKind(model, Kind.CookedPotato) || HasPotatoInOpenCakeInPlate(model));
                case "TUT-07":
                    return !model.served && HasMatchedPlate(model);
                case "TUT-08":
                    return model.served && model.moneyOnTable > 0;
                case "TUT-09":
                    return TargetReviewIsUnread(model);
                case "TUT-00A":
                    return firstDay != null && firstDay.Active && !firstDay.MoveDone
                        && firstDay.Stage == PreOpenStage.Move;
                case "TUT-00B":
                    return firstDay != null && firstDay.Active && firstDay.Stage == PreOpenStage.Practice
                        && firstDay.Step == PracticeStep.Batter;
                case "TUT-00C":
                    return firstDay != null && firstDay.Active && firstDay.Stage == PreOpenStage.Practice
                        && firstDay.Step == PracticeStep.Recycle;
                case "TUT-00D":
                    return firstDay != null && firstDay.Active && firstDay.Stage == PreOpenStage.ReadyToOpen;
                case "TUT-COLD-01":
                    return Cold01Active(model);
                case "TUT-COLD-02":
                    return Cold02Active(model);
                case SupplyHintId:
                    return SupplyTriggered(model);
                default:
                    return false;
            }
        }

        public static TutorialHintDef DefinitionOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (string.Equals(id, SupplyDefinition.id, StringComparison.Ordinal)) return SupplyDefinition;
            for (int i = 0; i < Definitions.Length; i++)
                if (string.Equals(Definitions[i].id, id, StringComparison.Ordinal)) return Definitions[i];
            for (int i = 0; i < ChapterDefinitions.Length; i++)
                if (string.Equals(ChapterDefinitions[i].id, id, StringComparison.Ordinal)) return ChapterDefinitions[i];
            return null;
        }

        /// <summary>
        /// 纯首次触发事实。TUT-01/02/03 只在首单且尚未开始烘饼/出现饼时成立，
        /// 防止面糊已倒进锅后因“空手且无大碗”倒退叫玩家取面粉。
        /// </summary>
        public bool IsTriggered(string id, KitchenModel model)
        {
            if (model == null || string.IsNullOrEmpty(id) || model.IsFire) return false;

            switch (id)
            {
                case "TUT-01":
                    return FirstOrderInProgress(model)
                        && model.held == null
                        && model.pan == null
                        && !HasLooseCake(model)
                        && !HasPlatedCake(model)
                        && !HasKind(model, Kind.FlourBowl)
                        && !HasKind(model, Kind.WetBowl)
                        && !HasKind(model, Kind.Batter);
                case "TUT-02":
                    return FirstOrderInProgress(model)
                        && model.pan == null
                        && !HasLooseCake(model)
                        && !HasPlatedCake(model)
                        && HasKind(model, Kind.FlourBowl)
                        && !HasKind(model, Kind.WetBowl)
                        && !HasKind(model, Kind.Batter);
                case "TUT-03":
                    return FirstOrderInProgress(model)
                        && model.pan == null
                        && !HasLooseCake(model)
                        && !HasPlatedCake(model)
                        && HasKind(model, Kind.Batter);
                case "TUT-04":
                    // 只教“未熟阶段”的配菜准备；16 秒后改由熟饼提示接管，焦/火不重教切土豆。
                    return model.pan != null
                        && model.bakeTime + 0.0001f < 2f * model.config.bakingStageSeconds
                        && !HasPreparedPotato(model);
                case "TUT-05":
                    return model.pan != null
                        && model.bakeTime + 0.0001f >= 2f * model.config.bakingStageSeconds
                        && model.bakeTime < 3f * model.config.bakingStageSeconds;
                case "TUT-07A":
                    // 只有真正散落的展开饼缺净盘才教洗碗；盘在初始 PlateShelf 时不会误出。
                    return HasLooseOpenCake(model) && !HasCleanPlate(model);
                case "TUT-05B":
                    return HasCleanPlate(model)
                        && HasLooseOpenCake(model)
                        && !HasOpenCakeInPlate(model);
                case "TUT-06":
                    // 要么手里/桌上确有熟土豆丝小碗，要么该展开饼已经加了土豆丝；
                    // 后者即使小碗已变成空碗，也仍需显示对折说明。
                    return HasOpenCakeInPlate(model)
                        && (HasKind(model, Kind.CookedPotato) || HasPotatoInOpenCakeInPlate(model));
                case "TUT-07":
                    return !model.served && HasMatchedPlate(model);
                case "TUT-08":
                    return model.served && model.moneyOnTable > 0;
                case "TUT-09":
                    return model.reviews != null && model.reviews.HasUnread;
                case "TUT-00A":
                    return firstDay != null && firstDay.Active && !firstDay.MoveDone
                        && firstDay.Stage == PreOpenStage.Move;
                case "TUT-00B":
                    return firstDay != null && firstDay.Active && firstDay.Stage == PreOpenStage.Practice
                        && firstDay.Step == PracticeStep.Batter;
                case "TUT-00C":
                    return firstDay != null && firstDay.Active && firstDay.Stage == PreOpenStage.Practice
                        && firstDay.Step == PracticeStep.Recycle;
                case "TUT-00D":
                    return firstDay != null && firstDay.Active && firstDay.Stage == PreOpenStage.ReadyToOpen;
                case "TUT-COLD-01":
                    return Cold01Active(model);
                case "TUT-COLD-02":
                    return Cold02Active(model);
                case SupplyHintId:
                    return SupplyTriggered(model);
                default:
                    return false;
            }
        }

        /// <summary>
        /// 纯完成事实；不读取本类的已播集合，便于逐 ID 单独测试。
        /// TUT-09 绑定首次选中时的 reviewId：该条标读即完成，后续新未读不会续用同一提示。
        /// </summary>
        public bool IsCompleted(string id, KitchenModel model)
        {
            if (model == null || string.IsNullOrEmpty(id)) return false;

            switch (id)
            {
                case "TUT-01":
                    return HasKind(model, Kind.FlourBowl)
                        || HasKind(model, Kind.WetBowl)
                        || HasKind(model, Kind.Batter);
                case "TUT-02":
                    return HasKind(model, Kind.Batter);
                case "TUT-03":
                    return model.pan != null;
                case "TUT-04":
                    return HasPreparedPotato(model);
                case "TUT-05":
                    return model.pan == null;
                case "TUT-07A":
                    return HasCleanPlate(model);
                case "TUT-05B":
                    return HasPlatedCake(model);
                case "TUT-06":
                    // 只有盘里确实出现对折饼才算完成；仍然存在展开饼时不算。
                    return !HasOpenCakeInPlate(model) && HasFoldedCakeInPlate(model);
                case "TUT-07":
                    return model.served;
                case "TUT-08":
                    return model.moneyOnTable <= 0;
                case "TUT-09":
                    return TargetReviewIsRead(model);
                case "TUT-00A":
                    return firstDay == null || !firstDay.Active || firstDay.Stage != PreOpenStage.Move;
                case "TUT-00B":
                    return firstDay == null || !firstDay.Active || firstDay.Stage != PreOpenStage.Practice
                        || firstDay.Step != PracticeStep.Batter;
                case "TUT-00C":
                    return firstDay == null || !firstDay.Active || firstDay.PracticeClosed
                        || firstDay.Stage != PreOpenStage.Practice;
                case "TUT-00D":
                    return model.DayOpen;
                case "TUT-COLD-01":
                    return Cold01Completed(model);
                case "TUT-COLD-02":
                    return Cold02Completed(model);
                case SupplyHintId:
                    return SupplyCompleted(model);
                default:
                    return false;
            }
        }

        static bool ThirdOrderActive(KitchenModel model)
        {
            return model.book != null && model.book.index == 2 && !model.book.Done && !model.served;
        }

        static bool Cold01Active(KitchenModel model)
        {
            return ThirdOrderActive(model) && model.magicFridge.phase == MagicFridgePhase.Idle
                && !HasKind(model, Kind.Strawberry) && !HasKind(model, Kind.StrawberryJar);
        }

        static bool Cold01Completed(KitchenModel model)
        {
            return HasKind(model, Kind.Strawberry) || HasKind(model, Kind.StrawberryJar)
                || model.magicFridge.phase != MagicFridgePhase.Idle;
        }

        static bool Cold02Active(KitchenModel model)
        {
            if (!ThirdOrderActive(model) || HasKind(model, Kind.StrawberryJar) || HasStrawberryInCake(model))
                return false;
            return HasKind(model, Kind.Strawberry) || model.magicFridge.phase != MagicFridgePhase.Idle;
        }

        static bool Cold02Completed(KitchenModel model)
        {
            return HasKind(model, Kind.StrawberryJar) || HasStrawberryInCake(model);
        }

        static bool HasStrawberryInCake(KitchenModel model)
        {
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (ContainsIngredient(pair.Value, Ingredient.Strawberry)) return true;
            if (model.held != null && ContainsIngredient(model.held, Ingredient.Strawberry)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (ContainsIngredient(model.onFloor[i], Ingredient.Strawberry)) return true;
            return false;
        }

        static bool ContainsIngredient(Item item, Ingredient id)
        {
            if (item == null) return false;
            if (item.contents != null && item.contents.Contains(id)) return true;
            if (item.kind != Kind.Plate || item.cakes == null) return false;
            for (int i = 0; i < item.cakes.Count; i++)
                if (item.cakes[i] != null && item.cakes[i].contents != null && item.cakes[i].contents.Contains(id))
                    return true;
            return false;
        }

        // 熟饼/收款/评价/供给优先；静态数组避免 GUI 每帧新建。
        static readonly string[] Priority = {
            "TUT-00D", "TUT-00C", "TUT-00B", "TUT-00A",
            "TUT-COLD-02", "TUT-COLD-01",
            "TUT-05", "TUT-08", SupplyHintId, "TUT-09",
            "TUT-07", "TUT-06", "TUT-05B", "TUT-07A",
            "TUT-04", "TUT-03", "TUT-02", "TUT-01",
        };

        /// <summary>C2 取证用：优先级只读快照；顺序即实际选择顺序。</summary>
        public static IReadOnlyList<string> PriorityIds { get { return Array.AsReadOnly(Priority); } }

        /// <summary>C2 取证用：累计 17 个 ID 的稳定快照，不暴露内部集合。</summary>
        public static IReadOnlyCollection<string> AllIds
        {
            get
            {
                var ids = new List<string>(AllIdCount);
                ids.AddRange(ChapterIds);
                ids.AddRange(TutorialIds);
                return ids.AsReadOnly();
            }
        }


        string SelectCandidate(KitchenModel model, string active, bool onlyHigher)
        {
            int limit = Priority.Length;
            if (onlyHigher)
            {
                if (string.IsNullOrEmpty(active)) return string.Empty;
                int rank = PriorityIndex(active);
                if (rank <= 0) return string.Empty;
                limit = rank;
            }

            for (int i = 0; i < limit; i++)
            {
                string id = Priority[i];
                if (played.Contains(id)) continue;
                if (!IsTriggered(id, model)) continue;
                if (IsCompleted(id, model)) continue;
                return id;
            }
            return string.Empty;
        }

        void Activate(string id, KitchenModel model)
        {
            activeId = id;
            if (string.Equals(id, "TUT-09", StringComparison.Ordinal))
                CaptureReviewTarget(model);
        }

        static int PriorityIndex(string id)
        {
            for (int i = 0; i < Priority.Length; i++)
                if (string.Equals(Priority[i], id, StringComparison.Ordinal)) return i;
            return -1;
        }

        TutorialHint MakeHint(string id, KitchenModel model)
        {
            TutorialHintDef def = DefinitionOf(id);
            if (def == null) return null;

            string reviewId = string.Empty;
            string orderId = model.Order == null ? string.Empty : model.Order.id;
            if (string.Equals(id, "TUT-09", StringComparison.Ordinal))
            {
                ReviewEntry entry = string.IsNullOrEmpty(reviewTargetId)
                    ? FirstUnread(model)
                    : model.reviews.Find(reviewTargetId);
                if (entry != null)
                {
                    reviewId = entry.reviewId;
                    orderId = entry.orderId;
                }
            }

            return new TutorialHint(id, def.Text(model), def.trigger, def.completion,
                                    playedRoundId, orderId, reviewId,
                                    model.book == null ? 0 : model.book.index, def.supply);
        }

        void CaptureReviewTarget(KitchenModel model)
        {
            ReviewEntry first = FirstUnread(model);
            reviewTargetId = first == null ? string.Empty : first.reviewId;
            reviewTargetOrderId = first == null ? string.Empty : first.orderId;
        }

        bool TargetReviewIsUnread(KitchenModel model)
        {
            if (model.reviews == null || string.IsNullOrEmpty(reviewTargetId)) return false;
            ReviewEntry entry = model.reviews.Find(reviewTargetId);
            return entry != null && !entry.isRead;
        }

        bool TargetReviewIsRead(KitchenModel model)
        {
            if (model.reviews == null || string.IsNullOrEmpty(reviewTargetId)) return false;
            ReviewEntry entry = model.reviews.Find(reviewTargetId);
            return entry != null && entry.isRead;
        }

        static ReviewEntry FirstUnread(KitchenModel model)
        {
            if (model.reviews == null) return null;
            IReadOnlyList<ReviewEntry> entries = model.reviews.Entries;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && !entries[i].isRead) return entries[i];
            return null;
        }

        static bool FirstOrderInProgress(KitchenModel model)
        {
            return model.book != null
                && !model.book.Done
                && model.book.index == 0
                && !model.served;
        }

        static string RoundIdOf(KitchenModel model)
        {
            string id = model.reviews == null ? null : model.reviews.RoundId;
            if (string.IsNullOrEmpty(id) && model.commerce != null) id = model.commerce.RoundId;
            return string.IsNullOrEmpty(id) ? "R1" : id;
        }

        static bool HasKind(KitchenModel model, Kind kind)
        {
            if (model.held != null && model.held.kind == kind) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (pair.Value != null && pair.Value.kind == kind) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (model.onFloor[i] != null && model.onFloor[i].kind == kind) return true;
            return false;
        }

        static bool HasLooseCake(KitchenModel model)
        {
            if (KitchenModel.IsCake(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (KitchenModel.IsCake(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (KitchenModel.IsCake(model.onFloor[i])) return true;
            return false;
        }

        static bool HasLooseOpenCake(KitchenModel model)
        {
            if (model.held != null && model.held.kind == Kind.OpenCake) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (pair.Value != null && pair.Value.kind == Kind.OpenCake) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (model.onFloor[i] != null && model.onFloor[i].kind == Kind.OpenCake) return true;
            return false;
        }

        static bool HasCleanPlate(KitchenModel model)
        {
            if (IsCleanPlate(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (IsCleanPlate(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (IsCleanPlate(model.onFloor[i])) return true;
            return false;
        }

        static bool HasPlatedCake(KitchenModel model)
        {
            if (IsPlateWithCake(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (IsPlateWithCake(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (IsPlateWithCake(model.onFloor[i])) return true;
            return false;
        }

        static bool HasOpenCakeInPlate(KitchenModel model)
        {
            if (HasOpenCake(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (HasOpenCake(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (HasOpenCake(model.onFloor[i])) return true;
            return false;
        }

        static bool HasFoldedCakeInPlate(KitchenModel model)
        {
            if (HasFoldedCake(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (HasFoldedCake(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (HasFoldedCake(model.onFloor[i])) return true;
            return false;
        }

        static bool HasPotatoInOpenCakeInPlate(KitchenModel model)
        {
            if (HasPotatoInOpenCake(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (HasPotatoInOpenCake(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (HasPotatoInOpenCake(model.onFloor[i])) return true;
            return false;
        }

        static bool HasPreparedPotato(KitchenModel model)
        {
            if (HasPreparedPotato(model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (HasPreparedPotato(pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (HasPreparedPotato(model.onFloor[i])) return true;
            return false;
        }

        static bool HasMatchedPlate(KitchenModel model)
        {
            if (model.Order == null) return false;
            if (IsMatchedPlate(model.Order, model.held)) return true;
            if (model.slots != null)
                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    if (IsMatchedPlate(model.Order, pair.Value)) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (IsMatchedPlate(model.Order, model.onFloor[i])) return true;
            return false;
        }

        static bool IsCleanPlate(Item item) => item != null && item.kind == Kind.Plate && item.cakes.Count == 0;
        static bool IsPlateWithCake(Item item) => item != null && item.kind == Kind.Plate && item.cakes.Count > 0;
        static bool IsMatchedPlate(OrderDef order, Item item) => item != null && item.kind == Kind.Plate && KitchenModel.Matched(order, item);

        static bool HasOpenCake(Item item)
        {
            if (item == null || item.kind != Kind.Plate) return false;
            for (int i = 0; i < item.cakes.Count; i++)
                if (item.cakes[i] != null && item.cakes[i].kind == Kind.OpenCake) return true;
            return false;
        }

        static bool HasFoldedCake(Item item)
        {
            if (item == null || item.kind != Kind.Plate) return false;
            for (int i = 0; i < item.cakes.Count; i++)
                if (item.cakes[i] != null && item.cakes[i].kind == Kind.FoldedCake) return true;
            return false;
        }

        static bool HasPotatoInOpenCake(Item item)
        {
            if (item == null || item.kind != Kind.Plate) return false;
            for (int i = 0; i < item.cakes.Count; i++)
            {
                Item cake = item.cakes[i];
                if (cake != null && cake.kind == Kind.OpenCake && cake.contents.Contains(Ingredient.Potato)) return true;
            }
            return false;
        }

        static bool HasPreparedPotato(Item item)
        {
            if (item == null) return false;
            if (item.kind == Kind.CookedPotato) return true;
            if (KitchenModel.IsCake(item) && item.contents.Contains(Ingredient.Potato)) return true;
            if (item.kind != Kind.Plate) return false;
            for (int i = 0; i < item.cakes.Count; i++)
                if (item.cakes[i] != null && item.cakes[i].contents.Contains(Ingredient.Potato)) return true;
            return false;
        }

        static bool SupplyTriggered(KitchenModel model)
        {
            if (!model.EconomyEnabled || model.commerce == null) return false;
            if (model.book == null || model.book.Done || model.book.index != 1 || model.served) return false;
            return SupplyNeedsOrder(model) || model.commerce.BoxWaiting;
        }

        static bool SupplyCompleted(KitchenModel model)
        {
            if (!model.EconomyEnabled) return true;
            if (model.book == null || model.book.index != 1 || model.served) return true;
            if (model.commerce == null || model.commerce.BoxWaiting) return false;

            Dictionary<Ingredient, int> need = RequiredIngredients(model.Order);
            foreach (KeyValuePair<Ingredient, int> pair in need)
            {
                if (!model.commerce.Unlocked(pair.Key)) return false;
                if (model.commerce.StockOfIngredient(pair.Key) < pair.Value) return false;
            }
            return true;
        }

        static bool SupplyNeedsOrder(KitchenModel model)
        {
            if (model.Order == null || model.commerce == null) return false;
            Dictionary<Ingredient, int> need = RequiredIngredients(model.Order);
            foreach (KeyValuePair<Ingredient, int> pair in need)
            {
                if (!model.commerce.Unlocked(pair.Key)) return true;
                if (model.commerce.StockOfIngredient(pair.Key) < pair.Value) return true;
            }
            return false;
        }

        static Dictionary<Ingredient, int> RequiredIngredients(OrderDef order)
        {
            var counts = new Dictionary<Ingredient, int>();
            if (order == null || order.cakes == null) return counts;
            for (int i = 0; i < order.cakes.Length; i++)
            {
                Ingredient[] cake = order.cakes[i];
                if (cake == null) continue;
                for (int k = 0; k < cake.Length; k++)
                {
                    int count;
                    counts.TryGetValue(cake[k], out count);
                    counts[cake[k]] = count + 1;
                }
            }
            return counts;
        }
    }
}
