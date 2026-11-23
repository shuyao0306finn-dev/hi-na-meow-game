using MeowKitchen;
using NiniUI.Settings;
using UnityEngine;
using UnityEngine.Events;

namespace NiniUI.Integration
{
    [DefaultExecutionOrder(2100)]
    public sealed class SettingsKitchenBridge : MonoBehaviour
    {
        public KitchenGame game;
        public SettingsPage page;
        public TabletView existingPrograms;
        public bool observeTabletSettings=true;
        public UnityEvent onBackRequested=new UnityEvent();
        bool initialized;
        void OnEnable()
        {
            if(!page)return;
            page.onLightsRequested.AddListener(Lights);page.onSoundRequested.AddListener(Sound);page.onVolumeRequested.AddListener(Volume);
            page.onDefaultsRequested.AddListener(Defaults);page.onBackRequested.AddListener(Back);
        }
        void OnDisable()
        {
            if(!page)return;
            page.onLightsRequested.RemoveListener(Lights);page.onSoundRequested.RemoveListener(Sound);page.onVolumeRequested.RemoveListener(Volume);
            page.onDefaultsRequested.RemoveListener(Defaults);page.onBackRequested.RemoveListener(Back);
        }
        bool CanAct(){return game&&game.pref!=null&&page&&page.gameObject.activeInHierarchy&&(!game.M3ModalOpen||game.TitleSettingsOpen);}
        void Lights(bool value){if(!CanAct())return;game.SetLights(value);Refresh(true);}
        void Sound(bool value){if(!CanAct())return;SettingsMasterAudio.SetEnabled(value);Refresh(true);}
        void Volume(int value){if(!CanAct())return;SettingsMasterAudio.SetVolume(value);Refresh(true);}
        void Defaults(){if(!CanAct())return;game.SetLights(true);SettingsMasterAudio.RestoreDefaults();Refresh(true);}
        void Back(){if(game&&game.TitleSettingsOpen)game.CloseTitleSettings();else if(observeTabletSettings&&game){game.tablet.Back();game.RefreshCursor();}else onBackRequested.Invoke();}
        void LateUpdate()
        {
            if(!game||!page||game.pref==null)return;
            if(!initialized){SettingsMasterAudio.InitializeWithStore(game.pref.Store);game.ApplyBgm(true,100);initialized=true;}
            if(!existingPrograms)existingPrograms=game.tabletView;
            if(observeTabletSettings)
            {
                bool show=game.TitleSettingsOpen||(game.started&&!game.menuOpen&&!game.M3ModalOpen&&game.tablet.IsOpen&&game.tablet.Current==TabletApp.Settings);
                if(page.gameObject.activeSelf!=show){page.gameObject.SetActive(show);if(show)page.ResetVisualState();}
                if(show&&existingPrograms){if(existingPrograms.Frame)existingPrograms.Frame.gameObject.SetActive(false);var scrim=existingPrograms.transform.Find(TabletLayout.TabletUi.Scrim);if(scrim)scrim.gameObject.SetActive(false);}
            }
            if(page.gameObject.activeInHierarchy){var canvas=page.GetComponentInParent<Canvas>();if(canvas){var size=((RectTransform)canvas.transform).rect.size;page.transform.localScale=Vector3.one*Mathf.Min(size.x/1920f,size.y/1080f);}Refresh(false);}
        }
        void Refresh(bool animate){page.Apply(new SettingsSnapshot{lightsOn=game.pref.lightsOn,soundOn=SettingsMasterAudio.Enabled,masterVolume=SettingsMasterAudio.Volume},animate);if(animate)page.ShowSaved();}
    }
}
