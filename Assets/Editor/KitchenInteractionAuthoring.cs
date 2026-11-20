using System;
using System.Linq;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

// Import-time calibration for this delivery. Runtime reads the saved markers, not these measurements.
public static class KitchenInteractionAuthoring
{
    const string Path = "Assets/Resources/Art/KitchenScene.prefab";

    public static void BindAndCheck()
    {
        Bind();
        PrototypeBuild.StartPlaySmoke();
    }

    [MenuItem("Meow Kitchen/Bind imported kitchen interactions")]
    public static void Bind()
    {
        GameObject room = PrefabUtility.LoadPrefabContents(Path);
        try
        {
            Transform root = room.transform;
            foreach (Transform art in root.Cast<Transform>().ToArray())
            {
                foreach (Transform child in art.Cast<Transform>().Where(t => t.name.StartsWith("Gameplay · ")).ToArray())
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                if (art.name.StartsWith("Gameplay · ")) { UnityEngine.Object.DestroyImmediate(art.gameObject); continue; }
                Renderer[] renderers = art.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                Bounds b = BoundsOf(art);
                string name = art.name;
                if (name == "floor" || name.StartsWith("floor ("))
                    Box(art, "Gameplay · Floor", b.center, b.size + new Vector3(.014f, 0, .014f));
                else if ((name == "wall" || name.StartsWith("wall (")) &&
                    b.max.y > .25f && Mathf.Abs(b.center.z) < 5f && b.size.y < 4f && b.size.x < 20f && b.size.z < 10f)
                    Box(art, "Gameplay · Wall", b.center, b.size);
                else if (name.StartsWith("kitchentable_") || name.StartsWith("kitchencounter_")
                    || name.StartsWith("fridge_") || name == "stove_multi" || name.StartsWith("table_carpet (")
                    || name.StartsWith("chair_A") || (name.StartsWith("crate_lid") && b.center.x < -6.8f))
                    Box(art, "Gameplay · Solid", b.center, b.size);
            }

            Station(root, Spot.Flour, "面粉箱", "food_ingredient_dough", 90, .48f, .5f, 1.2f);
            Station(root, Spot.PotatoShelf, "土豆架", "food_ingredient_potato", 90, .32f, .4f, 1.23f, new Vector3(1.07f,0,0));
            Station(root, Spot.HamShelf, "火腿架", "food_ingredient_pepperoni (2)", 90, .30f, .36f, 1.25f, new Vector3(1.09f,.20f,.14f));
            Station(root, Spot.ChocolateShelf, "巧克力箱", "crate (4)", 90, .48f, .46f, 1.12f);
            Station(root, Spot.FlossShelf, "肉松箱", "crate (1)", 90, .48f, .46f, 1.12f);
            Station(root, Spot.StrawberryShelf, "草莓酱箱", "crate (5)", 90, .48f, .46f, 1.12f);
            Station(root, Spot.CreamShelf, "淡奶油箱", "crate (11)", 90, .48f, .46f, 1.12f, approachSide: .52f);
            Station(root, Spot.BowlShelf, "小铁盆", "pot_B (2)", 0, .39f, .47f, 1.1f, new Vector3(0,-.18f,.12f), true);
            Station(root, Spot.ToolShelf, "搅拌器", "kitchentable_A_large (1)", 0, .43f, .43f, .72f, new Vector3(-.4f,0,.22f));
            Station(root, Spot.Mixing, "面糊 / 搅拌台", "kitchentable_A_large (1)", 0, .47f, .48f, .89f, new Vector3(.19f,0,.08f));
            Station(root, Spot.Board, "切菜板", "cuttingboard", 0, .65f, .46f, 1f);
            Station(root, Spot.Stove, "配菜炒锅 1", "pot_B (1)", 0, .50f, .43f, 1.18f, new Vector3(0,-.03f,.10f));
            Station(root, Spot.Stove2, "配菜炒锅 2", "pot_B_stew", 0, .50f, .43f, 1.18f, new Vector3(-.07f,-.03f,.10f));
            Station(root, Spot.Pan, "烘饼锅 1", "pan_A (4)", -90, .42f, .48f, 1.12f, new Vector3(.08f,-.03f,0));
            Station(root, Spot.Pan2, "烘饼锅 2", "pan_A (2)", -90, .36f, .48f, 1.12f, new Vector3(.08f,-.03f,0));
            Station(root, Spot.Filling, "装盘 / 放置台", "kitchencounter_outercorner", -90, .28f, .38f, 1.14f, new Vector3(-.18f,.22f,.48f));
            Station(root, Spot.Filling2, "奶油装罐台", "kitchentable_A_large", 180, .52f, .43f, 1f, new Vector3(.20f,0,-.22f));
            Station(root, Spot.PlateShelf, "白色圆盘", "plate (4)", 180, .35f, .40f, 1.1f, new Vector3(0,-.167f,-.16f), false);
            Station(root, Spot.Spare, "备用台面", "kitchencounter_outercorner (2)", 0, .50f, .45f, 1f, new Vector3(-.04f,0,.18f));
            Station(root, Spot.Trash, "垃圾桶", "pot_B", 180, .47f, .48f, 1.04f);
            Station(root, Spot.ExtinguisherShelf, "灭火器", "cuttingboard (77)", 180, .36f, .4f, 1.12f, new Vector3(0,0,-.18f));
            Station(root, Spot.Water, "接水池", "kitchentable_sink", 180, .61f, .55f, 1.10f, new Vector3(0,-.06f,-.13f));
            Station(root, Spot.DishSink, "洗碗池", "kitchentable_sink_large", 180, .91f, .55f, 1.1f, new Vector3(0,-.06f,-.13f));
            Station(root, Spot.SupplyWindow, "补货窗 / 订货箱", "cuttingboard (202)", 180, .75f, .5f, 1.15f, new Vector3(0,0,-.33f), approachSide: .55f);
            Station(root, Spot.Delivery, "取餐口 / 收钱", "carpet (11)", -90, .6f, .52f, 1.13f, new Vector3(-.2f,0,0));

            Marker(root, "Gameplay · Player spawn", new Vector3(-1.25f,.04f,-.1f), Quaternion.Euler(0,89,0));
            Marker(root, "Gameplay · Customer spawn", new Vector3(3.48f,.04f,1.1f), Quaternion.Euler(0,-90,0));
            if (!PrefabUtility.SaveAsPrefabAsset(room, Path)) throw new InvalidOperationException("Could not save kitchen bindings.");
            Debug.Log("ART_INTERACTION_BINDINGS_READY " + room.GetComponentsInChildren<KitchenStationBinding>(true).Length);
        }
        finally { PrefabUtility.UnloadPrefabContents(room); }
    }

