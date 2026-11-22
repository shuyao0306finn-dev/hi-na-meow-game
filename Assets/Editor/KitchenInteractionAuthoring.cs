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
            KitchenFoodLayout.Apply(root);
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

            BindDishRackCollision(root);

            Station(root, Spot.Flour, "面粉箱", "food_ingredient_dough", 90, .48f, .5f, 1.2f);
            BindFoodStations(root);
            Station(root, Spot.ChocolateShelf, "巧克力箱", "crate (4)", 90, .48f, .46f, 1.12f);
            Station(root, Spot.FlossShelf, "肉松箱", "crate (1)", 90, .48f, .46f, 1.12f);
            BindSharedBowlShelf(root);
            Station(root, Spot.ToolShelf, "手动搅拌器", "kitchentable_A_large (1)", 0, .32f, .30f, .72f, new Vector3(.48f,0,.22f));
            Station(root, Spot.Mixing, "面糊 / 搅拌台", "kitchentable_A_large (1)", 0, .47f, .48f, .89f, new Vector3(.19f,0,.08f));
            Station(root, Spot.Board, "切菜板", "cuttingboard", 0, .65f, .46f, 1f);
            Station(root, Spot.Stove, "配菜炒锅 1", "pot_B (1)", 0, .50f, .43f, 1.18f, new Vector3(0,-.03f,.10f));
            Station(root, Spot.Stove2, "配菜炒锅 2", "pot_B_stew", 0, .50f, .43f, 1.18f, new Vector3(-.07f,-.03f,.10f));
            Station(root, Spot.Pan, "烘饼锅 1", "pan_A (4)", -90, .42f, .48f, 1.12f, new Vector3(.08f,-.03f,0));
            Station(root, Spot.Pan2, "烘饼锅 2", "pan_A (2)", -90, .36f, .48f, 1.12f, new Vector3(.08f,-.03f,0));
            Station(root, Spot.Filling, "装盘 / 放置台", "kitchencounter_outercorner", -90, .28f, .38f, 1.14f, new Vector3(-.18f,.22f,.48f));
            Station(root, Spot.Filling2, "奶油装罐台", "kitchentable_A_large", 180, .52f, .43f, 1f, new Vector3(.20f,0,-.22f));
            BindCleanPlateStack(root);
            Station(root, Spot.Spare, "备用台面", "kitchencounter_outercorner (2)", 0, .50f, .45f, 1f, new Vector3(-.04f,0,.18f));
            Station(root, Spot.Trash, "垃圾桶", "pot_B", 180, .47f, .48f, 1.04f);
            BindFloorExtinguisher(root);
            Station(root, Spot.Water, "接水池", "kitchentable_sink", 180, .61f, .55f, 1.10f, new Vector3(0,-.06f,-.13f));
            Station(root, Spot.DishSink, "洗碗池", "kitchentable_sink_large", 180, .91f, .55f, 1.1f, new Vector3(0,-.06f,-.13f));
            Station(root, Spot.SupplyWindow, "补货窗 / 订货箱", "cuttingboard (202)", 180, .75f, .5f, 1.15f, new Vector3(0,0,-.33f), approachSide: .55f);
            Station(root, Spot.Delivery, "取餐口 / 收钱", "carpet (11)", -90, .6f, .52f, 1.13f, new Vector3(-.2f,0,0));

            RemoveDisplayProps(root);
            Find(root, "pot_B_stew").GetComponent<MeshFilter>().sharedMesh =
                Find(root, "pot_B (1)").GetComponent<MeshFilter>().sharedMesh;
            SeatCookwareContents(root);

            Marker(root, "Gameplay · Player spawn", new Vector3(-1.25f,.04f,-.1f), Quaternion.Euler(0,89,0));
            Marker(root, "Gameplay · Customer spawn", new Vector3(3.48f,.04f,1.1f), Quaternion.Euler(0,-90,0));
            if (!PrefabUtility.SaveAsPrefabAsset(room, Path)) throw new InvalidOperationException("Could not save kitchen bindings.");
            Debug.Log("ART_INTERACTION_BINDINGS_READY " + room.GetComponentsInChildren<KitchenStationBinding>(true).Length);
        }
        finally { PrefabUtility.UnloadPrefabContents(room); }
    }

    public static void ApplyFoodLayout()
    {
        GameObject room = PrefabUtility.LoadPrefabContents(Path);
        try
        {
            foreach (KitchenStationBinding station in room.GetComponentsInChildren<KitchenStationBinding>(true))
                if (station.spot == Spot.PotatoShelf || station.spot == Spot.HamShelf ||
                    station.spot == Spot.StrawberryShelf || station.spot == Spot.CreamShelf)
                    UnityEngine.Object.DestroyImmediate(station.gameObject);
            KitchenFoodLayout.Apply(room.transform);
            BindFoodStations(room.transform);
            if (!PrefabUtility.SaveAsPrefabAsset(room, Path)) throw new InvalidOperationException("Could not save food layout.");
        }
        finally { PrefabUtility.UnloadPrefabContents(room); }
    }

    static void BindFoodStations(Transform root)
    {
        Station(root, Spot.PotatoShelf, "仓库土豆箱", "crate", 90, .50f, .53f, 1.12f);
        Station(root, Spot.HamShelf, "仓库火腿箱", "crate (5)", 90, .50f, .53f, 1.12f);
        Transform fridge = Find(root, "fridge_B");
        float front = BoundsOf(fridge).max.x + .08f;
        BoxCollider jam = BindStation(fridge, Spot.StrawberryShelf, "冰箱上层 · 草莓酱",
            new Vector3(front, .92f, fridge.position.z), 90, .51f, .23f, .94f, 0f);
        BoxCollider cream = BindStation(fridge, Spot.CreamShelf, "冰箱第二层 · 淡奶油",
            new Vector3(front, .59f, fridge.position.z), 90, .51f, .23f, .94f, 0f);
        jam.size = new Vector3(.51f, .28f, .23f);
        cream.size = new Vector3(.51f, .28f, .23f);
    }

    internal static void BindDishRackCollision(Transform root)
    {
        Transform rack = Find(root, "cuttingboard (77)");
        Bounds rackBounds = BoundsOf(rack);
        foreach (string part in new[] { "cuttingboard (78)", "cuttingboard (79)", "table (138)", "table (139)" })
            rackBounds.Encapsulate(BoundsOf(Find(root, part)));
        Box(rack, "Gameplay · Solid", rackBounds.center, rackBounds.size);
    }

    internal static void BindCleanPlateStack(Transform root)
    {
        Station(root, Spot.PlateShelf, "白色圆盘", "plate (3)", 180, .38f, .40f, 1.15f, new Vector3(0, -.06f, 0));
    }

    internal static void RemoveDeliveryDisplayPlate(Transform root)
    {
        Transform display = root.Find("plate (8)");
        if (display) UnityEngine.Object.DestroyImmediate(display.gameObject);
    }

    public static void RemoveDisplayProps(Transform root)
    {
        RemoveDisplayCartons(root);
        RemoveCookwareDisplays(root);
        RemoveDeliveryDisplayPlate(root);
        foreach (string name in new[] { "food_ingredient_dough_base", "food_ingredient_dough_base (1)",
            "food_ingredient_dough_base (2)", "food_ingredient_dough_base (3)", "food_ingredient_dough_base (4)",
            "饼干fbx (6)", "饼干fbx (7)", "饼干fbx (8)",
            "plate (4)", "plate (7)", "plate (13)", "plate (14)", "plate (15)", "plate (16)", "plate (17)", "lid_B" })
        {
            Transform prop = root.Find(name);
            if (prop) UnityEngine.Object.DestroyImmediate(prop.gameObject);
        }
    }

    internal static void BindSharedBowlShelf(Transform root)
    {
        Station(root, Spot.BowlShelf, "白色小碗", "kitchentable_A_large (1)", 0, .32f, .34f, .84f,
            new Vector3(-.18f, -.01f, .09f));
    }

    internal static void RemoveCookwareDisplays(Transform root)
    {
        foreach (string name in new[] { "pot_B (2)", "bowl", "pan_A (3)", "pan_A (5)" })
        {
            Transform display = root.Find(name);
            if (display) UnityEngine.Object.DestroyImmediate(display.gameObject);
        }
    }

    internal static void SeatCookwareContents(Transform root)
    {
        foreach (string name in new[] { "pot_B (1)", "pot_B_stew", "pan_A (2)", "pan_A (4)" })
        {
            Transform pot = Find(root, name);
            var binding = pot.GetComponentInChildren<KitchenStationBinding>();
            var probe = pot.gameObject.AddComponent<MeshCollider>();
            try
            {
                probe.sharedMesh = pot.GetComponent<MeshFilter>().sharedMesh;
                Physics.SyncTransforms();
                Vector3 rayStart = pot.position;
                rayStart.y = pot.GetComponent<MeshRenderer>().bounds.max.y + .12f;
                if (!probe.Raycast(new Ray(rayStart, Vector3.down), out RaycastHit hit, 1f))
                    throw new InvalidOperationException("Missing cookware interior: " + name);
                binding.placement.position = hit.point + Vector3.up * .013f;
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
        }
    }

    internal static void RemoveDisplayCartons(Transform root)
    {
        foreach (string name in new[] { "deliiver_box1", "deliiver_box1 (1)", "deliiver_box1 (2)", "deliiver_box1 (3)" })
        {
            Transform carton = root.Find(name);
            if (carton) UnityEngine.Object.DestroyImmediate(carton.gameObject);
        }
    }

    public static void BindFloorExtinguisher(Transform root)
    {
        BoxCollider target = BindStation(root, Spot.ExtinguisherShelf, "灭火器", new Vector3(1.34f,0f,2.62f), 180, .36f, .4f, 1.12f, 0f);
        target.center = Vector3.up * .14f;
        target.size = new Vector3(.36f, .55f, .4f);
    }

    static void Station(Transform room, Spot spot, string title, string artName, float yaw, float width, float depth,
        float distance, Vector3 offset = default, bool hideOriginal = false, float approachSide = 0f)
    {
        Transform art = Find(room, artName);
        Bounds b = BoundsOf(art);
        Vector3 surface = new Vector3(b.center.x, b.max.y, b.center.z) + offset;
        BindStation(art, spot, title, surface, yaw, width, depth, distance, approachSide);
        if (hideOriginal)
            foreach (Renderer renderer in art.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
    }

    static BoxCollider BindStation(Transform art, Spot spot, string title, Vector3 surface, float yaw, float width, float depth,
        float distance, float approachSide)
    {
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
        return target;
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





