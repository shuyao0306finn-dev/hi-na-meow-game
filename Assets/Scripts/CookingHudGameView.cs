using System;
using System.Collections.Generic;
using NiniUI.CookingHud;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public sealed class CookingHudGameView : MonoBehaviour
    {
        KitchenGame game;
        RectTransform canvas, rect;
        GameObject aim;
        public CookingHudPage Page { get; private set; }
        public CookingHudSnapshot Snapshot { get; private set; }

        internal void Bind(KitchenGame owner, CookingHudPage page, RectTransform canvasRect)
        {
            game = owner; Page = page; canvas = canvasRect;
            rect = (RectTransform)page.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1920f, 1080f);
            // The reticle belongs to the new HUD; no legacy HUD prefab is required.
            aim = new GameObject("Cooking HUD aim dot", typeof(RectTransform), typeof(Image));
            var aimRect = (RectTransform)aim.transform;
            aimRect.SetParent(canvas, false);
            aimRect.anchorMin = aimRect.anchorMax = aimRect.pivot = Vector2.one * .5f;
            aimRect.anchoredPosition = Vector2.zero;
            aimRect.sizeDelta = new Vector2(6f, 6f);
            aim.GetComponent<Image>().color = new Color(1f, .98f, .9f);
            aim.GetComponent<Image>().raycastTarget = false;
            aim.layer = LayerMask.NameToLayer("UI");
            page.onPhoneRequested.AddListener(Phone);
            page.onPhotoRequested.AddListener(Photo);
            Refresh();
        }

        void OnDestroy()
        {
            if (!Page) return;
            Page.onPhoneRequested.RemoveListener(Phone);
            Page.onPhotoRequested.RemoveListener(Photo);
            if (aim) Destroy(aim);
        }

        bool CanUse => game && game.started && !game.menuOpen && !game.M3ModalOpen && !game.tablet.IsOpen && !game.FirstDayModalOpen;

        void Phone()
        {
            if (!CanUse) return;
            game.tablet.Open();
            game.RefreshCursor();
        }

        void Photo()
        {
            if (!CanUse || !game.tabletPhotos) return;
            // Acquire the existing tablet pause in the same click, before opening photography.
            game.tablet.Open();
            game.tabletPhotos.OpenCamera();
            game.RefreshCursor();
        }

        void LateUpdate() => Refresh();

        public void Refresh()
        {
            if (!game || game.model == null || !Page) return;
            Snapshot = ReadSnapshot(game);
            bool show = !game.ColdStorageOpen && game.started && !game.PlayerSelectionOpen && !game.menuOpen && !game.tablet.IsOpen && !game.M3ModalOpen && !game.FirstDayModalOpen;
            if (Page.gameObject.activeSelf != show) Page.gameObject.SetActive(show);
            aim.SetActive(show && game.ReadHudState().interactionVisible);
            rect.localScale = Vector3.one * Mathf.Min(canvas.rect.width / 1920f, canvas.rect.height / 1080f);
            Page.Apply(Snapshot);
        }

        static CookingHudSnapshot ReadSnapshot(KitchenGame game)
        {
            var model = game.model;
            var order = model.Order;
            var state = new CookingHudSnapshot
            {
                day = model.BusinessDay, balance = model.balance,
                completedCustomers = model.book.index, totalCustomers = model.book.orders.Length,
                paused = game.Paused, phoneAvailable = game.started && !game.menuOpen && !game.M3ModalOpen && !game.tablet.IsOpen,
                photoAvailable = game.started && !game.menuOpen && !game.M3ModalOpen && !game.tablet.IsOpen && game.tabletPhotos,
                phase = HudOrderPhase.None,
            };
            if (!game.started || !game.BusinessOpen || model.WaitingForCustomer || model.settled || model.AllOrdersDone || order == null) return state;
            if (order.CakeCount > 2) throw new InvalidOperationException("HUD supports at most two plates per order");
            state.phase = model.served ? HudOrderPhase.AwaitPayment :
                model.PendingDeliveredPlateCount > 0 ? HudOrderPhase.Partial : HudOrderPhase.Waiting;
            state.customerName = order.customer;
            state.customerId = order.customer == "周一困" ? "monday" : order.customer == "甄会烙" ? "zhen" : order.customer == "米吃饱" ? "mi" : "";
            state.orderId = order.id;
            state.waitLimit = order.waitSeconds;
            state.elapsedWait = model.waitingTime;
            state.visitCount = 1;
            foreach (var review in model.reviews.Entries)
                if (review.customerName == order.customer && review.orderId != order.id) state.visitCount++;
            var delivered = new bool[order.CakeCount];
            for (int i = 0; i < model.PendingDeliveredPlateCount; i++)
            {
                var ingredients = model.PendingDeliveredIngredients(i);
                int match = -1;
                for (int j = 0; j < order.CakeCount; j++)
                    if (!delivered[j] && SameIngredients(ingredients, order.cakes[j])) { match = j; break; }
                // Incorrect food is still physically delivered under the existing scoring rules.
                if (match < 0) match = Array.FindIndex(delivered, value => !value);
                if (match >= 0) delivered[match] = true;
            }
            state.plates = new HudPlate[order.CakeCount];
            for (int row = 0; row < order.CakeCount; row++)
            {
                var needs = new List<HudNeed>();
                foreach (var ingredient in order.cakes[row])
                {
                    var key = Map(ingredient);
                    int found = needs.FindIndex(need => need.ingredient == key);
                    if (found < 0) needs.Add(new HudNeed(key));
                    else { var need = needs[found]; need.count++; needs[found] = need; }
                }
                if (needs.Count > 3) throw new InvalidOperationException("HUD supports at most three distinct fillings per plate");
                state.plates[row] = new HudPlate { ingredients = needs.ToArray(), delivered = model.served || delivered[row] };
            }
            return state;
        }

        static bool SameIngredients(Ingredient[] actual, Ingredient[] expected)
        {
            if (actual.Length != expected.Length) return false;
            var used = new bool[expected.Length];
            foreach (var ingredient in actual)
            {
                int found = -1;
                for (int i = 0; i < expected.Length; i++)
                    if (!used[i] && expected[i] == ingredient) { found = i; break; }
                if (found < 0) return false;
                used[found] = true;
            }
            return true;
        }

        static HudIngredient Map(Ingredient value)
        {
            switch (value)
            {
                case Ingredient.Potato: return HudIngredient.Potato;
                case Ingredient.Ham: return HudIngredient.Ham;
                case Ingredient.Floss: return HudIngredient.Floss;
                case Ingredient.Strawberry: return HudIngredient.Strawberry;
                case Ingredient.Cream: return HudIngredient.Cream;
                case Ingredient.Chocolate: return HudIngredient.Chocolate;
                default: throw new ArgumentOutOfRangeException(nameof(value));
            }
        }
    }
}
