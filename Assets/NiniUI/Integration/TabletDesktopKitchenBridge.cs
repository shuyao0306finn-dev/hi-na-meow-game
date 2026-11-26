using MeowKitchen;
using NiniUI.TabletDesktop;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.Integration
{
    // Optional adapter: requires the game's existing TabletState/TabletView.
    // It is deliberately excluded from the independent desktop UI package.
    [DefaultExecutionOrder(2000)]
    public sealed class TabletDesktopKitchenBridge : MonoBehaviour
    {
        public KitchenGame game;
        public TabletDesktopPage page;
        public TabletView existingPrograms;
        public bool ExternalPageOpen { get; set; }
        public UnityEvent onCameraModeRequested = new UnityEvent();
        public UnityEvent onPhotoAlbumRequested = new UnityEvent();
        int businessDay = 1;
        long todayReceipts;
        string dayStatus = "营业";
        bool summaryBound;

        void OnEnable() { if (page) page.onActionRequested.AddListener(Route); }
        void OnDisable()
        {
            if (page) page.onActionRequested.RemoveListener(Route);
            if (page) page.gameObject.SetActive(false);
            if (existingPrograms) existingPrograms.Refresh(true);
        }

        // Bind to the real per-day ledger and day-transition source. Never infer
        // receipts from balance: shopping and unlock costs are not sales income.
        public void SetBusinessSummary(int day, long receipts, string status = "营业")
        {
            businessDay = Mathf.Max(1, day); todayReceipts = receipts;
            dayStatus = status; summaryBound = true;
        }

        public void OpenFromPhone()
        {
            if (!CanUse()) return;
            game.tablet.Toggle(); game.RefreshCursor(); Sync(); KitchenAudioUi.ObserveOpen();
        }

        bool CanUse() { return game && game.started && !game.menuOpen && !game.M3ModalOpen; }

        public void Route(TabletDesktopAction action)
        {
            if (!CanUse() || !game.tablet.IsOpen || game.tablet.Current != TabletApp.Desktop) return;
            if ((int)action < 5)
                game.tablet.OpenApp(TabletState.Apps[(int)action]);
            else if (action == TabletDesktopAction.Back)
                game.tablet.Close();
            else if (action == TabletDesktopAction.Camera)
                onCameraModeRequested.Invoke();
            else if (action == TabletDesktopAction.Album)
                onPhotoAlbumRequested.Invoke();
            // Camera/album host must acquire its own modal pause before closing
            // the tablet. An unbound entry leaves the tablet safely open.
            game.RefreshCursor();
            if (existingPrograms) existingPrograms.Refresh(true);
            Sync();
        }

        void LateUpdate() { Sync(); }

        public void Sync()
        {
            if (!game || !page || game.model == null) return;
            if (!existingPrograms) existingPrograms = game.tabletView;
            bool ownsDesktop = CanUse() && game.tablet.IsOpen && game.tablet.Current == TabletApp.Desktop;
            bool desktop = ownsDesktop && !ExternalPageOpen;
            if (page.gameObject.activeSelf != desktop) page.gameObject.SetActive(desktop);
            if (!desktop) { if (ownsDesktop) HideOldDesktop(); return; }
            var canvas = page.GetComponentInParent<Canvas>();
            if (canvas)
            {
                var size = ((RectTransform)canvas.transform).rect.size;
                page.transform.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
            }
            page.Apply(new TabletDesktopSnapshot
            {
                day = businessDay, dayStatus = dayStatus, todayReceipts = todayReceipts,
                unreadReviews = game.model.reviews.WaitingReplyCount, canInteract = CanUse()
            });
            if (!summaryBound) { page.dayText.text = "第—天 " + dayStatus; page.receiptsText.text = "—"; }
            HideOldDesktop();
        }

        void HideOldDesktop()
        {
            if (existingPrograms)
            {
                if (existingPrograms.Frame) existingPrograms.Frame.gameObject.SetActive(false);
                var scrim = existingPrograms.transform.Find(TabletLayout.TabletUi.Scrim);
                if (scrim) scrim.gameObject.SetActive(false);
            }
        }
    }
}
