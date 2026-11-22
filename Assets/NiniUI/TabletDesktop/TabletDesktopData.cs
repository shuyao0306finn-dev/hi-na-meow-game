using System;
using UnityEngine.Events;

namespace NiniUI.TabletDesktop
{
    public enum TabletDesktopAction { Settings, Inbox, Unlocks, Supply, Contest, Camera, Album, Back }

    [Serializable]
    public sealed class TabletDesktopActionEvent : UnityEvent<TabletDesktopAction> { }

    [Serializable]
    public sealed class TabletDesktopSnapshot
    {
        public int day = 1;
        public string dayStatus = "营业";
        public long todayReceipts;
        public int unreadReviews;
        public bool canInteract = true;
    }
}
