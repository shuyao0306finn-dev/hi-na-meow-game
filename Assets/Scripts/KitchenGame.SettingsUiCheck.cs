using System;
using System.Collections;
using NiniUI.Integration;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        bool settingsUiCheck;

        IEnumerator RunSettingsUiCheck()
        {
            var check = CheckSettingsUi();
            while (true)
            {
                bool more;
                try { more = check.MoveNext(); }
                catch (Exception error) { Debug.LogException(error); FinishSmoke(false, error.ToString()); yield break; }
                if (!more) break;
                yield return check.Current;
            }
            FinishSmoke(true, "Settings integration: title and tablet entry, real lights, shared BGM/SFX sound controls, slider/fill, persistence, defaults, animated return and cancelled close.");
        }

        IEnumerator CheckSettingsUi()
        {
            System.IO.Directory.CreateDirectory(EvidenceDirectory);
            while (!Application.isBatchMode && !UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return new WaitForSecondsRealtime(.4f);
            var input = EventSystem.current.GetComponent<StandaloneInputModule>();
            if (input) input.enabled = false;
            var page = settingsUi.page;
            var musicDescription = page.transform.Find("SoundDescription").GetComponent<UnityEngine.UI.Text>();
            KitchenChecks.Require(musicDescription.text.Contains("背景音乐") && musicDescription.text.Contains("操作提示音"),
                "settings description explains shared BGM and operation sound controls");
            var menu = openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true);
            yield return CaptureOpening("设置检查_入口.png");
            Canvas.ForceUpdateCanvases();
            var entryRect=(RectTransform)menu.settingsButton.transform;
            var entryPointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,entryRect.TransformPoint(entryRect.rect.center))};
            var entryHits=new System.Collections.Generic.List<RaycastResult>(); EventSystem.current.RaycastAll(entryPointer,entryHits);
            Debug.Log("SETTINGS_ENTRY "+entryPointer.position+" active="+menu.settingsButton.isActiveAndEnabled+" started="+started+" selection="+PlayerSelectionOpen+" hits="+string.Join(",",entryHits.ConvertAll(h=>h.gameObject.name)));
            ClickCookingHud(menu.settingsButton);
            yield return new WaitForSecondsRealtime(.55f);
            KitchenChecks.Require(TitleSettingsOpen && page.gameObject.activeInHierarchy && Paused,
                "title settings is visible and uses the existing pause gate");
            KitchenChecks.Require(!page.GetComponentInChildren<NiniUI.Settings.SettingsLocalPreviewHost>(true) &&
                !page.GetComponentInChildren<NiniUI.Settings.SettingsPreviewChecks>(true), "no independent preview host is attached");
            ClickCookingHud(page.lightsButton);
            KitchenChecks.Require(!pref.lightsOn && Mathf.Approximately(world.sunLight.intensity, KitchenWorld.SunIntensityOff),
                "title toggle switches the actual kitchen light despite the pre-start modal");
            yield return new WaitForSecondsRealtime(.55f);
            KitchenChecks.Require(page.lightsMotion.completedAnimations > 0, "original Spine toggle completes while game is paused");
            ClickCookingHud(page.soundButton);
            page.volumeSlider.value = 37;
            yield return null;
            KitchenChecks.Require(!SettingsMasterAudio.Enabled && Mathf.Approximately(AudioListener.volume, 1f) &&
                SettingsMasterAudio.Volume == 37 && !AudioManager.SfxEnabled && Mathf.Approximately(AudioManager.SfxVolume, .37f),
                "shared sound mute retains volume and silences the explicit SFX bus without touching AudioListener");
            ClickCookingHud(page.soundButton);
            yield return null;
            KitchenChecks.Require(Mathf.Approximately(AudioListener.volume, 1f) && Mathf.Approximately(audioSource.volume, .25f) &&
                SettingsMasterAudio.Enabled && SettingsMasterAudio.Volume == 37 && AudioManager.SfxEnabled &&
                Mathf.Approximately(AudioManager.SfxVolume, .37f),
                "shared sound settings restore both buses through the unified manager");
            // The real slider receives a pointer gesture through its existing input handler.
            var area = (RectTransform)page.volumeSlider.handleRect.parent;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(new Vector2(area.rect.xMin + area.rect.width * .73f, area.rect.center.y))) };
            ExecuteEvents.Execute(page.volumeSlider.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(page.volumeSlider.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(page.volumeSlider.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            KitchenChecks.Require(Mathf.Abs(SettingsMasterAudio.Volume - 73) <= 1 &&
                Mathf.Approximately(page.volumeFill.fillAmount, SettingsMasterAudio.Volume / 100f), "actual pointer moves slider and color fill together");
            foreach (int volume in new[] { 0, 100, 37 })
            {
                page.volumeSlider.value = volume;
                KitchenChecks.Require(Mathf.Approximately(AudioListener.volume, 1f) && SettingsMasterAudio.Volume == volume &&
                    Mathf.Approximately(page.volumeFill.fillAmount, volume / 100f), "master range and fill " + volume);
            }
            SettingsMasterAudio.InitializeWithStore(pref.Store);
            KitchenChecks.Require(SettingsMasterAudio.Volume == 37 && SettingsMasterAudio.Enabled, "saved settings reload through the injected store");
            yield return new WaitForSecondsRealtime(.65f);
            yield return CaptureOpening("设置_主菜单入口_1440x900.png");
            ClickCookingHud(page.defaultsButton);
            KitchenChecks.Require(pref.lightsOn && SettingsMasterAudio.Enabled && SettingsMasterAudio.Volume == 60 &&
                Mathf.Approximately(AudioListener.volume, 1f), "restore defaults updates saved state and actual light while SFX remains independent");
            ClickCookingHud(page.backButton);
            yield return new WaitForSecondsRealtime(.55f);
            KitchenChecks.Require(!TitleSettingsOpen && !page.gameObject.activeSelf && menu.gameObject.activeInHierarchy,
                "animated title return restores the main menu");
            ShowOpeningSelection();
            yield return null;
            KitchenChecks.Require(!page.gameObject.activeSelf, "settings does not appear behind cat selection");
            fishOpening.Page.PlayerName.text = "设置核对";
            fishOpening.Page.ShopName.text = "设置试玩";
            fishOpening.Page.Confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.3f);
            tablet.Open(); RefreshCursor();
            yield return new WaitForSecondsRealtime(.3f);
            ClickTabletControl(0);
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(started && tablet.Current == TabletApp.Settings && Paused && page.gameObject.activeInHierarchy &&
                !tabletView.Frame.gameObject.activeInHierarchy && !tabletDesktop.page.gameObject.activeInHierarchy &&
                !tabletView.Frame.Find(TabletLayout.TabletUi.SettingsPage), "tablet routes to the same page with the legacy settings object removed");
            Screen.SetResolution(1280, 720, false);
            yield return new WaitForSecondsRealtime(.35f);
            yield return CaptureOpening("设置_平板入口_1280x720.png");
            ClickCookingHud(page.backButton);
            tablet.Close(); RefreshCursor();
            yield return new WaitForSecondsRealtime(.1f);
            KitchenChecks.Require(!page.gameObject.activeSelf && !page.Busy, "Tab-style close cancels a pending animated return");
            tablet.OpenApp(TabletApp.Settings); RefreshCursor();
            yield return new WaitForSecondsRealtime(.6f);
            KitchenChecks.Require(tablet.Current == TabletApp.Settings && page.gameObject.activeSelf && !page.Busy,
                "reopening keeps the current page without a delayed stale return");
            ClickCookingHud(page.backButton);
            yield return new WaitForSecondsRealtime(.55f);
            KitchenChecks.Require(tablet.IsOpen && tablet.Current == TabletApp.Desktop && tabletDesktop.page.gameObject.activeInHierarchy &&
                !page.gameObject.activeSelf, "tablet return restores the artist desktop");
        }
    }
}
