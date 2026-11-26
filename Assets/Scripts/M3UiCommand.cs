using System;

namespace MeowKitchen
{
    /// <summary>
    /// S0.5（ADR-001）：玩家可见界面到游戏状态的唯一命令口。
    ///
    /// 为什么要有这一层：`KitchenHud.cs` 是 `KitchenGame` 的 partial，所有成员都是私有的，
    /// 迁到 uGUI 后挂在 prefab 上的组件类看不到它们（`I-47`）。命令层就是那道 public 面。
    ///
    /// 冻结范围：只有下面五个。设置页的六个控件**不在其中** —— 负责人 2026-11-18 裁定
    /// （`I-44`）设置页允许直调 `SetLights` / `SetBgm` / `SetMusicVolume` 三个 public setter，
    /// 不包命令。平板内部的导航（桌面选软件、软件内返回桌面）也不走命令：它们是纯
    /// `TabletState` 状态迁移，没有光标 / 暂停 / 数据副作用，见 §10.3 的登记。
    /// </summary>
    public enum M3UiCommand
    {
        /// <summary>开场「开始营业」：把 `started` 置真，光标随即锁定。</summary>
        StartShift,
        /// <summary>暂停菜单「继续营业」：关掉菜单，光标随即锁定。</summary>
        ResumeShift,
        /// <summary>整个关闭平板（任意层级）。软件内「返回桌面」不是这个命令。</summary>
        CloseTablet,
        /// <summary>二次确认后的「确认清空并重开」。未进入确认态时拒收。</summary>
        ConfirmRestart,
        /// <summary>退出游戏。编辑器里退播放模式，独立播放器里 `Application.Quit()`。</summary>
        Quit,
    }

    /// <summary>命令受理判据的输入快照。纯数据，方便逐例取证，不依赖 MonoBehaviour。</summary>
    public struct UiCommandState
    {
        public bool started;
        public bool menuOpen;
        public bool tabletOpen;
        public bool confirmRestart;
        public bool automated;
    }

    /// <summary>光标判据的输入快照。故意把「是否按住右键」也放进来 —— 它原本是逐帧读的。</summary>
    public struct UiCursorState
    {
        public bool started;
        public bool menuOpen;
        public bool tabletOpen;
        public bool focused;
        public bool automated;
        public bool rightButtonHeld;
        /// <summary>M3 正式选择/结束模态；默认 false，旧输入真值表保持不变。</summary>
        public bool m3ModalOpen;
        /// <summary>M4-S1 冷冻柜整页；打开时解锁光标，允许滚轮与按钮。</summary>
        public bool coldStorageOpen;
        /// <summary>M4-T1 开场/命名模态；解锁光标让玩家输入。</summary>
        public bool openingModalOpen;
        public bool cookbookOpen;
    }

    /// <summary>
    /// S0.5：命令层与光标收敛的纯判据。放在这里而不是 `KitchenGame` 里，
    /// 是因为它们必须能被逐例断言 —— 挂在 MonoBehaviour 上的实现只能靠人手点。
    ///
    /// 光标公式（与原来分散在 8 处的行为等价，见 ADR `I-37`）：
    ///   locked = !automated &amp;&amp; started &amp;&amp; !menuOpen &amp;&amp; !tabletOpen &amp;&amp; !m3ModalOpen &amp;&amp; !coldStorageOpen &amp;&amp; focused &amp;&amp; !rightButtonHeld
    /// 每一项都对应原来的一处 `SetCursor`：
    ///   `!started` ← 开场界面（`KitchenGame.cs:84`）
    ///   `menuOpen` ← Esc 暂停菜单（`:97`）与「继续营业」（`KitchenHud.cs:122`）
    ///   `tabletOpen` ← Tab 开关平板（`:100`）
    ///   `focused` ← 失焦时解锁（`:280`）
    ///   `rightButtonHeld` ← 逐帧按住右键显示指针（`:103`）
    ///   `automated` ← 冒烟模式从不碰光标（`:83`）
    /// </summary>
    public static class UiCommandRules
    {
        /// <summary>这条命令在当前状态下是否应当被执行。拒收返回 false，且调用方不得产生任何副作用。</summary>
        public static bool Accepts(M3UiCommand command, UiCommandState s)
        {
            switch (command)
            {
                case M3UiCommand.StartShift:
                    return !s.started;
                case M3UiCommand.ResumeShift:
                    return s.started && s.menuOpen && !s.confirmRestart;
                case M3UiCommand.CloseTablet:
                    return s.tabletOpen;
                case M3UiCommand.ConfirmRestart:
                    return s.started && s.menuOpen && s.confirmRestart;
                case M3UiCommand.Quit:
                    // 开场页与暂停菜单都有「退出」，所以不设状态门槛；唯一不带 `automated`
                    // 门槛的命令 —— 冒烟脚本从不发这条命令，行为与迁移前一致。
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>光标是否应当锁定。锁定 = 隐藏指针并把鼠标关在窗口里。</summary>
        public static bool CursorShouldLock(UiCursorState s)
        {
            if (s.automated) return false;
            if (!s.started) return false;
            if (s.menuOpen) return false;
            if (s.tabletOpen || s.cookbookOpen) return false;
            if (s.m3ModalOpen) return false;
            if (s.coldStorageOpen) return false;
            if (s.openingModalOpen) return false;
            if (!s.focused) return false;
            if (s.rightButtonHeld) return false;
            return true;
        }
    }
}
