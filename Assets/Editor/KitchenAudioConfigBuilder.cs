using System;
using System.Collections.Generic;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Idempotent authoring entry for the one audio configuration asset. It only
/// creates missing folders/rows; it never invents clips, BGM entries, or overwrites
/// clips that have already been bound by the owner.
/// </summary>
public static class KitchenAudioConfigBuilder
{
    public const string ConfigFolder = "Assets/Resources/Audio";
    public const string ConfigPath = ConfigFolder + "/KitchenAudioConfig.asset";

    [MenuItem("Tools/Meow Kitchen/Audio/Create Or Update Empty Config")]
    public static void CreateOrUpdateMenu()
    {
        KitchenAudioConfig config = CreateOrUpdate();
        string report = Inspect(config);
        Debug.Log("[KitchenAudio] " + ConfigPath + "\n" + report);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Kitchen Audio Config", report, "OK");
    }

    [MenuItem("Tools/Meow Kitchen/Audio/Validate Audio Config")]
    public static void ValidateMenu()
    {
        KitchenAudioConfig config = AssetDatabase.LoadAssetAtPath<KitchenAudioConfig>(ConfigPath);
        string report = config == null ? "Missing " + ConfigPath + "; run Create Or Update Empty Config first." : Inspect(config);
        if (config == null) Debug.LogError("[KitchenAudio] " + report);
        else Debug.Log("[KitchenAudio] " + report);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Kitchen Audio Config", report, "OK");
    }

    /// <summary>Safe for batch mode: creates the asset and all stable SFX rows if needed.</summary>
    public static KitchenAudioConfig CreateOrUpdate()
    {
        EnsureFolder("Assets/Resources", "Audio");
        KitchenAudioConfig config = AssetDatabase.LoadAssetAtPath<KitchenAudioConfig>(ConfigPath);
        bool created = false;
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<KitchenAudioConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            created = true;
        }

        var rows = new List<KitchenSfxDefinition>();
        if (config.sfx != null) rows.AddRange(config.sfx);
        bool changed = created;
        for (int i = 0; i < KitchenSfxIds.All.Length; i++)
        {
            string id = KitchenSfxIds.All[i];
            if (Find(rows, id) == null)
            {
                rows.Add(NewRow(id));
                changed = true;
            }
        }
        if (changed || config.sfx == null || config.sfx.Length != rows.Count)
        {
            config.sfx = rows.ToArray();
            EditorUtility.SetDirty(config);
        }
        if (config.bgm == null)
        {
            config.bgm = Array.Empty<KitchenMusicDefinition>();
            EditorUtility.SetDirty(config);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(ConfigPath, ImportAssetOptions.ForceUpdate);
        Selection.activeObject = config;
        return config;
    }

    public static string Inspect(KitchenAudioConfig config)
    {
        var text = new StringBuilder();
        if (config == null)
        {
            text.AppendLine("CONFIG MISSING");
            return text.ToString();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int duplicates = 0;
        int unknown = 0;
        if (config.sfx != null)
        {
            for (int i = 0; i < config.sfx.Length; i++)
            {
                KitchenSfxDefinition row = config.sfx[i];
                if (row == null || string.IsNullOrEmpty(row.id)) continue;
                if (!seen.Add(row.id)) duplicates++;
                if (Array.IndexOf(KitchenSfxIds.All, row.id) < 0) unknown++;
            }
        }

        List<string> missing = config.FindMissingSfxIds();
        int missingBgm = 0;
        var bgmIds = new HashSet<string>(StringComparer.Ordinal);
        int duplicateBgm = 0;
        if (config.bgm != null)
        {
            for (int i = 0; i < config.bgm.Length; i++)
            {
                KitchenMusicDefinition row = config.bgm[i];
                if (row == null || string.IsNullOrEmpty(row.id)) { missingBgm++; continue; }
                if (row.clip == null) missingBgm++;
                if (!bgmIds.Add(row.id)) duplicateBgm++;
            }
        }

        text.AppendLine("Config: " + AssetDatabase.GetAssetPath(config));
        text.AppendLine("SFX rows: " + (config.sfx == null ? 0 : config.sfx.Length) + "/" + KitchenSfxIds.All.Length + "; missing clips: " + missing.Count);
        if (missing.Count > 0) text.AppendLine("  Unbound: " + string.Join(", ", missing.ToArray()));
        text.AppendLine("Duplicate SFX IDs: " + duplicates + "; unknown SFX IDs: " + unknown);
        text.AppendLine("BGM rows: " + (config.bgm == null ? 0 : config.bgm.Length) + "; unplayable rows: " + missingBgm + "; duplicate BGM IDs: " + duplicateBgm);
        text.AppendLine(missing.Count == 0 ? "All SFX clips are bound." : "SAFE SILENT MODE: unbound SFX are skipped and do not block gameplay.");
        text.AppendLine((config.bgm == null || config.bgm.Length == 0) ? "SAFE SILENT MODE: BGM list is empty." : "BGM uses configuration order and stable IDs.");
        return text.ToString().TrimEnd();
    }

    static KitchenSfxDefinition NewRow(string id)
    {
        bool continuous = id == KitchenSfxIds.Cut || id == KitchenSfxIds.Fry ||
                          id == KitchenSfxIds.PanSizzle || id == KitchenSfxIds.PanFire ||
                          id == KitchenSfxIds.CreamWhip || id == KitchenSfxIds.BatterMix;
        bool ui = id == KitchenSfxIds.TabletOpen || id == KitchenSfxIds.FreezerOpen ||
                  id == KitchenSfxIds.UiClick || id == KitchenSfxIds.StartShift ||
                  id == KitchenSfxIds.MailNotify;
        return new KitchenSfxDefinition
        {
            id = id,
            clip = null,
            volume = 1f,
            spatialBlend = ui ? 0f : 1f,
            loop = continuous,
            notes = continuous ? "Continuous state; duration follows gameplay, never clip length." : "One-shot success event."
        };
    }

    static KitchenSfxDefinition Find(List<KitchenSfxDefinition> rows, string id)
    {
        for (int i = 0; i < rows.Count; i++)
            if (rows[i] != null && string.Equals(rows[i].id, id, StringComparison.Ordinal)) return rows[i];
        return null;
    }

    static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (AssetDatabase.IsValidFolder(path)) return;
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder("Assets", parent.Substring(7));
        AssetDatabase.CreateFolder(parent, child);
    }
}
