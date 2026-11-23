using System;
using System.Collections;
using System.Collections.Generic;
using NiniUI.CookingHud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        bool cookingHudCheck;

        IEnumerator RunCookingHudCheck()
        {
            var check = CheckCookingHud();
            while (true)
            {
                bool more;
                try { more = check.MoveNext(); }
                catch (Exception error) { Debug.LogException(error); FinishSmoke(false, error.ToString()); yield break; }
                if (!more) break;
                yield return check.Current;
            }
            FinishSmoke(true, Array.IndexOf(Environment.GetCommandLineArgs(), "-selection-ui-only") >= 0
                ? "Selection transition only: no legacy HUD instance; new HUD appears after selection."
                : Array.IndexOf(Environment.GetCommandLineArgs(), "-hud-position-only") >= 0
                ? "HUD top alignment preview captured for visual review only."
                : "Cooking HUD only: live order layouts, split-plate delivery, order clock display, progress, balance, phone/photo routing and modal visibility.");
        }

        IEnumerator CheckCookingHud()
        {
            System.IO.Directory.CreateDirectory(EvidenceDirectory);
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(cookingHud && !cookingHud.Page.gameObject.activeSelf, "HUD hidden before business begins");
            ShowOpeningSelection();
            yield return null;
            bool selectionOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-selection-ui-only") >= 0;
            if (selectionOnly)
            {
                yield return new WaitForSecondsRealtime(.2f);
                KitchenChecks.Require(FindObjectsOfType<HudView>(true).Length == 0 && !hudView &&
                    !cookingHud.Page.gameObject.activeInHierarchy && !tabletDesktop.page.gameObject.activeInHierarchy,
                    "selection contains no legacy HUD object and no business or tablet UI");
                yield return CaptureOpening("选猫界面_无旧HUD.png");
            }
            fishOpening.Page.PlayerName.text = "HUD核对";
            fishOpening.Page.ShopName.text = "界面试玩";
            fishOpening.Page.Confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.4f);
            KitchenChecks.Require(started, "HUD check begins a live isolated first day");
            KitchenChecks.Require(CurrentDayPhase == DayPhase.PreOpen && model.waitingTime == 0f,
                "HUD check starts in pre-open");
            KitchenChecks.Require(TryOpenDoor() && CurrentDayPhase == DayPhase.Playing,
                "HUD check opens the door before reading the first order");
            yield return null;
            if (selectionOnly)
            {
                KitchenChecks.Require(cookingHud.Page.gameObject.activeInHierarchy && FindObjectsOfType<HudView>(true).Length == 0,
                    "confirmed selection displays only the new cooking HUD");
                yield return CaptureOpening("确认选猫后_新HUD.png");
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-hud-position-only") >= 0)
            {
                yield return CaptureOpening("主界面_顶部对齐.png");
                yield break;
            }
            var page = cookingHud.Page;
            cookingHud.Refresh();
            KitchenChecks.Require(page.customerText.text == "周一困" && page.avatar.sprite.name == "Monday" &&
                page.rowRoots[0].activeSelf && !page.rowRoots[1].activeSelf &&
                page.icons[0].sprite == page.ingredientSprites[(int)HudIngredient.Potato] && page.counts[0].text == "×1",
                "first order uses its actual customer, portrait and potato sprite");
            KitchenChecks.Require(!hudView && FindObjectsOfType<HudView>(true).Length == 0,
                "production has no legacy HUD instance");
            KitchenChecks.Require(page.clockText.text == DateTime.Now.ToString("HH:mm") && page.balanceText.text == model.balance.ToString(),
                "HUD reads local real clock and the actual balance");
            yield return CaptureOpening("主界面_首单_1440x900.png");
            model.waitingTime = model.Order.waitSeconds * .5f;
            cookingHud.Refresh();
            KitchenChecks.Require(Mathf.Abs(page.RemainingRatio - .5f) < .001f, "ring reads the actual half-used order time");
            model.waitingTime = model.Order.waitSeconds;
            cookingHud.Refresh();
            KitchenChecks.Require(page.timerText.text == "宽裕", "exact wait threshold preserves the configured boundary");
            model.waitingTime += .1f;
            cookingHud.Refresh();
            KitchenChecks.Require(page.timerText.text == "久等" && page.orderRoot.activeSelf && page.RemainingRatio == 0,
                "late order remains visible with an empty ring");
            yield return CaptureOpening("主界面_久等.png");
            model.waitingTime = 0;
            cookingHud.Refresh();

            ClickCookingHud(page.phoneButton);
            KitchenChecks.Require(tablet.IsOpen && Paused, "HUD phone acquires tablet pause on the click");
            yield return new WaitForSecondsRealtime(.35f);
            KitchenChecks.Require(!page.gameObject.activeSelf && tabletDesktop.page.gameObject.activeInHierarchy,
                "new HUD yields to the existing hand drawn tablet");
            tablet.Close(); RefreshCursor();
            yield return null;
            ClickCookingHud(page.photoButton);
            KitchenChecks.Require(tablet.IsOpen && Paused && tabletPhotos.IsOpen, "HUD photo routes immediately to the real free camera");
            yield return new WaitForSecondsRealtime(.3f);
            KitchenChecks.Require(!page.gameObject.activeSelf, "camera framing is clear of the new HUD");
            tabletPhotos.Close(); tablet.Close(); RefreshCursor();
            yield return null;

            DeliverHudPlate(model.Order.cakes[0]);
            cookingHud.Refresh();
            KitchenChecks.Require(page.timerText.text == "待收款" && cookingHud.Snapshot.plates[0].delivered && page.BusinessTarget == 0,
                "delivery keeps the order visible until its payment is actually collected");
            yield return CaptureOpening("主界面_待收款.png");
            model.Press(Spot.Delivery);
            cookingHud.Refresh();
            KitchenChecks.Require(!page.orderRoot.activeSelf && Mathf.Abs(page.BusinessTarget - 1f / 3f) < .001f &&
                page.balanceText.text == model.balance.ToString(), "collected first customer advances progress without leaking the next order");
            model.Press(Spot.Delivery);
            cookingHud.Refresh();
            KitchenChecks.Require(page.customerText.text == "甄会烙" && cookingHud.Snapshot.plates[0].ingredients.Length == 3 &&
                page.slots[0].activeSelf && page.slots[1].activeSelf && page.slots[2].activeSelf && !page.rowRoots[1].activeSelf,
                "second order shows all three actual fillings on one plate");
            Screen.SetResolution(1920, 1080, false);
            yield return new WaitForSecondsRealtime(.3f);
            yield return CaptureOpening("主界面_三拼_1920x1080.png");
            DeliverHudPlate(model.Order.cakes[0]);
            model.Press(Spot.Delivery); model.Press(Spot.Delivery);
            cookingHud.Refresh();
            KitchenChecks.Require(page.customerText.text == "米吃饱" && page.rowRoots[0].activeSelf && page.rowRoots[1].activeSelf &&
                cookingHud.Snapshot.plates[0].ingredients[0].ingredient == HudIngredient.Strawberry &&
                cookingHud.Snapshot.plates[1].ingredients[0].ingredient == HudIngredient.Chocolate,
                "third order retains two separate recipe rows");
            Screen.SetResolution(1280, 720, false);
            yield return new WaitForSecondsRealtime(.3f);
            yield return CaptureOpening("主界面_双盘_1280x720.png");
            DeliverHudPlate(model.Order.cakes[1]);
            cookingHud.Refresh();
            KitchenChecks.Require(cookingHud.Snapshot.phase == HudOrderPhase.Partial && !cookingHud.Snapshot.plates[0].delivered &&
                cookingHud.Snapshot.plates[1].delivered && page.rowLabels[1].text.Contains("已交付") &&
                !page.rowLabels[0].text.Contains("已交付") && page.timerText.text != "待收款",
                "delivering chocolate first marks only the matching second row, preserving the incomplete order");
            yield return CaptureOpening("主界面_已交巧克力盘.png");
            DeliverHudPlate(model.Order.cakes[0]);
            cookingHud.Refresh();
            KitchenChecks.Require(page.timerText.text == "待收款" && cookingHud.Snapshot.plates[0].delivered && cookingHud.Snapshot.plates[1].delivered,
                "both delivered plates switch the HUD to awaiting payment");
            model.Press(Spot.Delivery);
            cookingHud.Refresh();
            KitchenChecks.Require(page.BusinessTarget == 1f && cookingHud.Snapshot.completedCustomers == 3 &&
                cookingHud.Snapshot.phase == HudOrderPhase.None, "final collection completes the actual daily reception progress");
        }

        void DeliverHudPlate(Ingredient[] ingredients)
        {
            var cake = new Item(Kind.FoldedCake);
            cake.contents.AddRange(ingredients);
            var plate = new Item(Kind.Plate); plate.cakes.Add(cake); model.held = plate;
            KitchenChecks.Require(model.Press(Spot.Delivery), "HUD fixture records a real plate delivery");
            RefreshVisuals(true);
        }

        static void ClickCookingHud(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current) {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
            KitchenChecks.Require(button.isActiveAndEnabled && button.IsInteractable() && hits.Count > 0 &&
                (hits[0].gameObject == button.gameObject || hits[0].gameObject.transform.IsChildOf(button.transform)),
                "real pointer reaches HUD button " + button.name);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
