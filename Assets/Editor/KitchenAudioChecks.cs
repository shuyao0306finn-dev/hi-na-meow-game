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
            }
            string path = AssetDatabase.GetAssetPath(config);
            check(!string.IsNullOrEmpty(path) && File.Exists(path + ".meta"), "default config has a committed-compatible meta locator");
            lines.Add("PENDING_FORMAL_SFX " + string.Join(",", config.FindMissingSfxIds()));
            lines.Add("CONFIGURED_BGM " + (config.bgm == null ? 0 : config.bgm.Length));
        }
        var empty = ScriptableObject.CreateInstance<KitchenAudioConfig>();
        check(empty.FindSfx(null) == null && empty.FindMusic("missing") == null && empty.FindMissingSfxIds().Count == 13,
            "empty/missing configuration is safely queryable");
        UnityEngine.Object.DestroyImmediate(empty);
        try { lines.AddRange(KitchenChecks.Run()); check(true, "existing gameplay contracts remain valid"); }
        catch (Exception error) { check(false, "existing gameplay contracts: " + error); }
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
}
