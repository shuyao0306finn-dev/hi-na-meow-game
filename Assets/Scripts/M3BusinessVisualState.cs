using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// D1→T1 动作事实快照（里程碑 M3 冻结点③）。
    ///
    /// 只把模型已经发生的事实交给表现层：不读 Input，不推进模型，不产生订单、经济或音频事件。
    /// 主代理每帧在模型 Work/WorkPlate/Tick 之后采样一次，再交给 M3BusinessVisualReceiver.Apply。
    ///
    /// 进度口径：
    /// - WorkProgress / WashProgress：0..1。加工与洗碗的配置默认各 2 秒。
    /// - BakeProgress：当前 8 秒烘饼阶段内的 0..1 进度，不是 32 秒整段进度；配合 PanStage 使用。
    ///   默认 T=8 秒：阶段 0 [0,8) 倒糊摊匀，阶段 1 [8,16) 起泡，
    ///   阶段 2 [16,24) 熟，阶段 3 [24,32) 焦，阶段 4 [32,+∞) 火。
    /// </summary>
    public struct M3BusinessVisualState
    {
        /// <summary>整局唯一 PauseGate 的当前结果；Receiver 用它冻结动画与粒子。</summary>
        public bool Paused;
        /// <summary>调用方实测到的角色位移事实；Receiver 不自行读输入。</summary>
        public bool Moving;
        /// <summary>本帧确实在模型中执行了加工/加料/灭火，且目标仍有效。</summary>
        public bool Working;
        /// <summary>0..1。未按住 F 时仍保留模型里的既有进度。</summary>
        public float WorkProgress;
        /// <summary>洗碗演出是否进行中（由模型 WashState.Running 决定）。</summary>
        public bool Washing;
        /// <summary>0..1。未洗碗时为 0，避免演出结束后残留满进度特效。</summary>
        public float WashProgress;
        /// <summary>饼锅里是否有饼；从倒糊开始，到出锅或灭火移锅结束。</summary>
        public bool Baking;
        /// <summary>当前烘饼阶段内的 0..1 进度；空锅为 0，起火阶段恒为 1。</summary>
        public float BakeProgress;
        /// <summary>0..4：倒糊/摊匀、起泡、熟、焦、火；空锅为 0，用 Baking=false 区分。</summary>
        public int PanStage;
        /// <summary>模型 IsFire；阶段 4 及以后为 true。</summary>
        public bool OnFire;
        /// <summary>正拿着灭火器对起火饼锅执行灭火（2 秒）时为 true。</summary>
        public bool Extinguishing;

        /// <summary>
        /// 只读采样。优先使用工位 <paramref name="workSpot"/>，其次地面方盘 <paramref name="floorPlate"/>。
        /// <paramref name="working"/> 是调用方本帧的营业动作事实；暂停帧请沿用暂停前的事实，
        /// 这样 Receiver 会冻结当前动作，而不是把粒子停掉或让动画从头开始。
        /// </summary>
        public static M3BusinessVisualState Sample(
            KitchenModel model,
            bool paused,
            bool moving,
            Spot? workSpot,
            bool working,
            Item floorPlate = null)
        {
            M3BusinessVisualState state = default;
            state.Paused = paused;
            state.Moving = moving;
            if (model == null) return state;

            float processingSeconds = model.config != null ? model.config.processingSeconds : 0f;
            float bakingStageSeconds = model.config != null ? model.config.bakingStageSeconds : 0f;

            bool spotValid = workSpot.HasValue && model.CanHold(workSpot.Value);
            bool plateValid = floorPlate != null && model.CanWorkPlate(floorPlate);

            if (spotValid)
                state.WorkProgress = Clamp01Safe(model.Progress(workSpot.Value));
            else if (plateValid && model.held != null)
                state.WorkProgress = Ratio01(model.held.progress, processingSeconds);

            state.Working = working && (spotValid || plateValid);

            state.Washing = model.wash.Running;
            state.WashProgress = state.Washing ? Clamp01Safe(model.wash.Progress) : 0f;

            state.Baking = model.pan != null;
            if (state.Baking)
                state.PanStage = StageOf(model.bakeTime, bakingStageSeconds, out state.BakeProgress);

            state.OnFire = model.IsFire;
            state.Extinguishing = working && spotValid && workSpot.Value == Spot.Pan;

            return state;
        }

        static int StageOf(float bakeTime, float stageSeconds, out float progress)
        {
            progress = 0f;
            if (float.IsNaN(bakeTime) || float.IsInfinity(bakeTime) || bakeTime < 0f) return 0;
            if (float.IsNaN(stageSeconds) || float.IsInfinity(stageSeconds) || stageSeconds <= 0f) return 0;

            float raw = bakeTime / stageSeconds;
            if (float.IsNaN(raw)) return 0;
            if (raw >= 4f)
            {
                progress = 1f;
                return 4;
            }

            int stage = (int)raw;
            if (stage < 0) stage = 0;
            progress = Mathf.Clamp01(raw - stage);
            return stage;
        }

        static float Ratio01(float value, float seconds)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return 0f;
            return Clamp01Safe(value / seconds);
        }

        static float Clamp01Safe(float value)
        {
            if (float.IsNaN(value)) return 0f;
            return Mathf.Clamp01(value);
        }
    }
}