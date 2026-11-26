using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    /// <summary>
    /// 冻结点②：首日只有四个状态。状态只由当日交付事实推导，不由界面点击推进。
    /// </summary>
    public enum DayPhase
    {
        SelectCat,
        PreOpen,
        Playing,
        AwaitFinalMoney,
        EndOptions,
        Bankrupt,
        Closing,
    }

    /// <summary>
    /// 重开完成后的只读事实，给将来的 D4（引导已播集合）与 D5（营业音频队列）清场使用。
    /// 本期不实现 D4/D5，只定义参与接口，不在这里保存任何引导或音频状态。
    /// </summary>
    public struct RoundResetFacts
    {
        /// <summary>重开前的回合 ID（评价与订货共用）。D5 用它识别并丢弃旧回合队列。</summary>
        public string previousRoundId;
        /// <summary>重开后的新回合 ID。</summary>
        public string roundId;
        /// <summary>回到选猫页后的选择 ID，固定为默认橘白。</summary>
        public PlayerId selectedPlayerId;
        /// <summary>是否正式模式重开。</summary>
        public bool formalWorld;
        /// <summary>是否由带受理门的 Replay 触发；诊断清理路径为 false。</summary>
        public bool replayAccepted;

        public RoundResetFacts(string previousRoundId, string roundId, PlayerId selectedPlayerId,
                               bool formalWorld, bool replayAccepted)
        {
            this.previousRoundId = previousRoundId ?? string.Empty;
            this.roundId = roundId ?? string.Empty;
            this.selectedPlayerId = selectedPlayerId;
            this.formalWorld = formalWorld;
            this.replayAccepted = replayAccepted;
        }
    }

    /// <summary>
    /// M3-D3 / 冻结点②：首日阶段与两态文案的唯一纯数据入口。
    ///
    /// 首日“已交付”事实 = 当前回合 reviews 中按交付顺序出现、且彼此不同的前三个有效
    /// orderId 恰好对应前三张订单。不使用单单 Finished、书签 Done 或“四张饼”来推断；
    /// 第三单交付后钱还在出餐口时是 AwaitFinalMoney，钱收完后才是 EndOptions。
    /// 本类不写模型、不标已读、不收款、不触发事件。
    /// </summary>
    public static class DayFlowState
    {
        public const int FirstDayOrderCount = 3;
        /// <summary>文本真源 v1.7 TXT-END-01（不包引号）。</summary>
        public const string EndUnpaidText = "今天的客人都收到餐啦，出餐口还有小鱼干没收。";
        /// <summary>文本真源 v1.7 TXT-END-02（不包引号）；占位符由调用方替换。</summary>
        public const string EndPaidTemplate = "看看客人留下的话，再去店铺排行榜看看{店名}吧。";
        /// <summary>文本真源 v1.7 TXT-END-03 的后半句；前半句由名次生成。</summary>
        public const string EndRankSuffix = "重新亮灯的第一天，已经有人记住了这家小店。";
        public const string ShopPlaceholder = "{店名}";

        /// <summary>
        /// M4-D1：所有阶段判定的唯一纯函数入口。经济模式且已确认开局时，
        /// 店门未开就是 PreOpen；开门后才交给日末事实判定。旧模式恒 Playing。
        /// </summary>
        public static DayPhase EvaluatePhase(KitchenModel model, bool started, bool dayOpen)
        {
            if (model == null || !model.EconomyEnabled) return DayPhase.Playing;
            if (!started) return DayPhase.SelectCat;
            if(model.Business!=null&&model.Business.Bankrupt)return DayPhase.Bankrupt;
            if(model.Business!=null&&model.Business.Closed)return DayPhase.EndOptions;
            if (!dayOpen) return DayPhase.PreOpen;
            return EvaluateDayPhase(model);
        }

        /// <summary>
        /// 只读模型事实。没有前三张订单、或当前回合不足三条有效交付时为 Playing；
        /// 满足后按出餐口是否还有待收小鱼干分成两态。
        /// </summary>
        public static DayPhase EvaluateDayPhase(KitchenModel model)
        {
            if (model == null) return DayPhase.Playing;
            if (CountDeliveredFirstDayOrders(model) < model.book.orders.Length) return DayPhase.Playing;
            return model.moneyOnTable > 0 ? DayPhase.AwaitFinalMoney : DayPhase.EndOptions;
        }

        /// <summary>
        /// 当前回合里按交付顺序匹配到的前三张订单数（0..3）。
        /// 只接受 review 快照里的 orderId：未知订单、重复订单不计；必须依次是前三张订单。
        /// </summary>
        public static int CountDeliveredFirstDayOrders(KitchenModel model)
        {
            if (model == null || model.reviews == null || model.book == null) return 0;
            OrderDef[] orders = model.book.orders;
            if (orders == null || orders.Length == 0) return 0;

            int matched = 0;
            IReadOnlyList<ReviewEntry> entries = model.reviews.Entries;
            for (int i = 0; i < entries.Count && matched < orders.Length; i++)
            {
                ReviewEntry entry = entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.orderId)) continue;
                // 回合身份校验：旧回合的快照即使 orderId 相同也不能算成本回合交付。
                // 只核 reviewId，不按 stars / wrong / burnt 等评价内容筛选，普通差评仍有效。
                if (entry.reviewId != model.reviews.ReviewIdOf(entry.orderId)) continue;
                // 期望单随 matched 前进，所以重复的 orderId 在第 2、3 位自然对不上；
                // 不需要额外集合，避免每帧评估时分配。
                OrderDef expected = orders[matched];
                if (expected == null || expected.id != entry.orderId) continue;
                matched++;
            }
            return matched;
        }

        /// <summary>把 {店名} 替换为实际店名；空店名回落冻结默认名。</summary>
        public static string FormatPaidText(string shopName)
        {
            string name = string.IsNullOrEmpty(shopName) ? ShopProfile.DefaultName : shopName;
            return EndPaidTemplate.Replace(ShopPlaceholder, name);
        }

        /// <summary>日末排行整句，名次取模型事实；格式固定为“第N名。”加冻结后半句。</summary>
        public static string FormatRankText(int position, string shopName)
        {
            string text = "第" + position + "名。" + EndRankSuffix;
            if (!string.IsNullOrEmpty(shopName))
                text = text.Replace(ShopPlaceholder, shopName);
            return text;
        }

        /// <summary>两态是否都是日末阶段（已交付前三单）；评价/排行按钮只在 EndOptions 可用。</summary>
        public static bool IsEndPhase(DayPhase phase)
        {
            return phase == DayPhase.AwaitFinalMoney || phase == DayPhase.EndOptions;
        }
    }
}
