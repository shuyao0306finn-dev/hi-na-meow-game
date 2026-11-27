using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenWorld
    {
        readonly Dictionary<string, GameObject> foodAssets = new Dictionary<string, GameObject>();

        internal Transform StockVisual(StationTarget station)
        {
            if (!station.binding) return null;
            string name;
            switch (station.spot)
            {
                case Spot.Flour: name = "Flour stock"; break;
                case Spot.PotatoShelf: name = "Potato stock"; break;
                case Spot.HamShelf: name = "Ham stock"; break;
                case Spot.FlossShelf: name = "Floss stock"; break;
                case Spot.ChocolateShelf: name = "Whole strawberry display"; break;
                case Spot.StrawberryShelf: name = "Strawberry stock"; break;
                case Spot.CreamShelf: name = "Cream stock"; break;
                default: return null;
            }
            return station.binding.transform.parent.Find(name);
        }

        internal void RefreshStockDisplays(KitchenModel model)
        {
            foreach(var pair in stations) {
                var visual = StockVisual(pair.Value);
                if(!visual) continue;
                IngredientDef definition;
                bool visible;
                if(Ingredients.TryFromFormalShelf(pair.Key,out definition))
                    visible = model.commerce.Unlocked(definition.id) && model.commerce.StockOfIngredient(definition.id)>0;
                else visible = pair.Key==Spot.Flour;
                if(visual.gameObject.activeSelf != visible)visual.gameObject.SetActive(visible);
            }
            // The old decorative ham pile has no physical pickup now; stock lives in the freezer UI.
            foreach(var item in kitchenArt.GetComponentsInChildren<Transform>(true))
                if(item.name=="Ham stock" || item.name=="Chocolate stock")item.gameObject.SetActive(false);
        }

        Transform DrawFood(string asset, Transform parent, float width, Vector3 position)
        {
            if (!foodAssets.TryGetValue(asset, out GameObject source))
            {
                source = Resources.Load<GameObject>("Food/" + asset);
                if (!source) throw new System.InvalidOperationException("Missing kitchen food visual: " + asset);
                foodAssets.Add(asset, source);
            }
            Transform visual = Instantiate(source, parent, false).transform;
            visual.name = asset;
            visual.localPosition = position;
            visual.localScale = Vector3.one * width;
            return visual;
        }

        void DrawSharedBowl(Kind kind, Transform root)
        {
            const float bowlWidth = .34f;
            DrawFood("SmallBowl", root, bowlWidth, Vector3.zero);
            switch (kind)
            {
                case Kind.SmallBowl:
                case Kind.Bowl:
                    return;
                case Kind.FlourBowl:
                case Kind.WetBowl:
                case Kind.Batter:
                    DrawArtProp(doughArt.transform, root, .24f, Vector3.up * .063f, new Vector3(1f, .55f, 1f));
                    return;
                case Kind.CreamBottle:
                case Kind.WhippedCream:
                    Transform cream = DrawFood(kind == Kind.CreamBottle ? "LiquidCreamBowl" : "WhippedCreamBowl",
                        root, bowlWidth, Vector3.zero);
                    foreach (Transform mesh in cream)
                        if (mesh.name.StartsWith("bowl", System.StringComparison.OrdinalIgnoreCase)) mesh.gameObject.SetActive(false);
                    return;
                case Kind.CutPotato:
                    DrawFood("RawPotatoPieces", root, .23f, Vector3.up * .061f);
                    return;
                default:
                    if (Ingredients.TryFromKind(kind, out Ingredient ingredient))
                        DrawFood(FillingModel(ingredient), root, .23f, Vector3.up * .061f);
                    return;
            }
        }

        static string FillingModel(Ingredient ingredient)
        {
            switch (ingredient)
            {
                case Ingredient.Potato: return "CookedPotatoPieces";
                case Ingredient.Ham: return "HamPieces";
                case Ingredient.Floss: return "PorkFlossPieces";
                case Ingredient.Strawberry: return "StrawberryPieces";
                case Ingredient.Chocolate: return "ChocolatePieces";
                case Ingredient.Cream: return "CakeCreamPieces";
                default: throw new System.ArgumentOutOfRangeException(nameof(ingredient));
            }
        }

        void DrawPlatedCakes(Item plate, Transform root, Renderer plateRenderer)
        {
            Vector3 plateSize = plateRenderer.localBounds.size;
            Vector3 plateScale = plateRenderer.transform.localScale;
            float diameter = Mathf.Min(plateSize.x * plateScale.x, plateSize.z * plateScale.z);
            bool pair = plate.cakes.Count == 2;
            for (int i = 0; i < plate.cakes.Count; i++)
            {
                Transform cake = ItemVisual(plate.cakes[i], root, Vector3.zero).transform;
                Bounds footprint = PlateLocalBounds(cake);
                if (pair && footprint.size.x > footprint.size.z)
                {
                    cake.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    footprint = PlateLocalBounds(cake);
                }
                float scale = pair
                    ? Mathf.Min(diameter * .42f / footprint.size.x, diameter * .64f / footprint.size.z)
                    : diameter * .82f / Mathf.Max(footprint.size.x, footprint.size.z);
                cake.localScale = Vector3.one * scale;
                Vector3 center = new Vector3(footprint.center.x, footprint.min.y, footprint.center.z);
                cake.localPosition = new Vector3(pair ? (i - .5f) * diameter * .44f : 0f, .027f, 0f) - center * scale;
            }
        }

        static Bounds PlateLocalBounds(Transform cake)
        {
            Bounds result = default;
            bool first = true;
            foreach (MeshRenderer mesh in cake.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds bounds = mesh.localBounds;
                Matrix4x4 toPlate = cake.parent.worldToLocalMatrix * mesh.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = toPlate.MultiplyPoint3x4(new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z));
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; }
                    else result.Encapsulate(point);
                }
            }
            return result;
        }

        bool DrawFinishedCake(Item cake, Transform root)
        {
            if (cake.kind != Kind.FoldedCake) return false;

            string model;
            switch (cake.contents.Count)
            {
                case 1 when cake.Has(Ingredient.Potato):
                    model = "FoldedPotatoCake";
                    break;
                case 2 when cake.Has(Ingredient.Strawberry) && cake.Has(Ingredient.Cream):
                    model = "FoldedStrawberryCreamCake";
                    break;
                case 2 when cake.Has(Ingredient.Chocolate) && cake.Has(Ingredient.Cream):
                    model = "FoldedChocolateCreamCake";
                    break;
                case 3 when cake.Has(Ingredient.Strawberry) && cake.Has(Ingredient.Chocolate) && cake.Has(Ingredient.Cream):
                    model = "FoldedStrawberryChocolateCreamCake";
                    break;
                case 3 when cake.Has(Ingredient.Ham) && cake.Has(Ingredient.Potato) && cake.Has(Ingredient.Floss):
                    model = "FoldedHamPotatoFlossCake";
                    break;
                default:
                    return false;
            }

            DrawFood(cake.burnt ? model + "Burnt" : model, root, .86f, Vector3.zero);
            return true;
        }

        void DrawCakeFillings(Item cake, Transform root)
        {
            int count = Mathf.Min(cake.contents.Count, 6);
            if (count == 0) return;
            var surface = root.Find("DoughVisual").GetComponent<MeshRenderer>().bounds;
            bool folded = cake.kind == Kind.FoldedCake;
            float y = root.InverseTransformPoint(new Vector3(surface.center.x, surface.max.y, surface.center.z)).y;
            for (int i = 0; i < count; i++)
            {
                Ingredient ingredient = cake.contents[i];
                float bearing = 2f * Mathf.PI * i / count;
                float spacing = count == 1 ? 0f : count == 2 ? .112f : .133f;
                Vector3 point = folded
                    ? new Vector3(.08f + .055f * Mathf.Sin(bearing), y * .42f, Mathf.Cos(bearing) * spacing)
                    : new Vector3(Mathf.Sin(bearing) * spacing, y * .96f, Mathf.Cos(bearing) * spacing);
                float width = folded ? .22f : count == 1 ? .46f : ingredient == Ingredient.Potato ? .32f : .26f;
                DrawFood(FillingModel(ingredient), root, width, point);
            }
        }
    }
}
