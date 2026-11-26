
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    [Serializable]
    public sealed class OpeningUiAssets
    {
        public GameObject mainMenu, settings, catSelection, tablet;
        public GameObject tabletDesktop;
        public GameObject cookingHud;
        public GameObject tutorial;
        public GameObject freezer;
        public UnityEngine.Video.VideoClip titleVideo;

        public bool IsComplete => mainMenu && settings && catSelection && tablet && tutorial;
    }

    internal sealed class OpeningMenuView : MonoBehaviour
    {
        KitchenGame game;
        GameObject main;
        bool settingsOpen;
        internal TitleBackgroundVideo BackgroundVideo { get; private set; }
        RectTransform startPage, canvasRect;

        internal bool SettingsOpen => settingsOpen && !game.started && !game.PlayerSelectionOpen;

        internal void Bind(KitchenGame owner, OpeningUiAssets assets)
        {
            game = owner;
            canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;
            main = new GameObject("Opening background", typeof(RectTransform), typeof(Image));
            var backdrop = (RectTransform)main.transform;
            backdrop.SetParent(transform, false);
            backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            main.GetComponent<Image>().color = Color.white;
            if (assets.titleVideo)
            {
                var video = new GameObject("Title background video", typeof(RectTransform));
                var videoRect = (RectTransform)video.transform;
                videoRect.SetParent(main.transform, false);
                videoRect.anchorMin = Vector2.zero; videoRect.anchorMax = Vector2.one;
                videoRect.offsetMin = videoRect.offsetMax = Vector2.zero;
                BackgroundVideo = video.AddComponent<TitleBackgroundVideo>();
                BackgroundVideo.Bind(assets.titleVideo);
            }
            var menu = Instantiate(assets.mainMenu, main.transform, false).GetComponent<NiniUI.StartMenu.StartMenuPage>();
            if (assets.titleVideo) menu.backgroundImage.enabled = false;
            startPage = (RectTransform)menu.transform;
            foreach (Text text in GetComponentsInChildren<Text>(true))
                if (!text.GetComponent<TitleRealClock>()) text.font = game.world.chineseFont;

            menu.onOpenBusinessRequested.AddListener(() => { game.ShowOpeningSelection(); Refresh(); });
            menu.onSettingsRequested.AddListener(() => { settingsOpen = true; Refresh(); });
            menu.onQuitRequested.AddListener(()=>game.DispatchUiCommand(M3UiCommand.Quit));
            menu.RecipeCaption.font=menu.RecipeStatus.font=menu.font;
            Refresh();
        }

        internal void Back()
        {
            if (settingsOpen) settingsOpen = false;
            else game.ReturnToOpeningMenu();
            Refresh();
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            if (!game) return;
            startPage.localScale = Vector3.one * Mathf.Min(canvasRect.rect.width / 1920f, canvasRect.rect.height / 1080f);
            bool showMenu = !game.started && !game.PlayerSelectionOpen;
            SetVisible(main, showMenu && !settingsOpen);
        }

        static void SetVisible(GameObject page, bool visible)
        {
            if (page.activeSelf != visible) page.SetActive(visible);
        }

    }

    public partial class KitchenGame
    {
        public OpeningUiAssets openingUiAssets;
        internal OpeningMenuView openingMenu;
        bool openingSelectionShown;
        internal bool OpeningUiEnabled => !formalWorld && !automated && !m2Smoke && openingUiAssets != null && openingUiAssets.IsComplete;

        internal void ShowOpeningSelection()
        {
            if (OpeningUiEnabled && !started) openingSelectionShown = true;
        }

        internal void ReturnToOpeningMenu()
        {
            if (OpeningUiEnabled && !started)
            {
                openingSelectionShown = false;
                SelectedPlayerId = PlayerId.OrangeWhite;
            }
        }

        bool ReplayOpeningShift()
        {
            if (!started) return false;
            string previousRound = model.reviews.RoundId;
            RestartLegacy();
            started = false;
            openingSelectionShown = true;
            ConfirmedPlayerId = null;
            ConfirmedFishCat = null;
            namedPlayer = null;
            SelectedPlayerId = PlayerId.OrangeWhite;
            PlayerStartsAccepted = 0;
            playerSelectionIssue = string.Empty;
            playerStartInputGate = true;
            tabletView?.ResetRoundView();
            RefreshCursor();
            RaiseRoundResetCompleted(new RoundResetFacts(previousRound, model.reviews.RoundId, SelectedPlayerId, false, true));
            return true;
        }
    }
}
