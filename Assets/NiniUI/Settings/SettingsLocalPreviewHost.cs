using System;
using System.IO;
using UnityEngine;

namespace NiniUI.Settings
{
    // Standalone preview saves only to its explicit preview file, never the
    // game's real settings keys. The main-program adapter owns real persistence.
    public sealed class SettingsLocalPreviewHost : MonoBehaviour
    {
        public SettingsPage page;
        public Light previewLight;
        public AudioSource previewMusic, previewSfx;
        public int backRequests;
        public SettingsSnapshot State { get; private set; }
        public string StorePath { get; private set; }
        float originalListenerVolume;

        void Awake()
        {
            originalListenerVolume = AudioListener.volume;
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-settings-output");
            string dir = index >= 0 && index + 1 < args.Length ? args[index + 1] : Path.Combine(Application.persistentDataPath,"NiniSettingsPreview");
            Directory.CreateDirectory(dir); StorePath = Path.Combine(dir,"preview-settings.json");
            Reload();
            page.onLightsRequested.AddListener(v => { State.lightsOn = v; Save(); });
            page.onSoundRequested.AddListener(v => { State.soundOn = v; Save(); });
            page.onVolumeRequested.AddListener(v => { State.masterVolume = v; Save(); });
            page.onDefaultsRequested.AddListener(() => { State = new SettingsSnapshot(); Save(); });
            page.onBackRequested.AddListener(() => { backRequests++; page.gameObject.SetActive(false); });
            var music = new GameObject("PreviewMusic",typeof(AudioSource)); previewMusic = music.GetComponent<AudioSource>();
            var sfx = new GameObject("PreviewSfx",typeof(AudioSource)); previewSfx = sfx.GetComponent<AudioSource>();
            previewMusic.clip = Tone(220); previewMusic.loop=true; previewMusic.volume=.035f; previewMusic.Play();
            previewSfx.clip=Tone(660); previewSfx.volume=.05f;
            if (!FindObjectOfType<AudioListener>()) Camera.main.gameObject.AddComponent<AudioListener>();
            Apply();
        }
        static AudioClip Tone(float frequency)
        {
            var clip=AudioClip.Create("Preview "+frequency,44100,1,44100,false);var samples=new float[44100];
            for(int i=0;i<samples.Length;i++)samples[i]=Mathf.Sin(2*Mathf.PI*frequency*i/44100f);clip.SetData(samples,0);return clip;
        }
        public void Reload()
        {
            try { State=File.Exists(StorePath)?JsonUtility.FromJson<SettingsSnapshot>(File.ReadAllText(StorePath)):new SettingsSnapshot(); }
            catch { State=new SettingsSnapshot(); }
            if(State==null)State=new SettingsSnapshot();State.masterVolume=Mathf.Clamp(State.masterVolume,0,100);Apply();
        }
        void Save() { File.WriteAllText(StorePath,JsonUtility.ToJson(State));Apply(true);page.ShowSaved();if(previewSfx)previewSfx.Play(); }
        void Apply(bool animate=false)
        {
            if(page)page.Apply(State,animate);if(previewLight)previewLight.intensity=State.lightsOn?1:.15f;
            AudioListener.volume=State.soundOn?State.masterVolume/100f:0;
        }
        void OnDestroy() { AudioListener.volume=originalListenerVolume; }
    }
}
