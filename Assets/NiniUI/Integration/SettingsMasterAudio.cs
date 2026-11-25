using System;
using MeowKitchen;
using UnityEngine;

namespace NiniUI.Integration
{
    // The artist settings page uses these two values for background music only.
    // Keep the v2 keys and migrate the old v1 BGM values once when a key is absent.
    // Critical SFX stay on the KitchenAudioManager bus and never read AudioListener.
    public static class SettingsMasterAudio
    {
        public const string EnabledKey = "hina.settings.v2.masterEnabled";
        public const string VolumeKey = "hina.settings.v2.masterVolume";
        public const int DefaultVolume = 60;

        public static bool Enabled { get; private set; }
        public static int Volume { get; private set; }
        public static bool IsInitialized { get; private set; }
        public static ISettingsStore Store { get { return store; } }
        public static bool UsesMemoryStore { get { return store is MemoryStore; } }

        static ISettingsStore store;

        public static void InitializeWithStore(ISettingsStore settingsStore)
        {
            store = settingsStore ?? CreateDefaultStore();
            Load();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Initialize()
        {
            if (store == null) store = CreateDefaultStore();
            Load();
        }

        static ISettingsStore CreateDefaultStore()
        {
            // The opt-in runtime probe must not read or write the player's real
            // preferences. Normal play keeps the existing persistent store.
            bool audioSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-audio-smoke") >= 0;
            return audioSmoke ? (ISettingsStore)new MemoryStore() : new PrefsStore();
        }

        static void Load()
        {
            Enabled = Read(EnabledKey, LocalSettings.KeyBgm, 1, 0, 1) == 1;
            Volume = Read(VolumeKey, LocalSettings.KeyVolume, DefaultVolume, LocalSettings.MinVolume, LocalSettings.MaxVolume);
            IsInitialized = true;
        }

        static int Read(string key, string legacyKey, int fallback, int min, int max)
        {
            int value = fallback;
            if (store.HasKey(key)) value = store.GetInt(key, fallback);
            else if (!string.IsNullOrEmpty(legacyKey) && store.HasKey(legacyKey)) value = store.GetInt(legacyKey, fallback);
            return value < min || value > max ? fallback : value;
        }

        public static void SetEnabled(bool value)
        {
            if (!IsInitialized) Initialize();
            Enabled = value;
            Save();
        }

        public static void SetVolume(int value)
        {
            if (!IsInitialized) Initialize();
            Volume = Mathf.Clamp(value, LocalSettings.MinVolume, LocalSettings.MaxVolume);
            Save();
        }

        public static void RestoreDefaults()
        {
            if (!IsInitialized) Initialize();
            Enabled = true;
            Volume = DefaultVolume;
            Save();
        }

        static void Save()
        {
            if (store == null) store = CreateDefaultStore();
            // Write both generations so the old tablet UI and the artist page read
            // the same BGM state while migration remains one-way and lossless.
            store.SetInt(EnabledKey, Enabled ? 1 : 0);
            store.SetInt(VolumeKey, Volume);
            store.SetInt(LocalSettings.KeyBgm, Enabled ? 1 : 0);
            store.SetInt(LocalSettings.KeyVolume, Volume);
            store.Flush();
        }

        // Kept for existing call sites. AudioListener is deliberately untouched:
        // this setting controls BGM only. KitchenMusicController forwards the value
        // to KitchenAudioManager.SetMusicEnabled every frame.
        public static void Apply() { }
    }
}