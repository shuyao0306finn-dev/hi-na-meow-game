using System;

namespace MeowKitchen
{
    /// <summary>
    /// M4-C1：冷冻柜与开门前实操的纯契约。只定义枚举、数据容器、常量与无副作用公式；
    /// 不接入 KitchenModel、UI、场景或任何营业流程。F1/D1/T2 只读本文件冻结的字段。
    /// </summary>
    public enum ColdSku
    {
        Ham = 0,
        Strawberry = 1,
        Cream = 2,
        Chocolate = 3,
    }

    /// <summary>首日开店前阶段；只表示流程位置，不写模型。</summary>
    public enum PreOpenStage
    {
        OpeningDialogue = 0,
        NameEntry = 1,
        Move = 2,
        Practice = 3,
        ReadyToOpen = 4,
    }

    /// <summary>开门前练习的三步与收口态；由事实推进，不由按钮推进。</summary>
    public enum PracticeStep
    {
        Batter = 0,
        Bake = 1,
        PlateFold = 2,
        Recycle = 3,
        Done = 4,
    }

    /// <summary>神奇冰箱四态；状态迁移表见 <see cref="IntroduceAndFridgeContract.CanTransition"/>。</summary>
    public enum MagicFridgePhase
    {
        Idle = 0,
        Loaded = 1,
        Working = 2,
        Done = 3,
    }

    /// <summary>
    /// 当日运行时事实。`dayOpen` 只由 TryOpenDoor 写；`nextDayApplied` 只由 TryStartNextDay 写。
    /// 默认值即旧模式/未开局：不开门、未开过、未结转。
    /// </summary>
    [Serializable]
    public struct DayRuntime
    {
        public int dayIndex;
        public bool dayOpen;
        public bool openedOnce;
        public bool nextDayApplied;
    }

    /// <summary>
    /// 神奇冰箱的纯数据槽。C1 只冻结字段；F1 在同一类型上追加 Tick/Insert/Take 行为。
    /// </summary>
    [Serializable]
    public sealed class MagicFridgeState
    {
        public MagicFridgePhase phase = MagicFridgePhase.Idle;
        public float progress;

        /// <summary>只回到空闲，不清外部库存；日结由 ResetDay 负责库存清理。</summary>
        public void Reset()
        {
            phase = MagicFridgePhase.Idle;
            progress = 0f;
        }

        public void ResetDay() { Reset(); }

        /// <summary>放入前只读判定；只接受一颗未加工的整颗草莓。</summary>
        public bool CanInsert(Item item, out string reason)
        {
            if (phase != MagicFridgePhase.Idle) { reason = "冰箱里还有东西，先处理或取出。"; return false; }
            if (item == null) { reason = "先拿一颗整颗草莓。"; return false; }
            if (item.kind != Kind.Strawberry) { reason = "这个魔法只认整颗草莓喵。"; return false; }
            if (item.contents.Count != 0 || item.cakes.Count != 0 || item.stock != 0) {
                reason = "只能放入未加工的整颗草莓。";
                return false;
            }
            reason = "";
            return true;
        }

        public bool TryInsert(Item item, out string reason)
        {
            if (!CanInsert(item, out reason)) return false;
            phase = MagicFridgePhase.Loaded;
            progress = 0f;
            return true;
        }

        /// <summary>按住 F 时由模型逐帧调用；松键不调用，progress 因而保留。</summary>
        public void Work(float dt, float processingSeconds)
        {
            if (phase != MagicFridgePhase.Loaded && phase != MagicFridgePhase.Working) return;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            if (float.IsNaN(processingSeconds) || float.IsInfinity(processingSeconds) || processingSeconds <= 0f) return;
            phase = MagicFridgePhase.Working;
            progress += dt;
            if (progress + 0.0001f >= processingSeconds) {
                progress = processingSeconds;
                phase = MagicFridgePhase.Done;
            }
        }

        public float Progress01(float processingSeconds)
        {
            if (phase == MagicFridgePhase.Idle) return 0f;
            if (phase == MagicFridgePhase.Done) return 1f;
            if (processingSeconds <= 0f || float.IsNaN(processingSeconds) || float.IsInfinity(processingSeconds)) return 0f;
            return progress >= processingSeconds ? 1f : progress / processingSeconds;
        }

