
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    [Serializable]
    public sealed class OpeningUiAssets
    {
        public GameObject mainMenu, settings, catSelection, tablet, endShift;

        public bool IsComplete => mainMenu && settings && catSelection && tablet && endShift;
    }

    internal sealed class OpeningMenuView : MonoBehaviour
    {
        KitchenGame game;
        GameObject main, settings;
        bool settingsOpen;
        Text lightLabel, musicLabel, volumeLabel;
        RectTransform volumeFill;

        internal void Bind(KitchenGame owner, OpeningUiAssets assets)
        {
            game = owner;
            main = Instantiate(assets.mainMenu, transform, false);
            settings = Instantiate(assets.settings, transform, false);
            foreach (Text text in GetComponentsInChildren<Text>(true)) text.font = game.world.chineseFont;

            Wire(main.transform, "StartButton", () => { game.ShowOpeningSelection(); Refresh(); });
            Wire(main.transform, "SettingsButton", () => { settingsOpen = true; Refresh(); });
            Wire(main.transform, "QuitButton", () => game.DispatchUiCommand(M3UiCommand.Quit));
            Transform panel = Find(settings.transform, "SettingsPage");
            lightLabel = Wire(panel, "LightButton", () => game.SetLights(!game.pref.lightsOn)).GetComponentInChildren<Text>(true);
            musicLabel = Wire(panel, "BgmButton", () => game.SetBgm(!game.pref.bgmOn)).GetComponentInChildren<Text>(true);
            Wire(panel, "Vol0", () => game.SetMusicVolume(0));
            Wire(panel, "VolMinus", () => game.SetMusicVolume(Mathf.Max(0, game.pref.musicVolume - 10)));
            Wire(panel, "VolPlus", () => game.SetMusicVolume(Mathf.Min(100, game.pref.musicVolume + 10)));
            Wire(panel, "Vol100", () => game.SetMusicVolume(100));
            Wire(panel, "BackButton", Back);
            volumeLabel = Find(panel, "VolumeText").GetComponent<Text>();
            volumeFill = (RectTransform)Find(panel, "VolumeFill");
            var footer = Find(panel, "FooterText").GetComponent<Text>();
            footer.text = "设置会保留到下次游玩。";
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
            bool showMenu = !game.started && !game.PlayerSelectionOpen;
            SetVisible(main, showMenu && !settingsOpen);
            SetVisible(settings, showMenu && settingsOpen);
            if (!settings.activeSelf) return;
            lightLabel.text = game.pref.lightsOn ? "店灯：开" : "店灯：关";
            musicLabel.text = game.pref.bgmOn ? "环境音乐：开" : "环境音乐：关";
            volumeLabel.text = game.pref.musicVolume + " %";
            var bar = (RectTransform)volumeFill.parent;
            volumeFill.sizeDelta = new Vector2(bar.rect.width * game.pref.musicVolume / 100f, volumeFill.sizeDelta.y);
        }

        static void SetVisible(GameObject page, bool visible)
        {
            if (page.activeSelf != visible) page.SetActive(visible);
        }

        Button Wire(Transform root, string name, Action click)
        {
            var button = Find(root, name).GetComponent<Button>();
            button.onClick.AddListener(() => { click(); Refresh(); });
            return button;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            throw new InvalidOperationException("Opening UI is missing " + name);
        }
    }

    public partial class KitchenGame
    {
        public OpeningUiAssets openingUiAssets;
        internal OpeningMenuView openingMenu;
        bool openingSelectionShown;
        bool openingStartSoundPlayed;
        internal bool OpeningUiEnabled => !formalWorld && !automated && !m2Smoke && openingUiAssets != null && openingUiAssets.IsComplete;

        internal void ShowOpeningSelection()
        {
            if (OpeningUiEnabled && !started)
            {
                PlayOpeningStartSoundOnce();
                openingSelectionShown = true;
            }
        }

        /// <summary>
        /// 一次开局序列只播一次“开始游玩”。主菜单进入选猫页时消费掉；
        /// 重开后直接回到选猫页（没有主菜单）时由确认按钮消费。
        /// </summary>
        internal void PlayOpeningStartSoundOnce()
        {
            if (openingStartSoundPlayed) return;
            openingStartSoundPlayed = true;
            PlayStartPlay();
        }

        internal void ReturnToOpeningMenu()
        {
            if (OpeningUiEnabled && !started)
            {
                openingSelectionShown = false;
                openingStartSoundPlayed = false;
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
            openingStartSoundPlayed = false;
            ConfirmedPlayerId = null;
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
