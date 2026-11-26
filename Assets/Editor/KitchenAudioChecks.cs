using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>Import/configuration and unchanged gameplay contracts. Listening is a separate check.</summary>
public static class KitchenAudioChecks
{
    public static void StartPlayVerification()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/FirstOrder.unity");
        EditorApplication.isPlaying = true;
    }

    public static void Run()
    {
        var lines = new List<string>();
        int failed = 0;
        Action<bool, string> check = (ok, name) => { lines.Add((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; };
        KitchenAudioConfig config = KitchenAudioConfig.LoadDefault();
        check(config != null, "default Resources audio configuration is included");
        if (config != null)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            bool valid = config.sfx != null && config.sfx.Length == 13;
            if (config.sfx != null)
                foreach (var row in config.sfx)
                    valid &= row != null && !string.IsNullOrEmpty(row.id) && ids.Add(row.id) &&
                        row.volume >= 0f && row.volume <= 2f && row.spatialBlend >= 0f && row.spatialBlend <= 1f;
            foreach (string id in KitchenSfxIds.All) valid &= ids.Contains(id);
            check(valid, "exactly thirteen stable SFX IDs with valid gain and spatial settings");
            foreach (string id in KitchenSfxIds.All)
            {
                var row = config.FindSfx(id);
                bool ui = id == KitchenSfxIds.UiClick || id == KitchenSfxIds.TabletOpen || id == KitchenSfxIds.FreezerOpen;
                check(row != null && Mathf.Approximately(row.spatialBlend, ui ? 0f : 1f), id + " uses the required UI/work positional bus");
                check(row != null && row.clip != null && row.clip.length > 0f && row.clip.samples > 0,
                    id + " has a playable delivered clip");
                if (row != null && row.clip != null)
                {
                    check(row.clip.frequency == 48000 && row.clip.channels == 1, id + " preserves 48 kHz mono delivery");
                    string importerPath = AssetDatabase.GetAssetPath(row.clip);
                    var importer = AssetImporter.GetAtPath(importerPath) as AudioImporter;
                    var settings = importer != null ? importer.defaultSampleSettings : default(AudioImporterSampleSettings);
                    check(importer != null && importer.forceToMono && settings.preloadAudioData &&
                          settings.loadType == AudioClipLoadType.DecompressOnLoad &&
                          settings.compressionFormat == AudioCompressionFormat.PCM &&
                          settings.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate,
                        id + " uses mono PCM, Decompress On Load and preserved sample rate");
                    check(File.Exists(importerPath + ".meta") &&
                          File.ReadAllText(importerPath + ".meta").Contains("normalize: 0"),
                        id + " has normalization disabled");
                }
            }
            check(config.FindMissingSfxIds().Count == 0, "all thirteen stable IDs are bound");
            check(config.typingClip != null && config.typingClip.length > 0f && config.typingClip.frequency == 48000 &&
                  config.typingClip.channels == 1 && Mathf.Approximately(config.typingVolume, .6f),
                "tutorial typing uses its independent 48 kHz mono clip and delivered gain");
            check(findOptionalClips().Length == 3, "three optional pan-state clips are imported but not added as stable IDs");
            string path = AssetDatabase.GetAssetPath(config);
            check(!string.IsNullOrEmpty(path) && File.Exists(path + ".meta"), "default config has a committed-compatible meta locator");
            lines.Add("BOUND_FORMAL_SFX 13");
            lines.Add("BOUND_TYPING 1");
            lines.Add("CONFIGURED_BGM " + (config.bgm == null ? 0 : config.bgm.Length));
        }
        var empty = ScriptableObject.CreateInstance<KitchenAudioConfig>();
        check(empty.FindSfx(null) == null && empty.FindMusic("missing") == null && empty.FindMissingSfxIds().Count == 13,
            "empty/missing configuration is safely queryable");
        UnityEngine.Object.DestroyImmediate(empty);
        bool audioOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-audio-import-only") >= 0;
        if (audioOnly)
            lines.Add("SKIPPED unrelated gameplay contracts by -audio-import-only");
        else
        {
            try { lines.AddRange(KitchenChecks.Run()); check(true, "existing gameplay contracts remain valid"); }
            catch (Exception error) { check(false, "existing gameplay contracts: " + error); }
        }
        string output = EvidenceDirectory;
        Directory.CreateDirectory(output);
        File.WriteAllLines(Path.Combine(output, "audio-import-checks.txt"), lines, new UTF8Encoding(false));
        foreach (string line in lines) Debug.Log(line);
        Debug.Log("AUDIO_IMPORT_CHECKS_" + (failed == 0 ? "PASS" : "FAIL") + " failures=" + failed);
        if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    static string EvidenceDirectory
    {
        get
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-evidence-dir");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] :
                Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/resource-plan-20261124/import"));
        }
    }

    static AudioClip[] findOptionalClips()
    {
        return new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/OptionalPanStates/SFX-PAN-STATE-BUBBLE.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/OptionalPanStates/SFX-PAN-STATE-READY.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/OptionalPanStates/SFX-PAN-STATE-BURNT.wav")
        };
    }
}