        public bool CanTake(out string reason)
        {
            if (phase != MagicFridgePhase.Done) { reason = "草莓酱还没做好。"; return false; }
            reason = "";
            return true;
        }

        public bool TryTake(out Item jam, out string reason)
        {
            jam = null;
            if (!CanTake(out reason)) return false;
            jam = new Item(Kind.StrawberryJar);
            phase = MagicFridgePhase.Idle;
            progress = 0f;
            reason = "";
            return true;
        }
    }

    public static class IntroduceAndFridgeContract
    {
        public const int ColdSkuCount = 3;
        public const int ColdCapacityPerItem = 10;
        public const int ColdUnitsPerPack = CommerceState.OtherUnitsPerPack;
        public const float MagicFridgeProcessingSeconds = 2f;
        public const float MoveDistanceThreshold = 0.5f;
        public const float MoveYawThresholdDegrees = 15f;

        public static bool IsCold(Ingredient id)
        {
            return id == Ingredient.Ham || id == Ingredient.Chocolate || id == Ingredient.Cream;
        }

        public static bool TryIngredientOf(ColdSku sku, out Ingredient id)
        {
            switch (sku)
            {
                case ColdSku.Ham: id = Ingredient.Ham; return true;
                case ColdSku.Chocolate: id = Ingredient.Chocolate; return true;
                case ColdSku.Cream: id = Ingredient.Cream; return true;
                default: id = Ingredient.Potato; return false;
            }
        }

        public static bool TrySkuOf(Ingredient id, out ColdSku sku)
        {
            switch (id)
            {
                case Ingredient.Ham: sku = ColdSku.Ham; return true;
                case Ingredient.Chocolate: sku = ColdSku.Chocolate; return true;
                case Ingredient.Cream: sku = ColdSku.Cream; return true;
                default: sku = ColdSku.Ham; return false;
            }
        }

        /// <summary>待收箱占用的冷柜份数；负包数按 0 处理，调用方仍应先拒绝非法包数。</summary>
        public static int ReservedUnits(int pendingPacks)
        {
            return pendingPacks <= 0 ? 0 : pendingPacks * ColdUnitsPerPack;
        }

        public static bool CanTake(int coldStock)
        {
            return coldStock > 0;
        }

        /// <summary>放回只接受同种未加工原料；待收箱占用的余位同样不能挤占。</summary>
        public static bool CanPutBack(int coldStock, int reservedUnits, bool sameRawKind)
        {
            if (!sameRawKind || coldStock < 0 || reservedUnits < 0) return false;
            return coldStock + reservedUnits + 1 <= ColdCapacityPerItem;
        }

        /// <summary>下单前按包换算；packs 必须是正整数，reservedUnits 是既有待收箱占用。</summary>
        public static bool CanSubmit(int coldStock, int packs, int reservedUnits)
        {
            if (coldStock < 0 || packs <= 0 || reservedUnits < 0) return false;
            return (long)coldStock + (long)packs * ColdUnitsPerPack + reservedUnits <= ColdCapacityPerItem;
        }

        public static bool CanTransition(MagicFridgePhase from, MagicFridgePhase to)
        {
            return (from == MagicFridgePhase.Idle && to == MagicFridgePhase.Loaded)
                || (from == MagicFridgePhase.Loaded && to == MagicFridgePhase.Working)
                || (from == MagicFridgePhase.Working && to == MagicFridgePhase.Done)
                || (from == MagicFridgePhase.Done && to == MagicFridgePhase.Idle);
        }

        /// <summary>移动完成口径：水平位移与视角变化同时达到阈值；负值/NaN 一律未完成。</summary>
        public static bool MoveDone(float horizontalDistance, float yawDeltaDegrees)
        {
            if (float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance)
                || float.IsNaN(yawDeltaDegrees) || float.IsInfinity(yawDeltaDegrees))
                return false;
            return horizontalDistance >= MoveDistanceThreshold
                && Math.Abs(yawDeltaDegrees) >= MoveYawThresholdDegrees;
        }
    }
}
