#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

// Editor-only helper. Never runs automatically on import or in the player.
public static class OuouAudioHandoffBinder
{
    const string ConfigPath = "Assets/Resources/Audio/KitchenAudioConfig.asset";
    const string AudioPath = "Assets/Audio/SFX/";
    static readonly string[] Ids = {
        "SFX-CUT", "SFX-FRY", "SFX-PAN-SIZZLE", "SFX-PAN-STATE",
        "SFX-PAN-FIRE", "SFX-PICKUP", "SFX-PUTDOWN", "SFX-CREAM-WHIP",
        "SFX-TABLET-OPEN", "SFX-FREEZER-OPEN", "SFX-UI-CLICK",
        "SFX-CUSTOMER-ORDER", "SFX-CASH-COLLECT"
    };
    static readonly float[] Gains = { .72f,.65f,.6f,.7f,.7f,.72f,.68f,.7f,.68f,.65f,.65f,.72f,.72f };

    [MenuItem("Tools/Meow Kitchen/Audio/Ouou Handoff/Bind Missing Clips Only")]
    public static void BindMissing() { Bind(false); }

    [MenuItem("Tools/Meow Kitchen/Audio/Ouou Handoff/Replace Cream And Order Placeholders")]
    public static void ReplacePlaceholders()
    {
        if (EditorUtility.DisplayDialog("Replace two placeholder clips",
            "Replace SFX-CREAM-WHIP and SFX-CUSTOMER-ORDER with the delivered files? " +
            "Other bound clips and all BGM remain unchanged.", "Replace", "Cancel")) Bind(true);
    }

    [MenuItem("Tools/Meow Kitchen/Audio/Ouou Handoff/Report Binding Status")]
    public static void Report()
    {
        var config=AssetDatabase.LoadAssetAtPath<KitchenAudioConfig>(ConfigPath);
        if (config==null) { Debug.LogError("[OuouAudio] Missing config: "+ConfigPath); return; }
        var report=new StringBuilder();
        foreach(var id in Ids)
        {
            var row=config.FindSfx(id);
            report.AppendLine(id+": "+(row==null || row.clip==null ? "UNBOUND" : AssetDatabase.GetAssetPath(row.clip)));
        }
        report.AppendLine("SFX-TYPING: "+(config.typingClip==null ? "UNBOUND" : AssetDatabase.GetAssetPath(config.typingClip)));
        Debug.Log("[OuouAudio] Binding status (not runtime verification):\n"+report);
    }

    static void Bind(bool replaceTwo)
    {
        ConfigureImports();
        var config=AssetDatabase.LoadAssetAtPath<KitchenAudioConfig>(ConfigPath);
        if(config==null)
        {
            Debug.LogError("[OuouAudio] Existing config not found. Create it with the project's own builder first: "+ConfigPath);
            return;
        }
        // Reject duplicate IDs before modifying an ambiguous configuration.
        var rows=new List<KitchenSfxDefinition>(config.sfx ?? Array.Empty<KitchenSfxDefinition>());
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in rows)
            if(row!=null && !string.IsNullOrEmpty(row.id) && !seen.Add(row.id))
            { Debug.LogError("[OuouAudio] Duplicate ID; no changes made: "+row.id); return; }
        Undo.RecordObject(config,"Bind Ouou audio handoff");
        int changed=0;
        for(int i=0;i<Ids.Length;i++)
        {
            string id=Ids[i];
            bool target= !replaceTwo || id=="SFX-CREAM-WHIP" || id=="SFX-CUSTOMER-ORDER";
            if(!target) continue;
            var row=rows.Find(r=>r!=null && string.Equals(r.id,id,StringComparison.Ordinal));
            if(row!=null && row.clip!=null && !replaceTwo) continue;
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath+id+".wav");
            if(clip==null) { Debug.LogWarning("[OuouAudio] File not found; skipped: "+AudioPath+id+".wav"); continue; }
            if(row==null) { row=new KitchenSfxDefinition { id=id }; rows.Add(row); }
            row.clip=clip;
            row.volume=Gains[i];
            row.spatialBlend=(id=="SFX-TABLET-OPEN" || id=="SFX-FREEZER-OPEN" || id=="SFX-UI-CLICK") ? 0f : 1f;
            row.loop=id=="SFX-CUT" || id=="SFX-FRY" || id=="SFX-PAN-SIZZLE" || id=="SFX-PAN-FIRE" || id=="SFX-CREAM-WHIP";
            changed++;
        }
        if(config.typingClip==null)
        {
            var typing=AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath+"SFX-TYPING.wav");
            if(typing!=null)
            {
                config.typingClip=typing;
                config.typingVolume=.6f;
                changed++;
            }
        }
        if(changed>0)
        {
            config.sfx=rows.ToArray();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }
        Selection.activeObject=config;
        Debug.Log("[OuouAudio] Changed "+changed+" rows. Existing BGM, unrelated rows and meta GUIDs preserved. Typing and optional state variants require event wiring.");
        Report();
    }

    static void ConfigureImports()
    {
        string[] guids=AssetDatabase.FindAssets("t:AudioClip",new[]{AudioPath});
        for(int i=0;i<guids.Length;i++)
        {
            string path=AssetDatabase.GUIDToAssetPath(guids[i]);
            var importer=AssetImporter.GetAtPath(path) as AudioImporter;
            if(importer==null) continue;
            var settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            settings.quality=1f;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData=true;
            importer.defaultSampleSettings=settings;
            importer.forceToMono=true;
            importer.loadInBackground=false;
            var serialized=new SerializedObject(importer);
            var normalize=serialized.FindProperty("normalize") ?? serialized.FindProperty("m_Normalize");
            if(normalize!=null)
            {
                normalize.boolValue=false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            importer.SaveAndReimport();
        }
    }
}
#endif
