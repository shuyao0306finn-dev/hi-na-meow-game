using System;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// Gameplay-to-audio integration. Audio only consumes gameplay facts; it never
    /// writes model state or changes the confirmed two-second processing and
    /// eight-second baking rules.
    /// </summary>
    public partial class KitchenGame
    {
        public KitchenAudioManager AudioManager { get; private set; }

        KitchenAudioGameplayObserver gameplayAudio;
        bool gameplayAudioInitialized;
        string audioWorkSfx;
        string audioWorkSource;
        Item audioWorkItem;
        Vector3 audioWorkPosition;

        void InitializeAudio()
        {
            if (gameplayAudioInitialized) return;
            gameplayAudioInitialized = true;

            AudioManager = GetComponent<KitchenAudioManager>();
            if (AudioManager == null) AudioManager = gameObject.AddComponent<KitchenAudioManager>();
            AudioManager.Initialize(KitchenAudioConfig.LoadDefault());

            KitchenMusicController musicInput = GetComponent<KitchenMusicController>();
            if (musicInput == null) musicInput = gameObject.AddComponent<KitchenMusicController>();
            musicInput.Initialize(this, AudioManager);

            gameplayAudio = new KitchenAudioGameplayObserver();
            RoundResetCompleted += HandleAudioRoundReset;
            AudioManager.SetScenePaused(Paused);
            ObserveAudioNow();
        }

        /// <summary>
        /// Samples the current real model facts immediately. UI actions can call this
        /// after a successful operation to get deterministic pickup/putdown handling.
        /// Returns true when this sample handled a gameplay sound event, including a
        /// scene whose formal clip is still unbound.
        /// </summary>
        public bool ObserveAudioNow()
        {
            if (!gameplayAudioInitialized || gameplayAudio == null || AudioManager == null || model == null)
                return false;

            bool handled = gameplayAudio.Observe(this, AudioManager, true);
            for (int i = 0; i < KitchenModel.BakingSpots.Length; i++)
                lastPanStage[i] = model.PanPhase(KitchenModel.BakingSpots[i]);
            return handled;
        }

        /// <summary>
        /// Continuous-work probe used after a real model Work/WorkMix call. Pass
        /// workHeld=false on release or target loss, and completed=true when the model
        /// reports that operation finished. It does not call the model itself.
        /// </summary>
        public bool ObserveAudioWork(Spot spot, bool workHeld, bool completed = false)
        {
            if (AudioManager == null || model == null) return false;
            if (!workHeld || completed)
            {
                StopAudioWork("released-or-complete");
                return false;
            }

            Item item = null;
            if (spot == Spot.Board || spot == Spot.Stove || spot == Spot.Stove2 || spot == Spot.Mixing)
                item = model.At(spot);
            if (item == null || item.progress <= 0f || !model.CanHold(spot))
            {
                StopAudioWork("invalid-or-complete");
                return false;
            }

            string sfxId = null;
            if (spot == Spot.Board) sfxId = KitchenSfxIds.Cut;
            else if (spot == Spot.Stove || spot == Spot.Stove2) sfxId = KitchenSfxIds.Fry;
            else if (spot == Spot.Mixing)
            {
                if (item.kind == Kind.CreamBottle) sfxId = KitchenSfxIds.CreamWhip;
                else if (item.kind == Kind.WetBowl) sfxId = KitchenSfxIds.BatterMix;
            }
            if (string.IsNullOrEmpty(sfxId))
            {
                StopAudioWork("no-continuous-work-sound");
                return false;
            }

            audioWorkSfx = sfxId;
            audioWorkSource = AudioWorkSource(spot);
            audioWorkItem = item;
            audioWorkPosition = AudioPositionFor(spot);
            CommitAudioWorkFrame();
            return true;
        }

        internal void RebaselineAudioScene()
        {
            if (!gameplayAudioInitialized || gameplayAudio == null || AudioManager == null || model == null) return;
            // Startup/rebuild may already contain a live pan or an automated smoke mode.
            // Restore continuous state without replaying historical one-shot events.
            gameplayAudio.Observe(this, AudioManager, false);
        }

        void ObserveAudioFrame()
        {
            if (AudioManager == null) return;
            AudioManager.SetScenePaused(Paused);
            ObserveAudioNow();
        }

        void ResetAudioWorkFrame()
        {
            audioWorkSfx = null;
            audioWorkSource = null;
            audioWorkItem = null;
            audioWorkPosition = default(Vector3);
        }

        void ObserveActualWork(Spot spot, Item item, Kind kindBefore, bool completed)
        {
            string sfxId = null;
            if (spot == Spot.Board) sfxId = KitchenSfxIds.Cut;
            else if (spot == Spot.Stove || spot == Spot.Stove2) sfxId = KitchenSfxIds.Fry;
            else if (spot == Spot.Mixing)
            {
                if (kindBefore == Kind.CreamBottle) sfxId = KitchenSfxIds.CreamWhip;
                else if (kindBefore == Kind.WetBowl) sfxId = KitchenSfxIds.BatterMix;
            }

            if (string.IsNullOrEmpty(sfxId) || item == null) return;
            if (completed) return;
            audioWorkSfx = sfxId;
            audioWorkSource = AudioWorkSource(spot);
            audioWorkItem = item;
            audioWorkPosition = AudioPositionFor(spot);
        }

        void ObserveActualMixWork(Item item, Kind kindBefore, bool completed)
        {
            string sfxId = kindBefore == Kind.CreamBottle ? KitchenSfxIds.CreamWhip :
                kindBefore == Kind.WetBowl ? KitchenSfxIds.BatterMix : null;
            if (string.IsNullOrEmpty(sfxId) || item == null || completed) return;
            audioWorkSfx = sfxId;
            audioWorkSource = "audio-work:mixing-item";
            audioWorkItem = item;
            audioWorkPosition = floorFocus!=null ? floorFocus.transform.position + Vector3.up * .3f : AudioPositionFor(Spot.Mixing);
        }

        public bool ObserveAudioWork(Item item, bool workHeld, bool completed = false)
        {
            if (AudioManager == null || model == null || item == null) return false;
            if (!workHeld || completed || item.progress <= 0f || item.kind != Kind.CreamBottle)
            {
                StopAudioWork("released-or-complete");
                return false;
            }
            audioWorkSfx = KitchenSfxIds.CreamWhip;
            audioWorkSource = "audio-work:mixing-item";
            audioWorkItem = item;
            audioWorkPosition = AudioPositionForItem(item);
            CommitAudioWorkFrame();
            return true;
        }

        void CommitAudioWorkFrame()
        {
            if (AudioManager == null) return;
            if (string.IsNullOrEmpty(audioWorkSfx) || audioWorkSource == null || audioWorkItem == null ||
                audioWorkItem.progress <= 0f)
            {
                StopAudioWork("work-ended");
                return;
            }

            float remaining = Mathf.Max(0.01f, model.ProcessingDuration(audioWorkItem) - audioWorkItem.progress);
            gameplayAudio.StartOrUpdateWork(AudioManager, audioWorkSfx, audioWorkSource,
                "work:" + gameplayAudio.InstanceId(audioWorkItem), audioWorkPosition, remaining);
        }

        void StopAudioWork(string reason)
        {
            audioWorkSfx = null;
            audioWorkSource = null;
            audioWorkItem = null;
            audioWorkPosition = default(Vector3);
            if (gameplayAudio != null) gameplayAudio.StopWork(AudioManager, reason);
        }

        static string AudioWorkSource(Spot spot)
        {
            if (spot == Spot.Board) return "audio-work:board";
            if (spot == Spot.Stove) return "audio-work:stove-1";
            if (spot == Spot.Stove2) return "audio-work:stove-2";
            if (spot == Spot.Mixing) return "audio-work:mixing";
            return "audio-work:other";
        }

        void HandleAudioRoundReset(RoundResetFacts facts)
        {
            ResetAudioScene("round:" + facts.roundId);
        }

        void ResetAudioScene(string reason)
        {
            if (AudioManager == null || gameplayAudio == null) return;
            gameplayAudio.StopWork(AudioManager, reason);
            gameplayAudio.Reset(AudioManager, CurrentAudioRunId());
            AudioManager.SetScenePaused(Paused);
            ObserveAudioNow();
        }

        string CurrentAudioRunId()
        {
            if (model == null) return string.Empty;
            if (model.reviews != null && !string.IsNullOrEmpty(model.reviews.RoundId)) return model.reviews.RoundId;
            if (model.commerce != null && !string.IsNullOrEmpty(model.commerce.RoundId)) return model.commerce.RoundId;
            return string.Empty;
        }

        internal Vector3 AudioPositionForItem(Item item)
        {
            if (item != null)
            {
                for (int i = 0; i < floorItems.Count; i++)
                {
                    FloorTarget target = floorItems[i];
                    if (target != null && ReferenceEquals(target.item, item))
                        return target.transform.position + Vector3.up * .3f;
                }
                if (world != null)
                {
                    foreach (var pair in world.placedVisuals)
                        if (pair.Value != null && model != null && ReferenceEquals(model.At(pair.Key), item))
                            return AudioPositionFor(pair.Key);
                }
            }
            return AudioFallbackPosition();
        }

        internal Vector3 AudioPositionFor(Spot spot)
        {
            StationTarget station;
            if (world != null && world.stations.TryGetValue(spot, out station) && station != null)
                return station.position + Vector3.up * 1.0f;
            return AudioFallbackPosition();
        }

        internal Vector3 AudioFallbackPosition()
        {
            if (world != null && world.cat != null) return world.cat.position + Vector3.up * 1.0f;
            return transform.position;
        }

        void DisposeAudio()
        {
            if (!gameplayAudioInitialized) return;
            gameplayAudioInitialized = false;
            RoundResetCompleted -= HandleAudioRoundReset;
            if (gameplayAudio != null) gameplayAudio.StopWork(AudioManager, "destroy");
            if (AudioManager != null)
            {
                AudioManager.ClearSceneSounds(CurrentAudioRunId());
                AudioManager.SetScenePaused(true);
            }
            gameplayAudio = null;
        }
    }
}