    static void Station(Transform room, Spot spot, string title, string artName, float yaw, float width, float depth,
        float distance, Vector3 offset = default, bool hideOriginal = false, float approachSide = 0f)
    {
        Transform art = Find(room, artName);
        Bounds b = BoundsOf(art);
        Vector3 surface = new Vector3(b.center.x, b.max.y, b.center.z) + offset;
        Quaternion rotation = Quaternion.Euler(0, yaw, 0);
        Transform marker = Marker(art, "Gameplay · " + spot, surface + Vector3.up * .14f, rotation);
        var binding = marker.gameObject.AddComponent<KitchenStationBinding>();
        binding.spot = spot;
        binding.title = title;
        BoxCollider target = marker.GetComponent<BoxCollider>();
        target.isTrigger = true;
        target.size = new Vector3(width, .26f, depth);
        binding.outlineSize = new Vector2(width, depth);
        binding.placement = Marker(marker, "Placement", surface + Vector3.up * .016f, rotation);
        Vector3 approach = surface + rotation * new Vector3(approachSide,0,distance);
        approach.y = .04f;
        binding.approach = Marker(marker, "Approach", approach, rotation);
        if (hideOriginal)
            foreach (Renderer renderer in art.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
    }

    static Transform Find(Transform root, string name) => root.Find(name) ?? throw new InvalidOperationException("Missing kitchen object: " + name);

    static Transform Marker(Transform parent, string name, Vector3 position, Quaternion rotation)
    {
        Transform marker = new GameObject(name).transform;
        marker.SetPositionAndRotation(position, rotation);
        marker.SetParent(parent, true);
        return marker;
    }

    static void Box(Transform parent, string name, Vector3 center, Vector3 size)
    {
        Transform marker = Marker(parent, name, center, Quaternion.identity);
        marker.gameObject.AddComponent<BoxCollider>().size = size;
    }

    static Bounds BoundsOf(Transform art)
    {
        Renderer[] renderers = art.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
}





