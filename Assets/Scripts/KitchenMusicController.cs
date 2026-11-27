using System;
using System.Collections.Generic;
using System.Reflection;
using NiniUI.Integration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// BGM settings and K/L input adapter. It runs independently of gameplay time,
    /// keeps music alive through pause layers, and blocks track changes while text
    /// entry or a modal dialogue owns the keyboard.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(2200)]
    public sealed class KitchenMusicController : MonoBehaviour
    {
        public const string TrackPrefsKey = "hina.audio.bgmTrack.v1";

        static readonly Dictionary<ISettingsStore, string> memoryTrackIds =
            new Dictionary<ISettingsStore, string>();

        KitchenGame game;
        KitchenAudioManager manager;
        ISettingsStore observedStore;
        bool initialized;

        bool lastTabletOpen;
        bool lastColdStorageOpen;
        int openSerial;

        bool lastPrefBgmOn;
        int lastPrefVolume;
        bool lastMasterBgmOn;
        int lastMasterVolume;

        bool restoreTrackAttempted;
        string lastSelectedTrackId = string.Empty;
        string persistedTrackId = string.Empty;
        string activeContextTrackId = string.Empty;

        float unscaledElapsed;

        public bool MusicEnabled { get; private set; }
        public int MusicVolumePercent { get; private set; }
        public int TrackInputCount { get; private set; }
        public float UnscaledElapsed { get { return unscaledElapsed; } }
        public string SelectedTrackId { get { return manager != null ? manager.SelectedTrackId : string.Empty; } }
        public string ContextTrackId { get { return activeContextTrackId; } }
        public string PersistedTrackId { get { return persistedTrackId; } }
        public KitchenGame Game { get { return game; } }
        public KitchenAudioManager Manager { get { return manager; } }
        public bool IsInitialized { get { return initialized && game != null && manager != null; } }

        public void Initialize(KitchenGame owner, KitchenAudioManager audioManager)
        {
            game = owner;
            manager = audioManager;
            initialized = game != null && manager != null;
            KitchenAudioUi.Attach(game, manager, this);

            observedStore = game != null && game.pref != null ? game.pref.Store : null;
            if (observedStore != null && SettingsMasterAudio.Store != observedStore)
                SettingsMasterAudio.InitializeWithStore(observedStore);

            CaptureSettingBaselines();
            if (SettingsMasterAudio.IsInitialized && game != null && game.pref != null)
            {
                // The artist settings page is the current UI; mirror its BGM value
                // into the legacy fields so old callers keep reading the same state.
                game.pref.bgmOn = SettingsMasterAudio.Enabled;
                game.pref.musicVolume = SettingsMasterAudio.Volume;
                CaptureSettingBaselines();
            }

            lastTabletOpen = game != null && game.tablet != null && game.tablet.IsOpen;
            lastColdStorageOpen = game != null && game.ColdStorageOpen;
            persistedTrackId = ReadTrackId();
            lastSelectedTrackId = manager != null ? manager.SelectedTrackId : string.Empty;
        }

        void OnEnable()
        {
            // Re-enabling must not mistake an already-open page for a new open edge.
            if (game == null) return;
            lastTabletOpen = game.tablet != null && game.tablet.IsOpen;
            lastColdStorageOpen = game.ColdStorageOpen;
        }

        void OnDestroy()
        {
            KitchenAudioUi.Detach(manager);
        }

        void Update()
        {
            // Music input must keep working while business clocks are paused.
            unscaledElapsed += Time.unscaledDeltaTime;
            if (!initialized || game == null || manager == null) return;

            SynchronizeSettings();
            RestoreSavedTrackWhenAvailable();
            ObserveContextTrack();
            ObserveOpenEdges();

            bool previous = Input.GetKeyDown(KeyCode.K);
            bool next = Input.GetKeyDown(KeyCode.L);
            if (next || previous) HandleTrackInput(next, previous);
            // Natural track advance and external selections persist on the frame they change.
            RememberCurrentTrack();
        }

        /// <summary>
        /// K/L are accepted during ordinary pause, tablet, settings, camera and
        /// freezer layers. Name fields, modal dialogue and other text-entry modes
        /// retain the keys for typing.
        /// </summary>
        public bool CanSwitchMusic()
        {
            if (game == null || manager == null || !game.started) return false;
            if (game.PlayerSelectionOpen || game.FirstDayModalOpen || game.M3ModalOpen) return false;
            if (IsTextInputFocused()) return false;
            return manager.PlaylistCount > 0;
        }

        /// <summary>Exposed for focused input checks; Update still reads key-down edges.</summary>
        public bool HandleTrackInput(bool next, bool previous)
        {
            if (!next && !previous) return false;
            if (!CanSwitchMusic()) return false;

            // If both land in one frame, next is the newest target and wins.
            if (next) manager.NextTrack();
            else manager.PreviousTrack();
            TrackInputCount++;
            RememberCurrentTrack();
            return true;
        }

        public static bool IsTextInputFocused()
        {
            if (!string.IsNullOrEmpty(Input.compositionString)) return true;

            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (selected != null && HasFocusedInput(selected)) return true;

            InputField[] fields = Resources.FindObjectsOfTypeAll<InputField>();
            for (int i = 0; i < fields.Length; i++)
            {
                InputField field = fields[i];
                if (field != null && field.isActiveAndEnabled && field.isFocused) return true;
            }
            return false;
        }

        static bool HasFocusedInput(GameObject selected)
        {
            Component[] components = selected.GetComponents<Component>();
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null) continue;
                InputField field = component as InputField;
                if (field != null && field.isFocused) return true;
                if (IsFocusedTmpInput(component)) return true;
            }
            return false;
        }

        static bool IsFocusedTmpInput(Component component)
        {
            Type type = component.GetType();
            while (type != null)
            {
                if (string.Equals(type.FullName, "TMPro.TMP_InputField", StringComparison.Ordinal))
                {
                    PropertyInfo focused = type.GetProperty("isFocused", BindingFlags.Instance | BindingFlags.Public);
                    if (focused != null && focused.PropertyType == typeof(bool))
                        return (bool)focused.GetValue(component, null);
                    return false;
                }
                type = type.BaseType;
            }
            return false;
        }

        void SynchronizeSettings()
        {
            if (game.pref == null) return;
            ISettingsStore currentStore = game.pref.Store;
            if (currentStore != observedStore)
            {
                observedStore = currentStore;
                if (observedStore != null && SettingsMasterAudio.Store != observedStore)
                    SettingsMasterAudio.InitializeWithStore(observedStore);
                CaptureSettingBaselines();
                if (game.pref.bgmOn != SettingsMasterAudio.Enabled || game.pref.musicVolume != SettingsMasterAudio.Volume)
                {
                    game.pref.bgmOn = SettingsMasterAudio.Enabled;
                    game.pref.musicVolume = SettingsMasterAudio.Volume;
                }
            }

            bool prefChanged = game.pref.bgmOn != lastPrefBgmOn || game.pref.musicVolume != lastPrefVolume;
            bool masterChanged = SettingsMasterAudio.Enabled != lastMasterBgmOn || SettingsMasterAudio.Volume != lastMasterVolume;

            if (prefChanged && !masterChanged)
            {
                // The old tablet UI still writes LocalSettings. Mirror that accepted
                // change into the artist page's BGM keys before reading it back.
                SettingsMasterAudio.SetEnabled(game.pref.bgmOn);
                SettingsMasterAudio.SetVolume(game.pref.musicVolume);
            }

            bool useMaster = SettingsMasterAudio.IsInitialized;
            MusicEnabled = useMaster ? SettingsMasterAudio.Enabled : game.pref.bgmOn;
            MusicVolumePercent = useMaster ? SettingsMasterAudio.Volume : game.pref.musicVolume;
            game.pref.bgmOn = MusicEnabled;
            game.pref.musicVolume = MusicVolumePercent;

            // The settings label is a master sound control. Apply it explicitly to
            // both buses without touching AudioListener or either transport.
            manager.SetMusicEnabled(MusicEnabled, MusicVolumePercent / 100f);
            manager.SetSfxEnabled(MusicEnabled, MusicVolumePercent / 100f);
            CaptureSettingBaselines();
        }

        void CaptureSettingBaselines()
        {
            if (game != null && game.pref != null)
            {
                lastPrefBgmOn = game.pref.bgmOn;
                lastPrefVolume = game.pref.musicVolume;
            }
            lastMasterBgmOn = SettingsMasterAudio.Enabled;
            lastMasterVolume = SettingsMasterAudio.Volume;
        }

        void ObserveOpenEdges()
        {
            bool tabletOpen = game.tablet != null && game.tablet.IsOpen;
            if (tabletOpen && !lastTabletOpen) PlayOpenSfx(KitchenSfxIds.TabletOpen, "tablet");
            lastTabletOpen = tabletOpen;

            bool coldOpen = game.ColdStorageOpen;
            if (coldOpen && !lastColdStorageOpen) PlayOpenSfx(KitchenSfxIds.FreezerOpen, "freezer");
            lastColdStorageOpen = coldOpen;
        }

        void ObserveContextTrack()
        {
            string desired = ResolveContextTrack();
            if (string.IsNullOrEmpty(desired) || string.Equals(desired, activeContextTrackId, StringComparison.Ordinal)) return;
            activeContextTrackId = desired;
            manager.SelectTrack(desired);
        }

        internal string ResolveContextTrack()
        {
            if (manager == null || manager.Config == null || game == null) return string.Empty;
            if (!game.started || game.PlayerSelectionOpen || game.CurrentDayPhase == DayPhase.SelectCat)
                return manager.Config.FindMusic(KitchenBgmIds.Title) != null ? KitchenBgmIds.Title : string.Empty;
            if (game.IsBankrupt || game.CurrentDayPhase == DayPhase.Bankrupt)
                return manager.Config.FindMusic(KitchenBgmIds.Failure) != null ? KitchenBgmIds.Failure : string.Empty;
            if (game.CurrentDayPhase == DayPhase.AwaitFinalMoney || game.CurrentDayPhase == DayPhase.Closing ||
                game.CurrentDayPhase == DayPhase.EndOptions)
                return manager.Config.FindMusic(KitchenBgmIds.DayEnd) != null ? KitchenBgmIds.DayEnd : string.Empty;
            if (game.model != null && (game.model.FireAt(Spot.Pan) || game.model.FireAt(Spot.Pan2)))
                return manager.Config.FindMusic(KitchenBgmIds.Hazard) != null ? KitchenBgmIds.Hazard : string.Empty;
            return manager.Config.FindMusic(KitchenBgmIds.Kitchen) != null ? KitchenBgmIds.Kitchen : string.Empty;
        }



        /// <summary>
        /// Called by a success-only tablet/freezer button handler. It consumes the
        /// real closed-to-open edge immediately, so the shared generic click is not
        /// stacked with the dedicated open sound and the next frame cannot replay it.
        /// </summary>
        public void ObserveOpenNow()
        {
            if (!initialized || game == null || manager == null) return;
            ObserveOpenEdges();
        }
        void PlayOpenSfx(string sfxId, string sourceId)
        {
            openSerial++;
            manager.PlayOneShot(sfxId, "ui:" + sourceId,
                sourceId + "-open:" + openSerial, Vector3.zero);
        }

        void RestoreSavedTrackWhenAvailable()
        {
            if (restoreTrackAttempted || manager.PlaylistCount <= 0) return;
            restoreTrackAttempted = true;
            string saved = ReadTrackId();
            if (!string.IsNullOrEmpty(saved)) manager.SelectTrack(saved);
            RememberCurrentTrack();
        }

        void RememberCurrentTrack()
        {
            string selected = manager.SelectedTrackId;
            if (string.IsNullOrEmpty(selected)) return;
            if (manager.Config != null && manager.Config.FindMusic(selected) == null) return;
            bool selectionChanged = !string.Equals(selected, lastSelectedTrackId, StringComparison.Ordinal);
            bool persistedChanged = !string.Equals(selected, persistedTrackId, StringComparison.Ordinal);
            lastSelectedTrackId = selected;
            if (!selectionChanged && !persistedChanged) return;
            if (persistedChanged)
            {
                persistedTrackId = selected;
                WriteTrackId(selected);
            }
        }

        string ReadTrackId()
        {
            ISettingsStore store = game != null && game.pref != null ? game.pref.Store : null;
            if (store == null) return string.Empty;
            if (UsesRealPrefs(store)) return PlayerPrefs.GetString(TrackPrefsKey, string.Empty);
            string value;
            return memoryTrackIds.TryGetValue(store, out value) ? value : string.Empty;
        }

        void WriteTrackId(string trackId)
        {
            ISettingsStore store = game != null && game.pref != null ? game.pref.Store : null;
            if (store == null || string.IsNullOrEmpty(trackId)) return;
            if (UsesRealPrefs(store))
            {
                PlayerPrefs.SetString(TrackPrefsKey, trackId);
                PlayerPrefs.Save();
                return;
            }
            memoryTrackIds[store] = trackId;
        }

        static bool UsesRealPrefs(ISettingsStore store)
        {
            if (!(store is PrefsStore)) return false;
            return Array.IndexOf(Environment.GetCommandLineArgs(), "-audio-smoke") < 0;
        }
    }
}
