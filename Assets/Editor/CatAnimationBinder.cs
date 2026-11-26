using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CatAnimationBinder
{
    const string SourceDir = "Assets/Art/Biscuit/Optimized";
    const string OutputDir = "Assets/Resources/Cat/Animations";
    const string ModelPath = "Assets/Resources/Cat/BiscuitCat.prefab";
    const string SceneCatPath = "Assets/Resources/Cat/SceneCat.prefab";
    static readonly (string source, string state, bool loop)[] Clips = {
        ("闲置待机", "Idle", true),
        ("开始走", "WalkStart", false),
        ("走", "Walk", true),
        ("慢跑", "Run", true),
        ("端东西跑步", "CarryRun", true),
        ("转头拿取高度放下", "Use", false),
        ("剁菜", "Chop", true),
        ("加料", "AddFilling", false),
        ("转锅", "TurnPan", true),
        ("烹饪时转头", "CookingLook", true),
        ("思考待机", "Think", false),
        ("快乐跳舞", "Celebrate", false)
    };

    [MenuItem("Meow Kitchen/Bind cat animations")]
    public static void Build()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceDir + "/饼干骨.fbx");
        if (!source) throw new InvalidOperationException("Missing the optimized Biscuit rig.");
        var root = new GameObject("BiscuitCat");
        try
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            rig.name = "Biscuit rig";
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !rig.transform.Find("metarig"))
                throw new InvalidOperationException("The optimized model is missing its skinned rig.");
            skin.updateWhenOffscreen = true;
            // Keep the delivered texture assignments when Unity locates the linked images in this project.
            foreach (var material in skin.sharedMaterials)
                if (!material || !material.mainTexture)
                    throw new InvalidOperationException("The Biscuit material is missing its linked texture: " + material?.name);

            var motion = rig.AddComponent<Animation>();
            motion.cullingType = AnimationCullingType.AlwaysAnimate;
            foreach (var entry in Clips)
            {
                AnimationClip clip = Bake(rig.transform, entry.source, entry.state, entry.loop);
                motion.AddClip(clip, entry.state);
                if (entry.state == "Idle") motion.clip = clip;
            }
            motion.playAutomatically = true;
            // Fit the standing animation, since the FBX bind pose is offset from the floor.
            motion.clip.SampleAnimation(rig, 0f);
            Bounds before = StandingBounds(skin);
            float scale = 1.8f / before.size.y;
            rig.transform.localScale *= scale;
            rig.transform.localPosition -= new Vector3(before.center.x, before.min.y, before.center.z) * scale;
            Debug.Log("BISCUIT_FIT " + StandingBounds(skin) + " scale=" + scale);
            if (!PrefabUtility.SaveAsPrefabAsset(root, ModelPath))
                throw new InvalidOperationException("Failed to save " + ModelPath);
        }
        finally { Object.DestroyImmediate(root); }

        GameObject sceneCat = PrefabUtility.LoadPrefabContents(SceneCatPath);
        try
        {
            Transform original = sceneCat.transform.Find("Cat model and cloth colliders");
            if (original)
            {
                // Keep the existing apron/head cloth collision spheres at the same world transforms.
                foreach (SphereCollider sphere in original.GetComponentsInChildren<SphereCollider>(true))
                    sphere.transform.SetParent(sceneCat.transform, true);
                Object.DestroyImmediate(original.gameObject);
            }
            Transform previous = sceneCat.transform.Find("BiscuitCat");
            if (previous) Object.DestroyImmediate(previous.gameObject);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), sceneCat.transform);
            if (!PrefabUtility.SaveAsPrefabAsset(sceneCat, SceneCatPath))
                throw new InvalidOperationException("Failed to save " + SceneCatPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(sceneCat); }
        AssetDatabase.SaveAssets();
    }

    static AnimationClip Bake(Transform rig, string source, string state, bool loop)
    {
        string path = SourceDir + "/" + source + ".fbx";
        AnimationClip original = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__") && c.length > .2f)
            .OrderByDescending(c => c.length).FirstOrDefault();
        if (!original) throw new InvalidOperationException("No usable motion in " + path);
        var clip = new AnimationClip { name = state, legacy = true, frameRate = original.frameRate,
            wrapMode = loop ? WrapMode.Loop : WrapMode.Once };
        var bindings = AnimationUtility.GetCurveBindings(original);
        foreach (EditorCurveBinding binding in bindings)
        {
            if (string.IsNullOrEmpty(binding.path)) continue;
            if (!rig.Find(binding.path))
                throw new InvalidOperationException(source + " has an unknown bone: " + binding.path);
            var curve = AnimationUtility.GetEditorCurve(original, binding);
            // The controller already translates the cat. Preserve the rig's vertical bob and rotation.
            if (binding.path == "metarig" &&
                (binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.z"))
                curve = AnimationCurve.Constant(0f, original.length, 0f);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }
        if (bindings.Length == 0) throw new InvalidOperationException("No curves in " + path);
        clip.EnsureQuaternionContinuity();
        Directory.CreateDirectory(OutputDir);
        string target = OutputDir + "/" + state + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(target);
        if (!existing) AssetDatabase.CreateAsset(clip, target);
        else
        {
            EditorUtility.CopySerialized(clip, existing);
            Object.DestroyImmediate(clip);
            clip = existing;
            EditorUtility.SetDirty(clip);
        }
        Debug.Log("BISCUIT_MOTION " + state + " " + original.length + "s " + bindings.Length + " curves");
        return clip;
    }

    static Bounds StandingBounds(SkinnedMeshRenderer skin)
    {
        Mesh mesh = skin.sharedMesh;
        Vector3[] points = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        Matrix4x4[] bindPoses = mesh.bindposes;
        Transform[] bones = skin.bones;
        Matrix4x4[] world = bones.Select((bone, i) => bone.localToWorldMatrix * bindPoses[i]).ToArray();
        if (points.Length == 0 || weights.Length != points.Length)
            throw new InvalidOperationException("Biscuit has an empty skin.");
        Bounds bounds = default;
        for (int i = 0; i < points.Length; i++)
        {
            BoneWeight w = weights[i];
            Vector3 point = world[w.boneIndex0].MultiplyPoint3x4(points[i]) * w.weight0 +
                world[w.boneIndex1].MultiplyPoint3x4(points[i]) * w.weight1 +
                world[w.boneIndex2].MultiplyPoint3x4(points[i]) * w.weight2 +
                world[w.boneIndex3].MultiplyPoint3x4(points[i]) * w.weight3;
            if (i == 0) bounds = new Bounds(point, Vector3.zero); else bounds.Encapsulate(point);
        }
        return bounds;
    }
}
