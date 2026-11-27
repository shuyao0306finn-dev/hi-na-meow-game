using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// Stable identifiers for kitchen sound effects. Values are the
    /// contract between gameplay/UI code and the audio configuration asset; never
    /// rename them for a locally imported clip.
    /// </summary>
    public static class KitchenSfxIds
    {
        public const string Cut = "SFX-CUT";
        public const string Fry = "SFX-FRY";
        public const string PanSizzle = "SFX-PAN-SIZZLE";
        public const string PanState = "SFX-PAN-STATE";
        public const string PanFire = "SFX-PAN-FIRE";
        public const string Pickup = "SFX-PICKUP";
        public const string Putdown = "SFX-PUTDOWN";
        public const string CreamWhip = "SFX-CREAM-WHIP";
        public const string TabletOpen = "SFX-TABLET-OPEN";
        public const string FreezerOpen = "SFX-FREEZER-OPEN";
        public const string UiClick = "SFX-UI-CLICK";
        public const string CustomerOrder = "SFX-CUSTOMER-ORDER";
        public const string CashCollect = "SFX-CASH-COLLECT";
        public const string StartShift = "SFX-START-SHIFT";
        public const string BatterMix = "SFX-BATTER-MIX";
        public const string MailNotify = "SFX-MAIL-NOTIFY";

        public static readonly string[] All =
        {
            Cut, Fry, PanSizzle, PanState, PanFire, Pickup, Putdown,
            CreamWhip, TabletOpen, FreezerOpen, UiClick, CustomerOrder,
            CashCollect, StartShift, BatterMix, MailNotify
        };
    }

    public static class KitchenBgmIds
    {
        public const string Title = "BGM-TITLE";
        public const string Kitchen = "BGM-KITCHEN";
        public const string Hazard = "BGM-HAZARD";
        public const string DayEnd = "BGM-DAY-END";
        public const string Failure = "BGM-FAILURE";
        public const string Alternate1 = "BGM-01";
        public const string Alternate2 = "BGM-02";
    }

    [Serializable]
    public sealed class KitchenSfxDefinition
    {
        [Tooltip("Stable SFX ID, for example SFX-CUT. Do not edit for localisation or clip replacement.")]
        public string id;

        [Tooltip("Leave empty until the formal clip is delivered. Empty clips are skipped safely.")]
        public AudioClip clip;

        [Range(0f, 2f)]
        [Tooltip("Per-effect gain applied on top of the source volume.")]
        public float volume = 1f;

        [Range(0f, 1f)]
        [Tooltip("0 = 2D UI/global sound, 1 = fully positional 3D work-station sound.")]
        public float spatialBlend = 1f;

        [Tooltip("Intended for clips used by StartLoop. Continuous playback is always looped by the manager.")]
        public bool loop;

        [TextArea(1, 3)]
        public string notes;
    }

    [Serializable]
    public sealed class KitchenMusicDefinition
    {
        [Tooltip("Stable track ID persisted by the settings layer. Never use the file name as the ID.")]
        public string id;

        public string title;

        [Tooltip("Leave empty until a formal track is delivered. Missing tracks are excluded from playback.")]
        public AudioClip clip;

        [Tooltip("Ascending playlist order. Equal orders keep their configuration-array order.")]
        public int order;

        [Range(0f, 2f)]
        [Tooltip("Per-track gain, preserving loudness balance between delivered tracks.")]
        public float volume = 1f;

        [TextArea(1, 3)]
        public string notes;
    }

    /// <summary>
    /// One editable source of truth for all kitchen SFX and BGM clips. The runtime
    /// default is Resources/Audio/KitchenAudioConfig.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "KitchenAudioConfig", menuName = "Meow Kitchen/Audio/Kitchen Audio Config")]
    public sealed class KitchenAudioConfig : ScriptableObject
    {
        public const string DefaultResourcePath = "Audio/KitchenAudioConfig";

        public KitchenSfxDefinition[] sfx = Array.Empty<KitchenSfxDefinition>();

        [Tooltip("Tutorial body typewriter click. This stays separate from the stable gameplay/UI SFX IDs.")]
        public AudioClip typingClip;

        [Range(0f, 2f)]
        [Tooltip("Typewriter click gain, applied on top of the shared SFX volume.")]
        public float typingVolume = .6f;

        public KitchenMusicDefinition[] bgm = Array.Empty<KitchenMusicDefinition>();

        public KitchenSfxDefinition FindSfx(string sfxId)
        {
            if (string.IsNullOrEmpty(sfxId) || sfx == null) return null;
            for (int i = 0; i < sfx.Length; i++)
            {
                KitchenSfxDefinition row = sfx[i];
                if (row != null && string.Equals(row.id, sfxId, StringComparison.Ordinal)) return row;
            }
            return null;
        }

        public KitchenMusicDefinition FindMusic(string trackId)
        {
            if (string.IsNullOrEmpty(trackId) || bgm == null) return null;
            for (int i = 0; i < bgm.Length; i++)
            {
                KitchenMusicDefinition row = bgm[i];
                if (row != null && string.Equals(row.id, trackId, StringComparison.Ordinal)) return row;
            }
            return null;
        }

        public List<string> FindMissingSfxIds()
        {
            var missing = new List<string>();
            for (int i = 0; i < KitchenSfxIds.All.Length; i++)
            {
                KitchenSfxDefinition row = FindSfx(KitchenSfxIds.All[i]);
                if (row == null || row.clip == null) missing.Add(KitchenSfxIds.All[i]);
            }
            return missing;
        }

        public static KitchenAudioConfig LoadDefault()
        {
            return Resources.Load<KitchenAudioConfig>(DefaultResourcePath);
        }
    }
}
