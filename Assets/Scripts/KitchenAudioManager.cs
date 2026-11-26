using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// Runtime owner for all kitchen sound effects and background music. Gameplay and
    /// UI code call this component; it never interprets gameplay state and never
    /// changes progress, money, inventory, orders or the shift clock.
    ///
    /// The manager owns a private child container for every AudioSource so repeated
    /// initialisation cannot leave orphaned voices behind. Background music uses at
    /// most two sources: the selected track and one outgoing track for a crossfade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KitchenAudioManager : MonoBehaviour
    {
        public const string DefaultResourcePath = KitchenAudioConfig.DefaultResourcePath;
        public const float DefaultMusicFadeSeconds = 0.3f;
        const int OneShotSourceCount = 4;

        [Header("Runtime")]
        [Tooltip("Crossfade duration used for manual and natural BGM changes.")]
        [SerializeField, Min(0f)] float musicFadeSeconds = DefaultMusicFadeSeconds;

        KitchenAudioConfig config;
        bool initialized;
        bool scenePaused;

        Transform sourceContainer;
        readonly List<AudioSource> oneShotPool = new List<AudioSource>();
        readonly Dictionary<string, AudioSource> eventSources = new Dictionary<string, AudioSource>(StringComparer.Ordinal);
        readonly Dictionary<string, int> eventPlayCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly HashSet<string> playedEvents = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<LoopKey, LoopVoice> loops = new Dictionary<LoopKey, LoopVoice>();
        readonly HashSet<string> loggedDiagnostics = new HashSet<string>(StringComparer.Ordinal);

        int oneShotCursor;
        readonly int[] oneShotUseOrder = new int[OneShotSourceCount];
        int oneShotUseSerial;
        int playedOneShotCount;
        int suppressedDuplicateCount;
        int missingClipCount;
        string lastClearedRunId;

        readonly AudioSource[] musicSources = new AudioSource[2];
        readonly MusicRuntime[] musicSlots = new MusicRuntime[2];
        readonly List<MusicTrack> musicTracks = new List<MusicTrack>();
        readonly Dictionary<string, int> musicIndexById = new Dictionary<string, int>(StringComparer.Ordinal);
        int selectedMusicIndex = -1;
        int activeMusicSlot = -1;
        int fadingMusicSlot = -1;
        float activeMusicGain;
        float fadingMusicGain;
        float activeTrackGain = 1f;
        float fadingTrackGain = 1f;
        float activeStartRealtime;
        bool musicEnabled = true;
        float musicVolume = 1f;
        bool musicAudible;
        bool selectionChangedWhileMuted;
        string selectedTrackId = string.Empty;
        bool sfxEnabled = true;
        float sfxVolume = 1f;

        // Read-only diagnostics used by integration checks. These never expose
        // mutable collections and never affect playback.
        public int ActiveLoopCount { get { return loops.Count; } }
        public int MusicSourceCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < musicSources.Length; i++)
                    if (musicSources[i] != null && musicSources[i].clip != null) count++;
                return count;
            }
        }
        public int PlayedOneShotCount { get { return playedOneShotCount; } }
        public int SuppressedDuplicateCount { get { return suppressedDuplicateCount; } }
        public int MissingClipCount { get { return missingClipCount; } }
        public int PlaylistCount { get { return musicTracks.Count; } }
        public bool ScenePaused { get { return scenePaused; } }
        public bool MusicEnabled { get { return musicEnabled; } }
        public bool MusicAudible { get { return musicAudible; } }
        public float MusicVolume { get { return musicVolume; } }
        public bool SfxEnabled { get { return sfxEnabled; } }
        public float SfxVolume { get { return sfxVolume; } }
        public string SelectedTrackId { get { return selectedTrackId; } }
        public string ActiveMusicTrackId { get; private set; }
        public AudioSource ActiveMusicSource { get { return activeMusicSlot >= 0 && activeMusicSlot < musicSources.Length ? musicSources[activeMusicSlot] : null; } }
        public float MusicFadeSeconds { get { return musicFadeSeconds; } set { musicFadeSeconds = Mathf.Max(0f, value); } }
        public string LastClearedRunId { get { return lastClearedRunId; } }
        public KitchenAudioConfig Config { get { return config; } }
        public bool IsInitialized { get { return initialized; } }

        void Awake()
        {
            // P2 initialises explicitly. No Resources access is forced here so tests
            // can inject an in-memory config before any playback starts.
            musicFadeSeconds = Mathf.Max(0f, musicFadeSeconds);
        }

        void Update()
        {
            if (!initialized) return;
            AdvanceLoopTimers(scenePaused ? 0f : Time.deltaTime);
            AdvanceMusic(Time.unscaledDeltaTime);
        }

        void OnDestroy()
        {
            ReleaseAllRuntimeSources();
        }

        /// <summary>
        /// Binds a configuration. Calling again tears down every owned source and
        /// rebuilds them, so no old voice can survive a config swap. This is intended
        /// to run once per KitchenGame start; SetScenePaused/SetMusicEnabled are the
        /// safe per-frame calls.
        /// </summary>
        public void Initialize(KitchenAudioConfig audioConfig)
        {
            KitchenAudioConfig resolved = audioConfig != null ? audioConfig : KitchenAudioConfig.LoadDefault();
            string previousSelection = selectedTrackId;

            ReleaseAllRuntimeSources(true);
            config = resolved;
            initialized = true;
            missingClipCount = 0;
            suppressedDuplicateCount = 0;
            playedOneShotCount = 0;
            oneShotCursor = 0;
            lastClearedRunId = string.Empty;
            loggedDiagnostics.Clear();

            EnsureSourceContainer();
            EnsureOneShotPool();
            EnsureMusicSources();
            RebuildPlaylist(previousSelection);

            if (resolved == null)
            {
                LogOnce("config-missing", "[KitchenAudio] No KitchenAudioConfig at Resources/" + DefaultResourcePath + "; all audio is safely silent.");
                musicAudible = false;
                return;
            }

            if (resolved.FindMissingSfxIds().Count == KitchenSfxIds.All.Length)
                LogOnce("sfx-empty", "[KitchenAudio] All SFX clips are unbound; gameplay continues silently.");

            musicAudible = musicEnabled && musicVolume > 0f;
            if (musicTracks.Count == 0)
                LogOnce("bgm-empty", "[KitchenAudio] BGM list has no playable clips; music is safely silent.");
            else if (musicAudible)
                StartSelectedTrack(false);
        }

        public bool PlayOneShot(string sfxId, string sourceId, string eventId, Vector3 position)
        {
            if (!initialized) EnsureDefaultInitialized();
            if (string.IsNullOrEmpty(sfxId)) return false;

            if (!string.IsNullOrEmpty(eventId) && playedEvents.Contains(eventId))
            {
                suppressedDuplicateCount++;
                return false;
            }

            KitchenSfxDefinition def = config != null ? config.FindSfx(sfxId) : null;
            if (def == null || def.clip == null)
            {
                missingClipCount++;
                LogOnce("sfx-missing:" + sfxId, "[KitchenAudio] SFX '" + sfxId + "' has no clip; skipped.");
                return false;
            }

            AudioSource source = TakeOneShotSource();
            source.transform.position = position;
            source.spatialBlend = Mathf.Clamp01(def.spatialBlend);
            source.loop = false;
            source.volume = 1f;
            source.PlayOneShot(def.clip, Mathf.Clamp(def.volume, 0f, 2f) * SfxGain);

            playedOneShotCount++;
            if (!string.IsNullOrEmpty(eventId))
            {
                playedEvents.Add(eventId);
                int count;
                eventPlayCounts.TryGetValue(eventId, out count);
                eventPlayCounts[eventId] = count + 1;
                eventSources[eventId] = source;
            }
            return true;
        }

        /// <summary>
        /// Starts or updates one positional continuous sound. Repeating the same
        /// (sourceId, instanceId) updates its timer and position without rebuilding or
        /// restarting the AudioSource. remainingSeconds is scaled by real business
        /// time and freezes while the scene is paused; -1 means until explicitly
        /// stopped. A later -1 on an existing timed loop keeps the existing limit.
        /// </summary>
        public void StartLoop(string sfxId, string sourceId, string instanceId, Vector3 position, float remainingSeconds = -1f)
        {
            if (!initialized) EnsureDefaultInitialized();
            if (string.IsNullOrEmpty(sfxId) || string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(instanceId))
            {
                LogOnce("loop-key", "[KitchenAudio] StartLoop requires sfxId, sourceId and instanceId.");
                return;
            }

            LoopKey key = new LoopKey(sourceId, instanceId);
            LoopVoice existing;
            if (loops.TryGetValue(key, out existing))
            {
                if (string.Equals(existing.SfxId, sfxId, StringComparison.Ordinal))
                {
                    existing.Source.transform.position = position;
                    if (remainingSeconds >= 0f)
                    {
                        if (!existing.Timed)
                        {
                            existing.Timed = true;
                            existing.Remaining = remainingSeconds;
                        }
                        else
                        {
                            // Repeated per-frame calls may only shorten the existing
                            // countdown, never extend it by resupplying a full duration.
                            existing.Remaining = Mathf.Min(existing.Remaining, remainingSeconds);
                        }
                    }
                    KitchenSfxDefinition repeated = config != null ? config.FindSfx(sfxId) : null;
                    if (repeated != null)
                    {
                        existing.Source.volume = Mathf.Clamp(repeated.volume, 0f, 2f) * SfxGain;
                        existing.Source.spatialBlend = Mathf.Clamp01(repeated.spatialBlend);
                    }
                    if (existing.Timed && existing.Remaining <= 0f)
                        StopLoopInternal(key, "elapsed");
                    return;
                }
                StopLoopInternal(key, "replaced");
            }

            if (remainingSeconds >= 0f && remainingSeconds <= 0f) return;

            KitchenSfxDefinition def = config != null ? config.FindSfx(sfxId) : null;
            if (def == null || def.clip == null)
            {
                missingClipCount++;
                LogOnce("sfx-missing:" + sfxId, "[KitchenAudio] SFX '" + sfxId + "' has no clip; skipped.");
                return;
            }

            AudioSource source = CreateSource("Loop_" + Sanitize(sfxId) + "_" + Sanitize(instanceId), position, def.spatialBlend);
            source.clip = def.clip;
            source.loop = true;
            source.volume = Mathf.Clamp(def.volume, 0f, 2f) * SfxGain;
            source.time = 0f;
            source.Play();

            var voice = new LoopVoice
            {
                Key = key,
                SfxId = sfxId,
                Source = source,
                Timed = remainingSeconds >= 0f,
                Remaining = remainingSeconds,
                PausedByScene = false
            };
            loops.Add(key, voice);

            if (scenePaused)
            {
                source.Pause();
                voice.PausedByScene = true;
            }
        }

        public void StopLoop(string sourceId, string instanceId, string reason)
        {
            if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(instanceId)) return;
            StopLoopInternal(new LoopKey(sourceId, instanceId), reason);
        }

        public void SetScenePaused(bool paused)
        {
            if (scenePaused == paused) return;
            scenePaused = paused;

            foreach (LoopVoice voice in loops.Values)
            {
                if (paused)
                {
                    if (voice.Source != null && voice.Source.isPlaying)
                    {
                        voice.Source.Pause();
                        voice.PausedByScene = true;
                    }
                }
                else if (voice.PausedByScene && voice.Source != null)
                {
                    voice.Source.UnPause();
                    voice.PausedByScene = false;
                }
            }
            // Music is intentionally untouched: pause layers keep BGM playing, and
            // one-shot UI sounds use their own sources.
        }

        /// <summary>
        /// Controls the SFX bus without touching AudioListener or the independent BGM
        /// transport. The settings screen mirrors its sound toggle and volume here.
        /// </summary>
        public void SetSfxEnabled(bool enabled, float volume)
        {
            sfxEnabled = enabled;
            sfxVolume = Mathf.Clamp01(volume);
            foreach (LoopVoice voice in loops.Values)
            {
                if (voice == null || voice.Source == null) continue;
                KitchenSfxDefinition def = config != null ? config.FindSfx(voice.SfxId) : null;
                if (def != null) voice.Source.volume = Mathf.Clamp(def.volume, 0f, 2f) * SfxGain;
            }
        }

        /// <summary>Plays the tutorial typewriter click on the shared UI/SFX bus.</summary>
        public bool PlayTyping()
        {
            if (!initialized) EnsureDefaultInitialized();
            if (config == null || config.typingClip == null)
            {
                missingClipCount++;
                LogOnce("typing-missing", "[KitchenAudio] Typing clip is unbound; tutorial text remains silent.");
                return false;
            }

            AudioSource source = TakeOneShotSource();
            source.transform.position = Vector3.zero;
            source.spatialBlend = 0f;
            source.loop = false;
            source.volume = 1f;
            source.PlayOneShot(config.typingClip, Mathf.Clamp(config.typingVolume, 0f, 2f) * SfxGain);
            playedOneShotCount++;
            return true;
        }

        public void ClearSceneSounds(string runId)
        {
            lastClearedRunId = runId ?? string.Empty;
            var keys = new List<LoopKey>(loops.Keys);
            for (int i = 0; i < keys.Count; i++) StopLoopInternal(keys[i], "clear:" + lastClearedRunId);

            for (int i = 0; i < oneShotPool.Count; i++)
                if (oneShotPool[i] != null) oneShotPool[i].Stop();
            playedEvents.Clear();
            eventPlayCounts.Clear();
            eventSources.Clear();
            oneShotCursor = 0;
            oneShotUseSerial = 0;
            Array.Clear(oneShotUseOrder, 0, oneShotUseOrder.Length);
            suppressedDuplicateCount = 0;
            // BGM, its selection, and its position are deliberately preserved.
        }

        /// <summary>
        /// Controls only background music. Calling every frame with unchanged values
        /// is a no-op. SFX remain on their own bus. Muting preserves the current track
        /// and play position; selecting another track while muted makes the next
        /// unmute start that track from the beginning.
        /// </summary>
        public void SetMusicEnabled(bool enabled, float volume)
        {
            volume = Mathf.Clamp01(volume);
            bool nowAudible = enabled && volume > 0f;
            bool sameSettings = enabled == musicEnabled && Mathf.Approximately(volume, musicVolume);
            if (sameSettings && nowAudible == musicAudible)
            {
                ApplyMusicVolumes();
                return;
            }

            bool wasAudible = musicAudible;
            musicEnabled = enabled;
            musicVolume = volume;
            musicAudible = nowAudible;

            if (!nowAudible)
            {
                if (wasAudible) PauseMusicSources();
                ApplyMusicVolumes();
                return;
            }

            if (!wasAudible)
            {
                if (selectionChangedWhileMuted)
                {
                    selectionChangedWhileMuted = false;
                    StopMusicSources();
                    StartSelectedTrack(false);
                }
                else if (activeMusicSlot >= 0 && musicSources[activeMusicSlot] != null && musicSources[activeMusicSlot].clip != null)
                {
                    UnPauseMusicSources();
                    ApplyMusicVolumes();
                }
                else
                {
                    StartSelectedTrack(false);
                }
            }
            else
            {
                ApplyMusicVolumes();
            }
        }

        public void SelectTrack(string trackId)
        {
            SelectTrackInternal(trackId, false);
        }

        void SelectTrackInternal(string trackId, bool restartIfSame)
        {
            if (!initialized) EnsureDefaultInitialized();
            if (musicTracks.Count == 0) return;

            int index = ResolveTrackIndex(trackId);
            if (index < 0) index = 0;
            bool sameSelection = index == selectedMusicIndex;
            if (sameSelection && !restartIfSame)
                return; // Configuration/UI resync of the current ID is not a restart command.

            selectedMusicIndex = index;
            selectedTrackId = musicTracks[index].Id;
            ActiveMusicTrackId = selectedTrackId;

            if (!musicAudible)
            {
                StopMusicSources();
                selectionChangedWhileMuted = true;
                return;
            }

            // Next/Previous always begin at the head, including a one-track playlist.
            StartSelectedTrack(false);
        }

        public void NextTrack()
        {
            if (!initialized) EnsureDefaultInitialized();
            if (musicTracks.Count == 0) return;
            int index = selectedMusicIndex < 0 ? 0 : (selectedMusicIndex + 1) % musicTracks.Count;
            SelectTrackInternal(musicTracks[index].Id, true);
        }

        public void PreviousTrack()
        {
            if (!initialized) EnsureDefaultInitialized();
            if (musicTracks.Count == 0) return;
            int index = selectedMusicIndex < 0 ? musicTracks.Count - 1 : (selectedMusicIndex - 1 + musicTracks.Count) % musicTracks.Count;
            SelectTrackInternal(musicTracks[index].Id, true);
        }

        public AudioSource FindLoopSource(string sourceId, string instanceId)
        {
            if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(instanceId)) return null;
            LoopVoice voice;
            return loops.TryGetValue(new LoopKey(sourceId, instanceId), out voice) ? voice.Source : null;
        }

        public bool TryGetLoopRemaining(string sourceId, string instanceId, out float remainingSeconds)
        {
            LoopVoice voice;
            if (!string.IsNullOrEmpty(sourceId) && !string.IsNullOrEmpty(instanceId) &&
                loops.TryGetValue(new LoopKey(sourceId, instanceId), out voice) && voice.Timed)
            {
                remainingSeconds = Mathf.Max(0f, voice.Remaining);
                return true;
            }
            remainingSeconds = -1f;
            return false;
        }

        public AudioSource FindOneShotSource(string eventId)
        {
            if (string.IsNullOrEmpty(eventId)) return null;
            AudioSource source;
            return eventSources.TryGetValue(eventId, out source) ? source : null;
        }

        public bool WasEventPlayed(string eventId)
        {
            return !string.IsNullOrEmpty(eventId) && playedEvents.Contains(eventId);
        }

        public int GetEventPlayCount(string eventId)
        {
            int count;
            return !string.IsNullOrEmpty(eventId) && eventPlayCounts.TryGetValue(eventId, out count) ? count : 0;
        }

        public AudioSource FindMusicSource(string trackId)
        {
            if (string.IsNullOrEmpty(trackId)) return null;
            // Prefer the currently selected source over one that is only fading out,
            // so diagnostics report the audible target during a transition.
            if (activeMusicSlot >= 0 && activeMusicSlot < musicSlots.Length &&
                musicSlots[activeMusicSlot] != null &&
                string.Equals(musicSlots[activeMusicSlot].TrackId, trackId, StringComparison.Ordinal))
                return musicSources[activeMusicSlot];
            for (int i = 0; i < musicSources.Length; i++)
            {
                AudioSource source = musicSources[i];
                if (source == null || source.clip == null) continue;
                MusicRuntime runtime = musicSlots[i];
                if (runtime != null && string.Equals(runtime.TrackId, trackId, StringComparison.Ordinal)) return source;
            }
            return null;
        }

        void EnsureDefaultInitialized()
        {
            if (!initialized) Initialize(null);
        }

        void AdvanceLoopTimers(float businessDelta)
        {
            if (businessDelta <= 0f || loops.Count == 0) return;
            List<LoopKey> expired = null;
            foreach (KeyValuePair<LoopKey, LoopVoice> pair in loops)
            {
                LoopVoice voice = pair.Value;
                if (!voice.Timed) continue;
                voice.Remaining -= businessDelta;
                if (voice.Remaining <= 0f)
                {
                    if (expired == null) expired = new List<LoopKey>();
                    expired.Add(pair.Key);
                }
            }
            if (expired == null) return;
            for (int i = 0; i < expired.Count; i++) StopLoopInternal(expired[i], "elapsed");
        }

        void StopLoopInternal(LoopKey key, string reason)
        {
            LoopVoice voice;
            if (!loops.TryGetValue(key, out voice)) return;
            loops.Remove(key);
            if (voice.Source != null)
            {
                voice.Source.Stop();
                if (voice.Source.gameObject != null) Destroy(voice.Source.gameObject);
            }
        }

        void ReleaseAllRuntimeSources(bool immediate = false)
        {
            foreach (LoopVoice voice in loops.Values)
                if (voice.Source != null) voice.Source.Stop();
            loops.Clear();
            for (int i = 0; i < oneShotPool.Count; i++)
                if (oneShotPool[i] != null) oneShotPool[i].Stop();
            oneShotPool.Clear();
            oneShotCursor = 0;
            oneShotUseSerial = 0;
            Array.Clear(oneShotUseOrder, 0, oneShotUseOrder.Length);
            eventSources.Clear();
            eventPlayCounts.Clear();
            playedEvents.Clear();
            for (int i = 0; i < musicSources.Length; i++)
            {
                if (musicSources[i] != null) musicSources[i].Stop();
                musicSources[i] = null;
                musicSlots[i] = null;
            }
            musicTracks.Clear();
            musicIndexById.Clear();
            selectedMusicIndex = -1;
            activeMusicSlot = -1;
            fadingMusicSlot = -1;
            activeMusicGain = 0f;
            fadingMusicGain = 0f;
            ActiveMusicTrackId = string.Empty;
            selectionChangedWhileMuted = false;
            musicAudible = false;
            initialized = false;

            if (sourceContainer != null)
            {
                sourceContainer.gameObject.SetActive(false);
                if (immediate || !Application.isPlaying) DestroyImmediate(sourceContainer.gameObject);
                else Destroy(sourceContainer.gameObject);
                sourceContainer = null;
            }
        }

        void EnsureSourceContainer()
        {
            if (sourceContainer != null) return;
            GameObject host = new GameObject("KitchenAudioSources");
            host.transform.SetParent(transform, false);
            sourceContainer = host.transform;
        }

        void EnsureOneShotPool()
        {
            while (oneShotPool.Count < OneShotSourceCount)
                oneShotPool.Add(CreateSource("OneShot_" + oneShotPool.Count, Vector3.zero, 0f));
        }

        void EnsureMusicSources()
        {
            for (int i = 0; i < musicSources.Length; i++)
            {
                if (musicSources[i] != null) continue;
                AudioSource source = CreateSource("Music_" + i, Vector3.zero, 0f);
                source.loop = false;
                source.volume = 0f;
                musicSources[i] = source;
                musicSlots[i] = new MusicRuntime();
            }
        }

        AudioSource CreateSource(string name, Vector3 position, float spatialBlend)
        {
            EnsureSourceContainer();
            GameObject go = new GameObject(name);
            go.transform.SetParent(sourceContainer, false);
            go.transform.position = position;
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = Mathf.Clamp01(spatialBlend);
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 30f;
            return source;
        }

        AudioSource TakeOneShotSource()
        {
            EnsureOneShotPool();
            int count = oneShotPool.Count;
            int start = oneShotCursor % count;
            int chosen = -1;
            for (int step = 0; step < count; step++)
            {
                int i = (start + step) % count;
                if (!oneShotPool[i].isPlaying)
                {
                    chosen = i;
                    break;
                }
            }
            if (chosen < 0)
            {
                // All four voices are occupied. Stop only the oldest one so the
                // pool stays bounded and a previous one-shot cannot follow its old
                // event into a new position.
                int oldest = 0;
                for (int i = 1; i < count; i++)
                    if (oneShotUseOrder[i] < oneShotUseOrder[oldest]) oldest = i;
                chosen = oldest;
                oneShotPool[chosen].Stop();
            }

            oneShotCursor = (chosen + 1) % count;
            oneShotUseOrder[chosen] = ++oneShotUseSerial;
            return oneShotPool[chosen];
        }

        void RebuildPlaylist(string previousSelection)
        {
            musicTracks.Clear();
            musicIndexById.Clear();
            if (config != null && config.bgm != null)
            {
                for (int i = 0; i < config.bgm.Length; i++)
                {
                    KitchenMusicDefinition row = config.bgm[i];
                    if (row == null || string.IsNullOrEmpty(row.id)) continue;
                    if (row.clip == null || row.clip.length <= 0f)
                    {
                        LogOnce("bgm-missing:" + row.id, "[KitchenAudio] BGM '" + row.id + "' has no playable clip; excluded.");
                        continue;
                    }
                    if (musicIndexById.ContainsKey(row.id))
                    {
                        LogOnce("bgm-duplicate:" + row.id, "[KitchenAudio] Duplicate BGM ID '" + row.id + "'; later entry ignored.");
                        continue;
                    }
                    musicIndexById[row.id] = musicTracks.Count;
                    musicTracks.Add(new MusicTrack(row.id, row.title, row.clip, row.order, Mathf.Clamp(row.volume, 0f, 2f)));
                }
                musicTracks.Sort((a, b) =>
                {
                    int byOrder = a.Order.CompareTo(b.Order);
                    return byOrder != 0 ? byOrder : a.Sequence.CompareTo(b.Sequence);
                });
                musicIndexById.Clear();
                for (int i = 0; i < musicTracks.Count; i++) musicIndexById[musicTracks[i].Id] = i;
            }

            selectedMusicIndex = ResolveTrackIndex(previousSelection);
            if (selectedMusicIndex < 0 && musicTracks.Count > 0) selectedMusicIndex = 0;
            selectedTrackId = selectedMusicIndex >= 0 ? musicTracks[selectedMusicIndex].Id : string.Empty;
            ActiveMusicTrackId = selectedTrackId;
            if (musicTracks.Count == 0)
            {
                selectedMusicIndex = -1;
                selectedTrackId = string.Empty;
                ActiveMusicTrackId = string.Empty;
            }
        }

        int ResolveTrackIndex(string trackId)
        {
            int index;
            return !string.IsNullOrEmpty(trackId) && musicIndexById.TryGetValue(trackId, out index) ? index : -1;
        }

        void StartSelectedTrack(bool naturalAdvance)
        {
            if (musicTracks.Count == 0)
            {
                StopMusicSources();
                return;
            }
            if (selectedMusicIndex < 0 || selectedMusicIndex >= musicTracks.Count) selectedMusicIndex = 0;

            MusicTrack track = musicTracks[selectedMusicIndex];
            selectedTrackId = track.Id;
            ActiveMusicTrackId = track.Id;

            int newSlot = activeMusicSlot == 0 ? 1 : 0;
            if (fadingMusicSlot == newSlot)
            {
                StopMusicSlot(fadingMusicSlot);
                fadingMusicSlot = -1;
            }

            if (activeMusicSlot >= 0 && musicSources[activeMusicSlot] != null && musicSources[activeMusicSlot].clip != null)
            {
                fadingMusicSlot = activeMusicSlot;
                fadingMusicGain = activeMusicGain;
                fadingTrackGain = activeTrackGain;
            }
            else
            {
                activeMusicSlot = -1;
                fadingMusicSlot = -1;
                fadingMusicGain = 0f;
            }

            AudioSource source = musicSources[newSlot];
            if (source == null) return;
            source.Stop();
            source.clip = track.Clip;
            if (musicSlots[newSlot] == null) musicSlots[newSlot] = new MusicRuntime();
            musicSlots[newSlot].TrackId = track.Id;
            source.loop = musicTracks.Count == 1;
            source.time = 0f;
            source.volume = 0f;
            bool hasOutgoing = fadingMusicSlot >= 0;
            if (!musicAudible)
            {
                // Selection is remembered, but playback starts on the next unmute.
                source.clip = null;
                activeMusicSlot = -1;
                fadingMusicSlot = -1;
                return;
            }
            source.Play();
            activeMusicSlot = newSlot;
            activeMusicGain = hasOutgoing ? 0f : 1f;
            activeTrackGain = track.Gain;
            activeStartRealtime = Time.realtimeSinceStartup;
            ApplyMusicVolumes();
        }

        void AdvanceMusic(float unscaledDelta)
        {
            if (!musicAudible) return;
            float fadeStep = musicFadeSeconds > 0.0001f ? unscaledDelta / musicFadeSeconds : 1f;

            if (activeMusicSlot >= 0)
                activeMusicGain = Mathf.MoveTowards(activeMusicGain, 1f, fadeStep);

            if (fadingMusicSlot >= 0)
            {
                fadingMusicGain = Mathf.MoveTowards(fadingMusicGain, 0f, fadeStep);
                if (fadingMusicGain <= 0.0001f)
                {
                    StopMusicSlot(fadingMusicSlot);
                    fadingMusicSlot = -1;
                }
            }
            ApplyMusicVolumes();

            if (activeMusicSlot < 0 || musicSources[activeMusicSlot] == null) return;
            AudioSource active = musicSources[activeMusicSlot];
            if (active.clip == null || active.isPlaying) return;
            if (Time.realtimeSinceStartup - activeStartRealtime < 0.05f) return;
            if (musicTracks.Count <= 1 || active.loop) return;

            selectedMusicIndex = (selectedMusicIndex + 1) % musicTracks.Count;
            StartSelectedTrack(true);
        }

        void ApplyMusicVolumes()
        {
            for (int i = 0; i < musicSources.Length; i++)
            {
                AudioSource source = musicSources[i];
                if (source == null) continue;
                if (i == activeMusicSlot) source.volume = musicVolume * activeTrackGain * activeMusicGain;
                else if (i == fadingMusicSlot) source.volume = musicVolume * fadingTrackGain * fadingMusicGain;
                else source.volume = 0f;
            }
        }

        void PauseMusicSources()
        {
            for (int i = 0; i < musicSources.Length; i++)
            {
                AudioSource source = musicSources[i];
                if (source != null && source.clip != null && source.isPlaying) source.Pause();
            }
        }

        void UnPauseMusicSources()
        {
            for (int i = 0; i < musicSources.Length; i++)
            {
                AudioSource source = musicSources[i];
                if (source != null && source.clip != null) source.UnPause();
            }
        }

        void StopMusicSources()
        {
            for (int i = 0; i < musicSources.Length; i++) StopMusicSlot(i);
            activeMusicSlot = -1;
            fadingMusicSlot = -1;
            activeMusicGain = 0f;
            fadingMusicGain = 0f;
        }

        void StopMusicSlot(int slot)
        {
            if (slot < 0 || slot >= musicSources.Length || musicSources[slot] == null) return;
            musicSources[slot].Stop();
            musicSources[slot].clip = null;
            musicSources[slot].volume = 0f;
            if (musicSlots[slot] != null) musicSlots[slot].TrackId = string.Empty;
        }

        static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "x";
            char[] chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_') chars[i] = '_';
            return new string(chars);
        }

        float SfxGain { get { return sfxEnabled ? sfxVolume : 0f; } }

        void LogOnce(string key, string message)
        {
            if (loggedDiagnostics.Add(key)) Debug.LogWarning(message);
        }

        struct LoopKey : IEquatable<LoopKey>
        {
            public readonly string SourceId;
            public readonly string InstanceId;

            public LoopKey(string sourceId, string instanceId)
            {
                SourceId = sourceId ?? string.Empty;
                InstanceId = instanceId ?? string.Empty;
            }

            public bool Equals(LoopKey other)
            {
                return string.Equals(SourceId, other.SourceId, StringComparison.Ordinal) &&
                       string.Equals(InstanceId, other.InstanceId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) { return obj is LoopKey && Equals((LoopKey)obj); }
            public override int GetHashCode()
            {
                unchecked { return (SourceId.GetHashCode() * 397) ^ InstanceId.GetHashCode(); }
            }
        }

        sealed class LoopVoice
        {
            public LoopKey Key;
            public string SfxId;
            public AudioSource Source;
            public bool Timed;
            public float Remaining;
            public bool PausedByScene;
        }

        sealed class MusicTrack
        {
            public readonly string Id;
            public readonly string Title;
            public readonly AudioClip Clip;
            public readonly int Order;
            public readonly float Gain;
            public readonly int Sequence;

            static int nextSequence;

            public MusicTrack(string id, string title, AudioClip clip, int order, float gain)
            {
                Id = id;
                Title = title;
                Clip = clip;
                Order = order;
                Gain = gain;
                Sequence = nextSequence++;
            }
        }

        sealed class MusicRuntime
        {
            public string TrackId = string.Empty;
        }
    }
}
