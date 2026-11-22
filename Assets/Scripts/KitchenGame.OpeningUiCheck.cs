
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        IEnumerator RunOpeningUiCheck()
        {
            IEnumerator checks = CheckOpeningUi();
            while (true)
            {
                bool more;
                try { more = checks.MoveNext(); }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    FinishSmoke(false, error.ToString());
                    yield break;
                }
                if (!more) break;
                yield return checks.Current;
            }
            FinishSmoke(true, "Opening menu, settings, selection, shop tablet, three orders, payment, end page and replay use live state.");
        }

        IEnumerator CheckOpeningUi()
        {
            Directory.CreateDirectory(EvidenceDirectory);
            yield return new WaitForSecondsRealtime(.6f);
            KitchenChecks.Require(OpeningUiEnabled && openingMenu && !started && Paused && model.waitingTime == 0f,
                "compiled kitchen opens the menu with the order clock stopped");
            yield return CaptureOpening("开店主菜单.png");
            ClickOpening(openingMenu.transform, "SettingsButton");
            yield return new WaitForSecondsRealtime(.34f);
            ClickOpening(openingMenu.transform, "LightButton");
            ClickOpening(openingMenu.transform, "BgmButton");
            ClickOpening(openingMenu.transform, "VolPlus");
            KitchenChecks.Require(!pref.lightsOn && !pref.bgmOn && pref.musicVolume == 70 &&
                Mathf.Approximately(world.sunLight.intensity, KitchenWorld.SunIntensityOff) &&
                pref.Store.GetInt(LocalSettings.KeyVolume, -1) == 70, "settings page changes live lights, music and saved volume");
            yield return CaptureOpening("开店设置.png");
            ClickOpening(openingMenu.transform, "LightButton");
            ClickOpening(openingMenu.transform, "BgmButton");
            ClickOpening(openingMenu.transform, "BackButton");
            ClickOpening(openingMenu.transform, "StartButton");
            yield return new WaitForSecondsRealtime(.34f);
            var selection = FindOpening(catSelectionView.transform, CatSelectionView.FormalPageNodeName);
            ClickOpening(selection, "Cow");
            KitchenChecks.Require(!FindOpening(selection, "ConfirmButton").GetComponent<Button>().interactable,
                "unbound playable cat cannot substitute the working kitchen character");
            ClickOpening(selection, "OrangeWhite");
            yield return CaptureOpening("开店选猫.png");
            ClickOpening(selection, "ConfirmButton");
            yield return null;
            KitchenChecks.Require(started && PlayerStartsAccepted == 1 && ConfirmedPlayerId == PlayerId.OrangeWhite &&
                world.usingKitchenArt && model.EconomyEnabled && model.At(Spot.BowlShelf).sharedBowl,
                "live Biscuit character, integrated kitchen and newest gameplay enter together");

            tablet.Open();
            RefreshCursor();
            tabletView.Refresh(true);
            yield return new WaitForSecondsRealtime(.35f);
            yield return CaptureOpening("营业平板.png");
            for (int i=0; i<5; i++)
            {
                var tile = tabletView.transform.Find("Frame/Desktop/Tile" + i).GetComponentInChildren<Button>(true);
                KitchenChecks.Require(tile && tile.IsInteractable(), "tablet app tile accepts clicks");
                tile.onClick.Invoke();
                tabletView.Refresh(true);
                KitchenChecks.Require(tablet.Current == TabletState.Apps[i], "tablet opens each real app");
                ClickOpening(tabletView.transform.Find("Frame"), "Back");
                tabletView.Refresh(true);
            }

            tablet.OpenApp(TabletApp.Supply);
            tabletView.Refresh(true);
            var flour = tabletView.transform.Find("Frame/Supply/Row0");
            ClickOpening(flour, "RowPlus");
            tabletView.Refresh(true);
            var supply = tabletView.transform.Find("Frame/Supply");
            int balance = model.balance;
            ClickOpening(supply, "Submit");
            KitchenChecks.Require(model.commerce.BoxWaiting && model.balance == balance - CommerceState.PackPrice,
                "tablet order charges the real balance and queues a box");
            yield return CaptureOpening("营业订货.png");
            KitchenChecks.Require(DispatchUiCommand(M3UiCommand.CloseTablet), "close the live tablet");
            int flourStock = model.flourStock;
            TapArt(Spot.SupplyWindow);
            KitchenChecks.Require(!model.commerce.BoxWaiting && model.flourStock == flourStock + CommerceState.UnitsPerPack(SupplySku.Flour),
                "actual kitchen receives the paid box and replenishes stock");

            foreach (OrderDef order in Orders.All)
            {
                foreach (Ingredient[] ingredients in order.cakes)
                {
                    var plate = new Item(Kind.Plate);
                    var cake = new Item(Kind.FoldedCake);
                    cake.contents.AddRange(ingredients);
                    plate.cakes.Add(cake);
                    model.held = plate;
                    TapArt(Spot.Delivery);
                }
                if (order != Orders.All[2])
                {
                    TapArt(Spot.Delivery);
                    TapArt(Spot.Delivery);
                }
            }
            yield return new WaitForSecondsRealtime(.35f);
            KitchenChecks.Require(CurrentDayPhase == DayPhase.AwaitFinalMoney && endShiftView.FormalPageInstalled &&
                endShiftView.IsVisible && world.PaymentVisual.transform.childCount == 8,
                "last payment uses the real nonblocking end page and eight gold fish");
            yield return CaptureOpening("收工_末款待收.png");
            TapArt(Spot.Delivery);
            yield return new WaitForSecondsRealtime(.35f);
            KitchenChecks.Require(CurrentDayPhase == DayPhase.EndOptions && Paused && model.reviews.Count == 3 && !world.PaymentVisual,
                "collection reaches the settled page with actual reviews and pause");
            yield return CaptureOpening("收工_已结算.png");
            Transform end = FindOpening(endShiftView.transform, EndShiftView.FormalPageNodeName);
            ClickOpening(end, "ReviewsButton");
            tabletView.Refresh(true);
            KitchenChecks.Require(tablet.Current == TabletApp.Reviews && tabletView.ReviewRowCount == 3,
                "end page opens the three real reviews");
            DispatchUiCommand(M3UiCommand.CloseTablet);
            endShiftView.Refresh();
            ClickOpening(end, "RankingButton");
            KitchenChecks.Require(tablet.Current == TabletApp.Ranking && model.ranking == KitchenModel.TopRankingPosition,
                "end page opens the actual ranking");
            DispatchUiCommand(M3UiCommand.CloseTablet);
            endShiftView.Refresh();
            string oldRound = model.reviews.RoundId;
            ClickOpening(end, "ReplayButton");
            KitchenChecks.Require(!started && PlayerSelectionOpen && model.reviews.RoundId != oldRound &&
                model.reviews.Count == 0 && model.moneyOnTable == 0 && pref.musicVolume == 70,
                "replay returns to selection, resets the shift and preserves preferences");
        }

        IEnumerator CaptureOpening(string file)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, file));
            yield return new WaitForSecondsRealtime(.18f);
        }

        static void ClickOpening(Transform root, string name)
        {
            var button = FindOpening(root, name).GetComponent<Button>();
            KitchenChecks.Require(button && button.isActiveAndEnabled && button.IsInteractable(), "clickable UI: " + name);
            button.onClick.Invoke();
        }

        static Transform FindOpening(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name && child.gameObject.activeInHierarchy) return child;
            throw new InvalidOperationException("Missing visible UI control: " + name);
        }
    }
}
