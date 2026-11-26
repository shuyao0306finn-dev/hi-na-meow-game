using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class KitchenFoodLayout
{
    public static void Apply(Transform room)
    {
        Transform fridge = room.Find("fridge_B");
        if (!fridge.Find("Strawberry stock"))
        {
            foreach (string oldProp in new[] { "food_ingredient_potato", "food_ingredient_potato_chopped",
                "food_ingredient_potato_mashed", "food_ingredient_pepperoni", "food_ingredient_pepperoni (1)",
                "food_ingredient_pepperoni (2)", "food_ingredient_pepperoni_chopped", "food_ingredient_lettuce",
                "jar_D_medium", "jar_B_large", "jar_A_small" })
            {
                Transform prop = room.Find(oldProp);
                if (prop) Object.DestroyImmediate(prop.gameObject);
            }

            fridge.localScale *= 1.15f;
            Place(fridge, "StrawberryBowl", "Strawberry stock", new Vector3(-3.764f,.916f,fridge.position.z), .36f);
            Place(fridge, "CreamCartons", "Cream stock", new Vector3(-3.774f,.592f,fridge.position.z), 1f);
        }

        FillWarehouseCrates(room);

        Transform flour = room.Find("food_ingredient_dough");
        if (!flour.Find("Flour stock"))
        {
            Renderer old = flour.GetComponent<MeshRenderer>();
            Bounds bounds = old.bounds;
            old.enabled = false;
            Place(flour, "FlourSack", "Flour stock", new Vector3(bounds.center.x,bounds.min.y,bounds.center.z), 1f);
        }
    }

    internal static void FillWarehouseCrates(Transform room)
    {
        Transform potatoes = CrateContents(room.Find("crate"), "Potato stock");
        if (potatoes)
        {
            StockPiece(potatoes, "WholePotato", -.085f, -.128f, .148f, 18f);
            StockPiece(potatoes, "WholePotato", .075f, -.133f, .152f, 97f);
            StockPiece(potatoes, "WholePotato", -.082f, .026f, .15f, -34f);
            StockPiece(potatoes, "WholePotato", .084f, .024f, .155f, -22f);
            StockPiece(potatoes, "WholePotato", -.078f, .159f, .147f, 134f);
            StockPiece(potatoes, "WholePotato", .085f, .158f, .152f, 48f);
            StockPiece(potatoes, "WholePotato", .015f, -.054f, .152f, 64f, .068f);
        }

        Transform ham = CrateContents(room.Find("crate (5)"), "Ham stock");
        if (ham)
        {
            StockPiece(ham, "WholeHam", -.086f, -.034f, .345f, 87f);
            StockPiece(ham, "WholeHam", .015f, .024f, .36f, 94f);
            StockPiece(ham, "WholeHam", .11f, -.024f, .342f, 87f);
            StockPiece(ham, "WholeHam", -.028f, -.012f, .37f, 104f, .075f);
        }

        Transform floss = CrateContents(room.Find("crate (1)"), "Floss stock");
        if (floss)
        {
            StockPiece(floss, "PorkFlossPieces", 0f, -.092f, .29f, 14f);
            StockPiece(floss, "PorkFlossPieces", 0f, .118f, .257f, -23f);
            StockPiece(floss, "PorkFlossPieces", .006f, .026f, .251f, 48f, .085f);
        }

        Transform chocolate = CrateContents(room.Find("crate (4)"), "Chocolate stock");
        if (chocolate)
        {
            StockPiece(chocolate, "ChocolatePieces", 0f, -.103f, .26f, 13f);
            StockPiece(chocolate, "ChocolatePieces", .024f, .111f, .26f, 54f);
            StockPiece(chocolate, "ChocolatePieces", -.018f, .052f, .28f, 81f, .094f);
        }
    }

    static Transform CrateContents(Transform crate, string label)
    {
        crate.GetComponent<MeshRenderer>().enabled = true;
        Transform previous = crate.Find(label);
        if (previous && !PrefabUtility.IsAnyPrefabInstanceRoot(previous.gameObject)) return null;
        if (previous) Object.DestroyImmediate(previous.gameObject);

        // The existing mesh has a tilted interior. Set the food group on its floor.
        Transform contents = new GameObject(label).transform;
        contents.SetPositionAndRotation(crate.position + new Vector3(.064f, .014f, 0f), Quaternion.Euler(0f, 0f, -20f));
        contents.SetParent(crate, true);
        return contents;
    }

    static void StockPiece(Transform contents, string resource, float x, float z, float scale, float yaw, float height = .008f)
    {
        Transform piece = Place(contents, resource, resource, contents.TransformPoint(x, height, z), scale);
        piece.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    static Transform Place(Transform parent, string resource, string label, Vector3 position, float scale)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Food/" + resource + ".prefab");
        if (!prefab) throw new InvalidOperationException("Missing food display: " + resource);
        Transform display = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
        display.name = label;
        display.SetPositionAndRotation(position, Quaternion.identity);
        Vector3 inherit = parent.lossyScale;
        display.localScale = new Vector3(scale / inherit.x,scale / inherit.y,scale / inherit.z);
        return display;
    }
}
