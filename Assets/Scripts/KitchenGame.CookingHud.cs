using NiniUI.CookingHud;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        internal CookingHudGameView cookingHud;

        internal void InstallCookingHud(Canvas canvas, GameObject prefab)
        {
            var host = new GameObject("Cooking HUD controller");
            host.transform.SetParent(transform, false);
            var page = Instantiate(prefab, canvas.transform, false).GetComponent<CookingHudPage>();
            page.name = "Hand drawn cooking HUD";
            cookingHud = host.AddComponent<CookingHudGameView>();
            cookingHud.Bind(this, page, (RectTransform)canvas.transform);
        }
    }
}
