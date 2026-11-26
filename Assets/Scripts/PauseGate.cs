using System;

namespace MeowKitchen
{
    /// <summary>
    /// U1：整局唯一的暂停判定（冻结点③）。
    /// 冻结公式：Paused = !started || menuOpen || tabletOpen || m3ModalOpen || coldStorageOpen || openingModalOpen || cookbookOpen || (!focused && !automated)
    /// 营业 dt：Paused ? 0 : finiteNonNegative(frameDt)
    /// 四条营业时钟（待客 / 烘饼 / 加工 / 洗碗）都只能吃这个 dt，不许各自读 Time.deltaTime。
    /// KitchenGame.Paused 是这一处的唯一实现；M2Checks 用同一份公式做数据层取证。
    /// </summary>
    public struct PauseInputs
    {
        public bool started;
        public bool menuOpen;
        public bool tabletOpen;
        public bool focused;
        public bool automated;
        /// <summary>M3 正式选择/结束模态；默认 false，旧调用点无需改动。</summary>
        public bool m3ModalOpen;
        /// <summary>M4-S1 冷冻柜整页；打开时暂停四类营业时钟并释放光标。</summary>
        public bool coldStorageOpen;
        /// <summary>M4-T1 开场/命名模态；名字确认后释放输入。</summary>
        public bool openingModalOpen;
        public bool cookbookOpen;

        public static PauseInputs Idle { get { return new PauseInputs { started = true, menuOpen = false, tabletOpen = false, focused = true, automated = false }; } }
    }

    public static class PauseGate
    {
        public static bool IsPaused(PauseInputs i)
        {
            return !i.started || i.menuOpen || i.tabletOpen || i.m3ModalOpen || i.coldStorageOpen || i.openingModalOpen || i.cookbookOpen || (!i.focused && !i.automated);
        }

        /// <summary>
        /// 营业 dt。暂停时恒为 0；未暂停时拒绝负值与 NaN / ±Infinity（返回 0 而不是倒流或快进）。
        /// </summary>
        public static float BusinessDelta(float frameDt, bool paused)
        {
            if (paused) return 0f;
            if (float.IsNaN(frameDt) || float.IsInfinity(frameDt) || frameDt < 0f) return 0f;
            return frameDt;
        }

        /// <summary>只有真正解除全部暂停源之后的帧才推进时钟；不补暂停期间缺失的时间。</summary>
        public static float BusinessDelta(float frameDt, PauseInputs i)
        {
            return BusinessDelta(frameDt, IsPaused(i));
        }
    }
}
