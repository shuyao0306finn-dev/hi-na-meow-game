using System;

namespace MeowKitchen
{
    /// <summary>
    /// M2-W1：洗碗演出状态机。
    ///
    /// 冻结口径（里程碑 M2 冻结点②/③ 补充项、v1.7 §7.5）：
    /// - 一次演出恰好 2 秒（<see cref="Duration"/>），由营业 dt 推进，暂停时营业 dt 为 0 故整段冻结；
    /// - 演出进行中不接受第二次启动（连按 F 不叠加，不排队、不重置计时）；
    /// - 结束瞬间恰好产出 1 个干净白方盘，不产生第 2 个；
    /// - 水槽内的 4 个脏盘是固定场景摆设，不在这里计数，也不随演出变化。
    ///
    /// 本类型只管「进行中 / 剩余时间 / 是否刚完成」，不接触手持物、库存或场景。
    /// 产出白盘由 KitchenModel 在 Tick 里按这个结果执行，保证模型仍是唯一真源。
    /// </summary>
    public sealed class WashState
    {
        public const float Duration = 2f;

        float elapsed;
        bool active;

        /// <summary>是否正在演出。</summary>
        public bool Running { get { return active; } }

        /// <summary>已推进的营业秒数，夹在 [0, Duration]。</summary>
        public float Elapsed { get { return elapsed; } }

        /// <summary>剩余营业秒数；未开始时为 0，进行中为正。</summary>
        public float Remaining { get { return Running ? Duration - elapsed : 0f; } }

        /// <summary>0..1 的演出进度，供烟雾浓度之类的表现使用。</summary>
        public float Progress { get { return Duration <= 0f ? 1f : Math.Min(1f, elapsed / Duration); } }

        public void Reset()
        {
            elapsed = 0f;
            active = false;
        }

        /// <summary>
        /// 尝试启动一次演出。已在演出中返回 false（连按 F 不叠加）。
        /// </summary>
        public bool Start()
        {
            if (Running) return false;
            elapsed = 0f;
            active = true;
            return true;
        }

        /// <summary>
        /// 按营业秒数推进。返回 true 表示「在这一帧恰好完成」，调用方应当产出 1 个盘子。
        /// 传入 0（暂停）、负数或非有限值都不会推进，因此暂停期间不会提前完成。
        /// </summary>
        public bool Tick(float businessDt)
        {
            if (!Running) return false;
            if (float.IsNaN(businessDt) || float.IsInfinity(businessDt) || businessDt <= 0f) return false;
            elapsed += businessDt;
            if (elapsed + 0.0001f < Duration) return false;
            elapsed = Duration;
            active = false;
            return true;
        }
    }
}
