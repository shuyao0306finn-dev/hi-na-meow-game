using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Turns the artist's scene into the two runtime prefabs used by FirstOrder.</summary>
public static class KitchenArtBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string KitchenPath = "Assets/Resources/Art/KitchenScene.prefab";
    const string CatPath = "Assets/Resources/Cat/SceneCat.prefab";

    [MenuItem("Meow Kitchen/Build playable kitchen art")]
    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject sourceCat = Array.Find(scene.GetRootGameObjects(), x => x.name == "饼干骨骼新");
        if (!sourceCat) throw new InvalidOperationException("Missing cat in " + ScenePath);
        Directory.CreateDirectory("Assets/Resources/Art");
        Directory.CreateDirectory("Assets/Resources/Cat");
        BuildCat(sourceCat);
        BuildKitchen(scene.GetRootGameObjects());
        AssetDatabase.SaveAssets();
        Debug.Log("KITCHEN_ART_DONE kitchen=" + KitchenPath + " cat=" + CatPath);
    }

    static void BuildCat(GameObject source)
    {
        var root = new GameObject("SceneCat");
        try
        {
            GameObject cat = UnityEngine.Object.Instantiate(source, root.transform);
            cat.name = "Cat model and cloth colliders";
            cat.transform.localPosition = Vector3.zero;
            // The scene model faces +X; gameplay movement and hand anchor use +Z.
            cat.transform.localRotation = Quaternion.Euler(0f, -90f, 0f) * source.transform.rotation;
            cat.transform.localScale = source.transform.localScale;
            foreach (Cloth c in cat.GetComponentsInChildren<Cloth>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Camera c in cat.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (Light l in cat.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);
            Bounds before = RenderBounds(root);
            float scale = 1.8f / before.size.y;
            cat.transform.localScale *= scale;
            Bounds after = RenderBounds(root);
            cat.transform.localPosition = new Vector3(-after.center.x, -after.min.y, -after.center.z);
            if (!PrefabUtility.SaveAsPrefabAsset(root, CatPath)) throw new InvalidOperationException("Could not save " + CatPath);
            Debug.Log("KITCHEN_CAT_BOUNDS height=" + RenderBounds(root).size.y + " spheres=" + root.GetComponentsInChildren<SphereCollider>(true).Length);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static void BuildKitchen(GameObject[] roots)
    {
        var root = new GameObject("KitchenScene");
        int count = 0, clothCount = 0;
        try
        {
            foreach (GameObject source in roots)
            {
                if (!source || source.name == "饼干骨骼新" || source.name == "Main Camera" || source.name == "Directional Light" || source.name.StartsWith("Point Light") || source.name == "Cube.220" || source.name.StartsWith("Pot2")) continue;
                Renderer[] renderers = source.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                Bounds b = RenderBounds(source);
                // The source scene also contains loose duplicates and very large staging pieces.
                if (b.center.x < -9 || b.center.x > 11 || b.center.z < 56 || b.center.z > 68 || b.center.y < -1 || b.center.y > 6) continue;
                if (b.size.x > 25 || b.size.z > 15 || b.size.y > 10) continue;
                // The playable camera follows the cat from the south. Open that side
                // and the ceiling so the imported room does not occlude the player.
                if (source.name.StartsWith("wall") &&
                    ((b.center.z < 58.4f && b.center.y > .8f) ||
                     (b.center.y > 3f && b.size.z > 5f))) continue;
                if (source.name.StartsWith("table") && b.center.z < 58.3f && b.center.y > 2.6f && b.size.x > 5f) continue;
                if (source.name.StartsWith("kitchencabinet") && b.center.z < 59f && b.center.y > 2f) continue;
                if (source.name.StartsWith("cuttingboard") && b.center.z < 59f && b.center.y > 1.8f) continue;
                GameObject copy = UnityEngine.Object.Instantiate(source, root.transform, true);
                copy.name = source.name;
                foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
                foreach (Camera camera in copy.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(camera.gameObject);
                clothCount += copy.GetComponentsInChildren<Cloth>(true).Length;
                count++;
            }
            // Source floor top is y=0.5 and its centre is z=61.34. Move it to the gameplay floor.
            root.transform.position = new Vector3(0f, -0.5f, -61.34f);
            if (!PrefabUtility.SaveAsPrefabAsset(root, KitchenPath)) throw new InvalidOperationException("Could not save " + KitchenPath);
            Debug.Log("KITCHEN_SCENE_BOUNDS roots=" + count + " cloth=" + clothCount + " bounds=" + RenderBounds(root));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static Bounds RenderBounds(GameObject go)
    {
        Bounds bounds = default;
        bool found = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!found) throw new InvalidOperationException("No renderers: " + go.name);
        return bounds;
    }
}
