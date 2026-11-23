using NiniUI.Integration;
using NiniUI.Settings;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        internal SettingsKitchenBridge settingsUi;
        public bool TitleSettingsOpen => openingMenu && openingMenu.SettingsOpen;
        public void CloseTitleSettings() => openingMenu?.Back();

        internal void InstallSettingsUi(Canvas canvas, TabletView programs, GameObject prefab)
        {
            var controller = new GameObject("Settings controller");
            controller.transform.SetParent(transform, false);
            controller.SetActive(false);
            var instance = Instantiate(prefab, canvas.transform, false);
            instance.name = "Hand drawn settings";
            var rect = (RectTransform)instance.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1920, 1080);
            instance.SetActive(false);
            settingsUi = controller.AddComponent<SettingsKitchenBridge>();
            settingsUi.game = this;
            settingsUi.page = instance.GetComponent<SettingsPage>();
            settingsUi.existingPrograms = programs;
            SettingsMasterAudio.InitializeWithStore(pref.Store);
            ApplyBgm(true, 100);
            // Remove the replaced tablet page; other applications keep their existing views.
            var old = programs.Frame.Find(TabletLayout.TabletUi.SettingsPage);
            if (old) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            controller.SetActive(true);
        }
    }
}
