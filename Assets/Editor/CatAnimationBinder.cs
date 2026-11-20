using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CatAnimationBinder
{
    const string PrefabPath = "Assets/Resources/Cat/SceneCat.prefab";
    const string OutputDir = "Assets/Resources/Cat/Animations";
    static readonly (string source, string state, bool loop)[] Clips = {
        ("待机", "Idle", true),
        ("慢慢走", "SlowWalk", true),
        ("走路", "Walk", true),
        ("跑起来", "Run", true),
        ("拿小料放小料", "Use", false)
    };

    static CatAnimationBinder()
    {
        EditorApplication.delayCall += BuildIfNeeded;
    }

    static void BuildIfNeeded()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying)
        {
            EditorApplication.delayCall += BuildIfNeeded;
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return;
        Transform cat = prefab.transform.Find("Cat model and cloth colliders");
        var slowClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputDir + "/SlowWalk.anim");
        bool rootMotionRemains = slowClip == null || AnimationUtility.GetCurveBindings(slowClip)
            .Any(b => b.path == "metarig");
        if (cat != null && cat.GetComponent<Animation>() != null && !rootMotionRemains) return;
        Build();
    }

    [MenuItem("Meow Kitchen/Bind cat animations")]
    public static void Build()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new InvalidOperationException("Missing cat prefab: " + PrefabPath);
        var sourceClips = new List<(string state, bool loop, AnimationClip source)>();
        foreach (var entry in Clips)
        {
            string path = "Assets/export/动作行止-饼干/" + entry.source + ".fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__") && AnimationUtility.GetCurveBindings(c).Length > 0)
                .OrderByDescending(c => AnimationUtility.GetCurveBindings(c).Length).FirstOrDefault();
            if (clip == null) throw new InvalidOperationException("No animated clip in " + path);
            sourceClips.Add((entry.state, entry.loop, clip));
        }

        GameObject instance = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform cat = instance.transform.Find("Cat model and cloth colliders");
            if (cat == null) throw new InvalidOperationException("Cat rig root missing from prefab");
            var mapped = new Dictionary<string, AnimationClip>();
            Directory.CreateDirectory(OutputDir);
            foreach (var entry in sourceClips)
            {
                string targetPath = OutputDir + "/" + entry.state + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(targetPath);
                if (clip != null)
                {
                    foreach (EditorCurveBinding oldBinding in AnimationUtility.GetCurveBindings(clip))
                        AnimationUtility.SetEditorCurve(clip, oldBinding, null);
                    clip.legacy = true;
                    clip.wrapMode = entry.loop ? WrapMode.Loop : WrapMode.Once;
                }
                else
                {
                    clip = new AnimationClip { name = entry.state, legacy = true,
                        frameRate = entry.source.frameRate,
                        wrapMode = entry.loop ? WrapMode.Loop : WrapMode.Once };
                }
                {
                    int matched = 0, unmatched = 0;
                    var missingPaths = new List<string>();
                    foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(entry.source))
                    {
                        // Keep the gameplay model root fixed; only animate the imported rig below it.
                        if (string.IsNullOrEmpty(binding.path)) continue;
                        string path = binding.path;
                        int rigIndex = path.IndexOf("metarig", StringComparison.Ordinal);
                        if (rigIndex >= 0) path = path.Substring(rigIndex);
                        if (path == "metarig") continue; // keep the imported model root in place
                        if (cat.Find(path) == null)
                        {
                            // Unity can strip the FBX armature root from clip paths. Match the same named bone in the scene rig.
                            string boneName = path.Substring(path.LastIndexOf('/') + 1);
                            Transform bone = cat.GetComponentsInChildren<Transform>(true)
                                .FirstOrDefault(t => t.name == boneName);
                            if (bone != null) path = AnimationUtility.CalculateTransformPath(bone, cat);
                        }
                        if (cat.Find(path) == null) { unmatched++; if (missingPaths.Count < 6) missingPaths.Add(binding.path); continue; }
                        AnimationCurve curve = AnimationUtility.GetEditorCurve(entry.source, binding);
                        EditorCurveBinding targetBinding = binding;
                        targetBinding.path = path;
                        AnimationUtility.SetEditorCurve(clip, targetBinding, curve);
                        matched++;
                    }
                    if (matched == 0 || unmatched > matched)
                        throw new InvalidOperationException(entry.state + " rig mismatch: matched=" + matched + " unmatched=" + unmatched + " paths=" + string.Join("|", missingPaths));
                    if (AssetDatabase.LoadAssetAtPath<AnimationClip>(targetPath) == null) AssetDatabase.CreateAsset(clip, targetPath);
                    else EditorUtility.SetDirty(clip);
                    Debug.Log("CAT_ANIM_BIND " + entry.state + " curves=" + matched + " skipped=" + unmatched);
                }
                mapped.Add(entry.state, clip);
            }
            Animation animation = cat.GetComponent<Animation>();
            if (animation == null) animation = cat.gameObject.AddComponent<Animation>();
            foreach (var entry in Clips)
            {
                if (animation.GetClip(entry.state) != null) animation.RemoveClip(entry.state);
                animation.AddClip(mapped[entry.state], entry.state);
            }
            animation.clip = mapped["Idle"];
            animation.playAutomatically = true;
            animation.cullingType = AnimationCullingType.AlwaysAnimate;
            if (!PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath))
                throw new InvalidOperationException("Failed to save " + PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("CAT_ANIM_BIND_DONE prefab=" + PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(instance); }
    }
}