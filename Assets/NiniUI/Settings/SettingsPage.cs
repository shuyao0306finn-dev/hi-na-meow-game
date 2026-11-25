using System;
using System.Collections;
using MeowKitchen;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.Settings
{
    [Serializable] public sealed class BoolSettingEvent : UnityEvent<bool> { }
    [Serializable] public sealed class IntSettingEvent : UnityEvent<int> { }
    [Serializable] public sealed class SettingsSnapshot
    {
        public bool lightsOn = true, soundOn = true;
        public int masterVolume = 60;
    }

    public sealed class SettingsPage : MonoBehaviour
    {
        public Button lightsButton, soundButton, backButton, defaultsButton;
        public Slider volumeSlider;
        public Image volumeFill;
        public Text lightsState, soundState, volumeValue;
        public Text[] keyNames, keyDescriptions;
        public FishSettingsMotion[] rows;
        public FishSettingsMotion lightsMotion, soundMotion, backMotion, defaultsMotion, saveMotion;
        public BoolSettingEvent onLightsRequested = new BoolSettingEvent(), onSoundRequested = new BoolSettingEvent();
        public IntSettingEvent onVolumeRequested = new IntSettingEvent();
        public UnityEvent onDefaultsRequested = new UnityEvent(), onBackRequested = new UnityEvent();
        public bool Busy { get; private set; }
        SettingsSnapshot snapshot;

        void Awake()
        {
            lightsButton.onClick.AddListener(() => { if (!Busy && snapshot != null) KitchenAudioUi.Run(lightsButton, "settings.lights", () => onLightsRequested.Invoke(!snapshot.lightsOn)); });
            soundButton.onClick.AddListener(() => { if (!Busy && snapshot != null) KitchenAudioUi.Run(soundButton, "settings.music", () => onSoundRequested.Invoke(!snapshot.soundOn)); });
            defaultsButton.onClick.AddListener(() => { if (!Busy) KitchenAudioUi.Run(defaultsButton, "settings.defaults", () => { defaultsMotion.Highlight(); onDefaultsRequested.Invoke(); }); });
            backButton.onClick.AddListener(() => { if (!Busy) KitchenAudioUi.Run(backButton, "settings.back", () => StartCoroutine(Back())); });
            volumeSlider.onValueChanged.AddListener(v => { if(volumeFill)volumeFill.fillAmount=v/100f;if (!Busy) onVolumeRequested.Invoke(Mathf.RoundToInt(v)); });
        }
        IEnumerator Back()
        {
            Busy = true; backMotion.Highlight(); yield return new WaitForSecondsRealtime(.38f);
            backMotion.Rest(); Busy = false; onBackRequested.Invoke();
        }
        void OnDisable() { StopAllCoroutines(); Busy = false; }
        void OnEnable() { if (snapshot != null && lightsMotion) ResetVisualState(); }
        public void Apply(SettingsSnapshot value, bool animate = false)
        {
            bool first = snapshot == null;
            bool lightChanged = first || snapshot.lightsOn != value.lightsOn;
            bool soundChanged = first || snapshot.soundOn != value.soundOn;
            snapshot = new SettingsSnapshot { lightsOn = value.lightsOn, soundOn = value.soundOn, masterVolume = Mathf.Clamp(value.masterVolume, 0, 100) };
            if (lightChanged) lightsMotion.SetToggle(snapshot.lightsOn, animate && !first);
            if (soundChanged) soundMotion.SetToggle(snapshot.soundOn, animate && !first);
            lightsState.text = snapshot.lightsOn ? "打开" : "关闭";
            soundState.text = snapshot.soundOn ? "打开" : "关闭";
            lightsState.color = snapshot.lightsOn ? new Color(.42f,.70f,.57f) : new Color(1,.36f,.30f);
            soundState.color = snapshot.soundOn ? new Color(.42f,.70f,.57f) : new Color(1,.36f,.30f);
            volumeSlider.SetValueWithoutNotify(snapshot.masterVolume);
            if(volumeFill)volumeFill.fillAmount=snapshot.masterVolume/100f;
            volumeValue.text = snapshot.masterVolume + "%";
        }
        public void ShowSaved() { saveMotion.Highlight(); }
        public void ResetVisualState()
        {
            foreach (var row in rows) row.Rest();
            backMotion.Rest(); defaultsMotion.Rest(); saveMotion.Rest();
            if (snapshot != null) { lightsMotion.SetToggle(snapshot.lightsOn, false); soundMotion.SetToggle(snapshot.soundOn, false); }
        }
    }
}
