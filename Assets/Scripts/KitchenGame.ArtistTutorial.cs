using NiniUI.Tutorial;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        internal ArtistTutorialBridge artistTutorial;
        public bool TutorialRuntimeEnabled => formalWorld || (OpeningUiEnabled && openingUiAssets.tutorial);

        void InstallArtistTutorial(Canvas canvas)
        {
            var host = new GameObject("Artist tutorial controller");
            host.transform.SetParent(transform, false);
            host.SetActive(false);
            var page = Instantiate(openingUiAssets.tutorial, canvas.transform, false);
            page.name = "Hand drawn tutorial";
            var rect = (RectTransform)page.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1920, 1080);
            artistTutorial = host.AddComponent<ArtistTutorialBridge>();
            artistTutorial.Bind(this, page.GetComponent<TutorialUiAdapter>(), (RectTransform)canvas.transform);
            page.SetActive(false);
            host.SetActive(true);
            panCookingProgress = host.AddComponent<PanCookingProgress>();
            panCookingProgress.Bind(this,canvas);
        }

        internal Transform TutorialItemTarget(Item item, Spot fallback)
        {
            if (item != null)
            {
                if (model.held == item) return world.heldAnchor;
                foreach (var loose in floorItems) if (loose && loose.item == item) return loose.transform;
                foreach (var pair in model.slots)
                    if (pair.Value == item && world.placedVisuals.TryGetValue(pair.Key, out var visual) && visual)
                        return visual.transform;
            }
            return world.stations.TryGetValue(fallback, out var station) ? station.transform : null;
        }

        internal void TutorialNames(string boss, string shop)
        {
            // The source UI has already confirmed its own name dialog. Move the gameplay
            // director to the matching name boundary, then use its single successful write.
            while (firstDay.Stage == PreOpenStage.OpeningDialogue)
                if (!firstDay.AdvanceDialogue()) break;
            if (firstDay.NameField == FirstDayNameField.Boss) FirstDayConfirmName(boss);
            else if (firstDay.NameField == FirstDayNameField.Shop) FirstDayConfirmName(shop);
        }

        internal void TutorialSkipConfirmed()
        {
            if (firstDay.Stage != PreOpenStage.Practice) return;
            firstDay.RequestSkipPractice();
            firstDay.ConfirmSkipPractice();
            ApplyFirstDayPracticeCleanup();
            blockHeldKey = true;
            RefreshCursor();
        }
    }
}
