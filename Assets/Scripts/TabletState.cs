using System;

namespace MeowKitchen
{
    /// <summary>
    /// U1：平板桌面与五个软件（冻结点③）。
    /// 桌面不是软件，进入桌面不等于关平板 —— 只有 Close() 才关。
    /// 导航契约：Tab 开 / 关（任意层级）、Esc 在软件内先回桌面、桌面再 Esc 才关平板。
    /// 软件内 Esc 与返回键不得穿透到厨房的 F / E。
    /// </summary>
    public enum TabletApp
    {
        Desktop,
        Settings,
        Reviews,
        Unlocks,
        Supply,
        Ranking,
    }

    public sealed class TabletState
    {
        /// <summary>桌面之外的五个软件，顺序即 UI 上的排列顺序。</summary>
        public static readonly TabletApp[] Apps =
        {
            TabletApp.Settings,
            TabletApp.Reviews,
            TabletApp.Unlocks,
            TabletApp.Supply,
            TabletApp.Ranking,
        };

        public bool IsOpen { get; private set; }
        public TabletApp Current { get; private set; }

        public TabletState() { Current = TabletApp.Desktop; }

        public static string Label(TabletApp app)
        {
            switch (app)
            {
                case TabletApp.Settings: return "设置";
                case TabletApp.Reviews: return "评价";
                case TabletApp.Unlocks: return "上新";
                case TabletApp.Supply: return "订货";
                case TabletApp.Ranking: return "排行";
                default: return "桌面";
            }
        }

        /// <summary>Tab：未开则打开并落到桌面；已开则整个关掉（任意层级都直接关）。</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            IsOpen = true;
            Current = TabletApp.Desktop;
        }

        public void Close()
        {
            IsOpen = false;
            Current = TabletApp.Desktop;
        }

        /// <summary>打开某个软件（自动开平板）。</summary>
        public bool OpenApp(TabletApp app)
        {
            if (Array.IndexOf(Apps, app) < 0) return false;
            IsOpen = true;
            Current = app;
            return true;
        }

        /// <summary>
        /// Esc：软件内先回桌面并返回 true（表示这次按键被平板吃掉，厨房不得处理）；
        /// 已在桌面则关平板并返回 true；平板本来就没开返回 false（交给厨房的 Esc）。
        /// </summary>
        public bool Back()
        {
            if (!IsOpen) return false;
            if (Current != TabletApp.Desktop) { Current = TabletApp.Desktop; return true; }
            Close();
            return true;
        }

        /// <summary>平板是否构成暂停源。整局暂停判定只有 KitchenGame.Paused 一处，这里只报告自己这一路。</summary>
        public bool PausesGame { get { return IsOpen; } }
    }
}
