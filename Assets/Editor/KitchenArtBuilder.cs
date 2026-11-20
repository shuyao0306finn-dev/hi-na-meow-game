using System;
using System.Collections.Generic;
using System.IO;
using MeowKitchen;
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
        KitchenInteractionAuthoring.Bind();
        BuildFirstOrder();
        CatAnimationBinder.Build();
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
                if (!source || source.name == "饼干骨骼新" || source.name == "Main Camera" || source.name == "Directional Light" || source.name.StartsWith("Point Light") || source.name == "Cube.220" || source.name.StartsWith("Pot2") || source.name == "bowl") continue;
                Renderer[] renderers = source.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                Bounds b = RenderBounds(source);
                // The source scene also contains loose duplicates and very large staging pieces.
                if (b.center.x < -9 || b.center.x > 11 || b.center.z < 56 || b.center.z > 68 || b.center.y < -1 || b.center.y > 6) continue;
                if (b.size.x > 25 || b.size.z > 15 || b.size.y > 10) continue;
                // Keep every wall, ceiling, cupboard and shelf inside the artist's
                // kitchen. Only the distant staging pieces above are excluded.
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

    static void BuildFirstOrder()
    {
        const string firstOrderPath = "Assets/Scenes/FirstOrder.unity";
        var scene = EditorSceneManager.OpenScene(firstOrderPath, OpenSceneMode.Single);
        GameObject art = Array.Find(scene.GetRootGameObjects(), x => x.name == "Artist kitchen scene");
        if (!art)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitchenPath);
            art = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            art.name = "Artist kitchen scene";
        }
        if (Array.Exists(scene.GetRootGameObjects(), x => x.name == "场景工位绑定 · 以 SampleScene 为准"))
        {
            EditorSceneManager.SaveScene(scene);
            return; // Keep hand-adjusted binding positions on later rebuilds.
        }
        var root = new GameObject("场景工位绑定 · 以 SampleScene 为准");
        var confirmed = new GameObject("已识别 · 运行时使用").transform;
        confirmed.SetParent(root.transform, false);
        var pending = new GameObject("待确认 · 暂沿用旧工位").transform;
        pending.SetParent(root.transform, false);
        foreach (Spot spot in Enum.GetValues(typeof(Spot)))
        {
            GameObject marker = new GameObject(spot.ToString());
            var binding = marker.AddComponent<SceneStationBinding>();
            binding.spot = spot;
            SetBinding(binding);
            marker.transform.SetParent(binding.identified ? confirmed : pending, false);
            marker.transform.position = binding.identified ? BindingPosition(spot) : Vector3.zero;
            marker.transform.rotation = BindingRotation(spot);
            marker.name = (binding.identified ? "已绑定 · " : "待确认 · ") + spot;
        }
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FIRST_ORDER_BINDINGS_PASS confirmed=" + confirmed.childCount + " pending=" + pending.childCount);
    }

    static Quaternion BindingRotation(Spot spot)
    {
        // Interaction faces the walkable aisle, not the adjacent wall.
        if (spot == Spot.Board || spot == Spot.Stove || spot == Spot.BowlShelf)
            return Quaternion.Euler(0f, 180f, 0f);
        if (spot == Spot.Pan) return Quaternion.Euler(0f, 90f, 0f);
        return Quaternion.identity;
    }

    static Vector3 BindingPosition(Spot spot)
    {
        // Coordinates are read from SampleScene; only its floor offset is applied.
        switch (spot)
        {
            case Spot.Water: return new Vector3(-2.97f, 0f, 63.82f - 61.34f);
            case Spot.DishSink: return new Vector3(-1.88f, 0f, 63.82f - 61.34f);
            case Spot.PlateShelf: return new Vector3(-.52f, 0f, 63.82f - 61.34f);
            case Spot.Board: return new Vector3(-1.00f, 0f, 58.85f - 61.34f);
            case Spot.Stove: return new Vector3(1.15f, 0f, 58.43f - 61.34f);
            case Spot.Pan: return new Vector3(2.29f, 0f, 61.65f - 61.34f);
            case Spot.BowlShelf: return new Vector3(-.12f, 0f, 58.874f - 61.34f);
            case Spot.PotatoShelf: return new Vector3(-3.40f, 0f, 60.69f - 61.34f);
            default: return Vector3.zero;
        }
    }

    static void SetBinding(SceneStationBinding binding)
    {
        switch (binding.spot)
        {
            case Spot.Water:
                binding.sceneObject = "kitchentable_sink";
                binding.note = "左侧小水槽，接水；与旁边的大洗碗槽分开。";
                binding.interactionSize = new Vector3(.75f, .6f, .72f); break;
            case Spot.DishSink:
                binding.sceneObject = "kitchentable_sink_large";
                binding.note = "大水槽，旁边有脏盘和碗架。";
                binding.interactionSize = new Vector3(1.0f, .6f, .72f); break;
            case Spot.PlateShelf:
                binding.sceneObject = "kitchentable_A_large + plate 堆";
                binding.note = "水槽右边的盘子桌；取盘范围覆盖盘子堆。";
                binding.interactionSize = new Vector3(.85f, .6f, .75f); break;
            case Spot.Board:
                binding.sceneObject = "knife (2) 所在台面";
                binding.note = "平放的刀及其下方切菜台，区别于挂在墙上的两把刀。";
                binding.interactionSize = new Vector3(.72f, .6f, .65f); break;
            case Spot.Stove:
                binding.sceneObject = "stove_multi + pot_B_stew";
                binding.note = "靠南侧的多头灶与炒锅。";
                binding.interactionSize = new Vector3(1.05f, .65f, 1.05f); break;
            case Spot.Pan:
                binding.sceneObject = "stove_single + stove_single (1)";
                binding.note = "东侧台面上的两个单头蛋烘糕锅，合用一个玩法工位。";
                binding.interactionSize = new Vector3(.75f, .6f, 1.35f);
                // Orange counter top is y=0.43 after the art root offset.
                // The outline encloses both stoves while staying on that top.
                binding.overrideHighlight = true;
                binding.highlightCenter = new Vector3(0f, .45f, 0f);
                binding.highlightSize = new Vector2(1.24f, .9f);
                binding.highlightColor = new Color(.1f, .9f, .9f);
                binding.highlightModels = new[] { "stove_single", "stove_single (1)",
                    "pan_A (2)", "pan_A (3)", "pan_A (4)", "pan_A (5)" };
                break;
            case Spot.BowlShelf:
                binding.sceneObject = "pot_B (2)";
                binding.note = "按当前 SampleScene 中 pot_B (2) 的位置，替换旧的 bowl 小盆模型。";
                binding.interactionCenter = new Vector3(0f, .85f, 0f);
                binding.interactionSize = new Vector3(.75f, .9f, .65f);
                binding.highlightColor = new Color(.1f, .9f, .9f);
                binding.highlightModels = new[] { "pot_B (2)" };
                break;
            case Spot.PotatoShelf:
                binding.sceneObject = "fridge_B + food_ingredient_potato";
                binding.note = "中左侧冰箱和其上方土豆；只把此处识别为土豆取料点。";
                binding.interactionSize = new Vector3(.9f, .7f, .85f); break;
            default:
                binding.identified = false;
                binding.sceneObject = "未找到可确定的一一对应物体";
                binding.note = "草图位置仅供参考；当前 SampleScene 中未找到明确资产，未绑到相似道具。";
                return;
        }
        binding.identified = true;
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

