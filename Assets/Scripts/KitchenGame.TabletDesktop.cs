using NiniUI.Integration;
using NiniUI.TabletDesktop;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        internal TabletDesktopKitchenBridge tabletDesktop;
        internal TabletPhotoView tabletPhotos;

        internal void InstallTabletDesktop(Canvas canvas, TabletView programs, GameObject prefab)
        {
            var controller = new GameObject("Tablet desktop controller");
            controller.transform.SetParent(transform, false);
            controller.SetActive(false);
            var instance = Instantiate(prefab, canvas.transform, false);
            instance.name = "Hand drawn tablet desktop";
            var rect = (RectTransform)instance.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1920f, 1080f);
            tabletDesktop = controller.AddComponent<TabletDesktopKitchenBridge>();
            tabletDesktop.game = this;
            tabletDesktop.page = instance.GetComponent<TabletDesktopPage>();
            tabletDesktop.existingPrograms = programs;
            var summary = controller.AddComponent<TabletBusinessSummary>();
            summary.Bind(this, tabletDesktop);
            tabletPhotos = controller.AddComponent<TabletPhotoView>();
            tabletPhotos.Bind(this, tabletDesktop, canvas, EvidenceDirectory);
            tabletDesktop.onCameraModeRequested.AddListener(tabletPhotos.OpenCamera);
            tabletDesktop.onPhotoAlbumRequested.AddListener(tabletPhotos.OpenAlbum);
            controller.SetActive(true);
            tabletDesktop.Sync();
        }
    }

    [DefaultExecutionOrder(1900)]
    internal sealed class TabletBusinessSummary : MonoBehaviour
    {
        KitchenGame game;
        TabletDesktopKitchenBridge bridge;
        internal void Bind(KitchenGame owner, TabletDesktopKitchenBridge adapter)
        {
            game = owner;
            bridge = adapter;
        }
        void LateUpdate()
        {
            if (!game || game.model == null) return;
            bridge.SetBusinessSummary(game.model.BusinessDay, game.model.TodayReceipts,
                game.CurrentDayPhase == DayPhase.EndOptions ? "已收工" : "营业");
        }
    }
}
