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
                case Spot.ChocolateShelf: name = "Chocolate stock"; break;
                case Spot.StrawberryShelf: name = "Strawberry stock"; break;
                case Spot.CreamShelf: name = "Cream stock"; break;
                default: return null;
            }
            return station.binding.transform.parent.Find(name);
        }

        void DrawFood(string asset, Transform parent, float width, Vector3 position)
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
                float spacing = count == 1 ? 0f : count == 2 ? .095f : .125f;
                Vector3 point = folded
                    ? new Vector3(.08f + .055f * Mathf.Sin(bearing), y * .42f, Mathf.Cos(bearing) * spacing)
                    : new Vector3(Mathf.Sin(bearing) * spacing, y * .96f, Mathf.Cos(bearing) * spacing);
                DrawFood(FillingModel(ingredient), root, count == 1 && !folded ? .25f : .16f, point);
            }
        }
    }
}
