using UnityEngine;
using MeowKitchen;

namespace NiniUI.Integration
{
    // User confirmed a master sound control on 2026-11-22. Keep separate keys
    // from the old BGM-only settings; migrate their values once when absent.
    public static class SettingsMasterAudio
    {
        public const string EnabledKey="hina.settings.v2.masterEnabled";
        public const string VolumeKey="hina.settings.v2.masterVolume";
        public const int DefaultVolume=60;
        public static bool Enabled { get; private set; }
        public static int Volume { get; private set; }
        static ISettingsStore store;
        public static void InitializeWithStore(ISettingsStore settingsStore){store=settingsStore;Initialize();}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Initialize()
        {
            if(store==null)store=new PrefsStore();
            Enabled=Read(EnabledKey,Read("hina.settings.v1.bgmOn",1,0,1),0,1)==1;
            Volume=Read(VolumeKey,Read("hina.settings.v1.musicVolume",60,0,100),0,100);
            Apply();
        }
        static int Read(string key,int fallback,int min,int max){int n=store.GetInt(key,fallback);return n<min||n>max?fallback:n;}
        public static void SetEnabled(bool value){Enabled=value;Save();}
        public static void SetVolume(int value){Volume=Mathf.Clamp(value,0,100);Save();}
        public static void RestoreDefaults(){Enabled=true;Volume=DefaultVolume;Save();}
        static void Save(){store.SetInt(EnabledKey,Enabled?1:0);store.SetInt(VolumeKey,Volume);store.Flush();Apply();}
        public static void Apply(){AudioListener.volume=Enabled?Volume/100f:0;}
    }
}
