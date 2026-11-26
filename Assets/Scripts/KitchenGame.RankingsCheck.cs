using System;
using System.Collections;
using System.Linq;
using NiniUI.RankingsPullTabs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int rankingChecks;
        void RankRequire(bool value, string message)
        {
            KitchenChecks.Require(value, message); rankingChecks++; Debug.Log("RANKINGS_UI_CHECK " + message);
        }
        static float RankBottom(RectTransform rect) { var corners = new Vector3[4]; rect.GetWorldCorners(corners); return corners[0].y; }
        IEnumerator CheckRankingsVisuals()
        {
            // Visual-only fixtures: business integration already passed separately.
            // Render the existing canvas directly so minimized test windows cannot
            // produce black evidence images. The production UI is unchanged.
            var source = new BusinessSaveStore("D:/用户文件/Desktop/三教杯/outputs/美食大赛UI接入检查_20261124");
            if (!source.TryRead(out var closing, out var reason)) throw new Exception(reason);
            ApplyRestoredBusiness(KitchenModel.RestoreBusiness(closing, settings), closing);
            model.shop.shopName = "小猫厨房"; model.shop.ownerName = "排行核对";
            model.Business.data.registered = false; model.Business.data.affection = "0";
            model.Business.data.lastSatisfaction = model.Business.data.lastWealth = "N"; model.balance = 180;
            tablet.OpenApp(TabletApp.Ranking); rankingsUi.Sync(); yield return null;
            rankingsUi.Page.Switch(RankBoard.Money); yield return null;
            yield return CaptureRankingCanvas("01_财富榜_未上榜_1440.png");
            tablet.Close(); rankingsUi.Sync();
            model.Business.data.registered = true; model.Business.data.affection = "30"; model.balance = 480;
            model.Business.data.lastSatisfaction = model.Business.data.lastWealth = "999";
            tablet.OpenApp(TabletApp.Ranking); rankingsUi.Sync(); rankingsUi.Page.Switch(RankBoard.Money); yield return null;
            yield return CaptureRankingCanvas("02_首日999_实际余额.png");
            tablet.Close(); rankingsUi.Sync(); model.dayRuntime.dayIndex = 2; model.Business.data.affection = "1500"; model.Business.data.lastSatisfaction = "1";
            tablet.OpenApp(TabletApp.Ranking); rankingsUi.Sync(); yield return null;
            yield return CaptureRankingCanvas("03_满意度第一名.png");
            System.IO.File.WriteAllText(System.IO.Path.Combine(EvidenceDirectory, "画面核对.txt"), "PASS three focused UI renders: N, first registered 999 with actual cash, and player occupying one top-ten slot.");
        }
        IEnumerator CaptureRankingCanvas(string file)
        {
            yield return null;
            var canvas = rankingsUi.Page.GetComponentInParent<Canvas>();
            var mode = canvas.renderMode; var oldCamera = canvas.worldCamera; float distance = canvas.planeDistance;
            var cameraObject = new GameObject("排行榜画面检查相机"); var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false; camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white; camera.nearClipPlane = .1f; camera.farClipPlane = 10;
            int width = 1440, height = 900;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var prior = RenderTexture.active; Texture2D photo = null;
            var children = canvas.GetComponentsInChildren<Transform>(true); var layers = children.Select(t => t.gameObject.layer).ToArray();
            try
            {
                foreach (var child in children) child.gameObject.layer = 5;
                camera.cullingMask = 1 << 5; camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases(); rankingsUi.Sync(); Canvas.ForceUpdateCanvases();
                camera.Render(); RenderTexture.active = target;
                photo = new Texture2D(width, height, TextureFormat.RGB24, false);
                photo.ReadPixels(new Rect(0, 0, width, height), 0, 0); photo.Apply();
                int ink = photo.GetPixels32().Count(p => p.r < 200 && p.g < 180 && p.b < 160);
                if (ink < 1000 || ink > width * height / 2) throw new Exception("Ranking render is empty or black: " + file);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(EvidenceDirectory, file), photo.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = mode; canvas.worldCamera = oldCamera; canvas.planeDistance = distance;
                for (int i = 0; i < children.Length; i++) if (children[i]) children[i].gameObject.layer = layers[i];
                RenderTexture.active = prior; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
                if (photo) Destroy(photo); Destroy(cameraObject); Canvas.ForceUpdateCanvases(); rankingsUi.Sync();
            }
        }
        IEnumerator OpenRankingsForCheck()
        {
            tablet.Open(); RefreshCursor(); yield return new WaitForSecondsRealtime(.12f);
            ClickTabletControl(4); yield return new WaitForSecondsRealtime(.4f);
            RankRequire(rankingsUi.IsVisible && tablet.Current == TabletApp.Ranking, "real tablet competition entry opens the delivered page");
        }
        IEnumerator CheckRankingsUi()
        {
            // Changing the native surface size also enables rendering in hidden
            // automated players; otherwise early screenshots can be black.
            Screen.SetResolution(1280, 720, false); yield return new WaitForSecondsRealtime(.15f);
            Screen.SetResolution(1440, 900, false); yield return new WaitForSecondsRealtime(.25f);
            yield return new WaitForSecondsRealtime(.6f);
            RankRequire(rankingsUi && !rankingsUi.IsVisible, "ranking page stays absent during title and cat selection");
            openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.6f);
            fishOpening.Page.PlayerName.text = "排行核对"; fishOpening.Page.ShopName.text = "小猫厨房"; fishOpening.Page.Confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.5f);
            firstDay.TryConfirmNames("排行核对", "小猫厨房", out _); firstDay.ObserveMovement(.6f, 20);
            model.shop.shopName = "小猫厨房"; model.shop.ownerName = "排行核对";
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(ArtistTutorialBridge).GetField("openingDone", flags).SetValue(artistTutorial, true);
            typeof(ArtistTutorialBridge).GetField("introPracticeRead", flags).SetValue(artistTutorial, true);
            TutorialSkipConfirmed(); artistTutorial.Sync();
            string beforeOpen = JsonUtility.ToJson(model.Business.data);
            yield return OpenRankingsForCheck();
            var page = rankingsUi.Page;
            RankRequire(page.Board == RankBoard.Affection && page.Mine.Record.rank == "N" && page.Mine.Record.value == "0", "new run defaults to satisfaction N with actual zero affection");
            RankRequire(page.Rows.Count == 10 && page.Rows.All(r => !r.Record.player) && page.Mine.Record.name.Contains(ShopDisplayName), "ten existing NPC shops and one fixed actual shop name");
            RankRequire(!tabletView.Frame.Find(TabletLayout.TabletUi.RankingPage) && !tabletView.Frame.gameObject.activeInHierarchy && !tabletDesktop.page.gameObject.activeInHierarchy, "legacy fixed-ranking page is removed and does not sit behind artist page");
            RankRequire(Paused && !artistTutorial.Adapter.page.gameObject.activeInHierarchy, "competition uses tablet pause and hides tutorial input layers");
            float bottomA = RankBottom(page.affectionTab.visualTarget), bottomM = RankBottom(page.moneyTab.visualTarget);
            RankRequire(page.affectionTab.visualTarget.rect.height == 170 && page.moneyTab.visualTarget.rect.height == 130 && Mathf.Abs(bottomA - bottomM) < .1f, "default title pulls upwards forty while bottom edges remain aligned");
            ExecuteEvents.Execute(page.moneyTab.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(.15f);
            RankRequire(page.moneyTab.visualTarget.localScale == Vector3.one && page.moneyTab.visualTarget.rect.height == 130, "title hover does not enlarge the frame or text");
            ClickCookingHud(page.moneyTab.Button);
            RankRequire(page.Board == RankBoard.Money && page.moneyTab.visualTarget.rect.height == 170 && page.affectionTab.visualTarget.rect.height == 130 && Mathf.Abs(RankBottom(page.moneyTab.visualTarget) - bottomM) < .1f, "pointer click immediately switches board and pulls only its title");
            RankRequire(page.Mine.Record.value == "200" && page.Mine.Record.rank == "N", "wealth reads current cash including initial two hundred before registration");
            ExecuteEvents.Execute(page.lockedTab.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(page.lockedTab.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(.15f);
            RankRequire(page.Board == RankBoard.Money && page.lockedTab.visualTarget.localScale == Vector3.one, "third title remains locked without hover enlargement");
            RankRequire(JsonUtility.ToJson(model.Business.data) == beforeOpen, "opening and switching titles do not change cash, affection, NPCs or registration");
            model.Business.TryCash("ranking-only-debit", -20, "测试扣款"); yield return null; yield return null;
            RankRequire(page.Mine.Record.value == "180" && model.Business.data.affection == "0", "open wealth page follows absolute cash debit without adding it a second time");
            page.scroll.verticalNormalizedPosition = 0; yield return null;
            RankRequire(page.scroll.content.anchoredPosition.y > 0 && !page.Mine.transform.IsChildOf(page.scroll.content), "NPC list scrolls while own row stays outside the scrolling region");
            yield return CaptureOpening("01_财富榜_未上榜_1440.png");
            int renders = page.RenderCount; yield return new WaitForSecondsRealtime(.15f);
            RankRequire(page.RenderCount == renders, "unchanged game values do not continuously rebuild the page");
            ClickCookingHud(page.back.Button); yield return new WaitForSecondsRealtime(.3f);
            RankRequire(!rankingsUi.IsVisible && tablet.IsOpen && tablet.Current == TabletApp.Desktop && tabletDesktop.page.gameObject.activeInHierarchy, "artist back button returns to tablet desktop");
            tablet.Close(); rankingsUi.Sync();

            foreach (var ingredient in Ingredients.All) if (ingredient.id != Ingredient.Potato) model.commerce.TryUnlock(ingredient.id, out _);
            model.commerce.TrySubmitOrder(new[] { new CartLine(SupplySku.Ham, 1), new CartLine(SupplySku.Floss, 1), new CartLine(SupplySku.Strawberry, 1), new CartLine(SupplySku.Cream, 1), new CartLine(SupplySku.Chocolate, 1) }, out _);
            model.held = null; model.commerce.TryReceiveBox(out _);
            RankRequire(TryOpenDoor(), "first actual business opens before ranking registration");
            foreach (var order in model.book.orders.ToArray())
            {
                model.WaitingForCustomer = false;
                foreach (var recipe in order.cakes)
                {
                    model.flourStock--;
                    foreach (var ingredient in recipe) { if (IntroduceAndFridgeContract.IsCold(ingredient)) model.coldStock[ingredient]--; else model.shelfStock[ingredient]--; }
                    var cake = new Item(Kind.FoldedCake); cake.contents.AddRange(recipe); var plate = new Item(Kind.Plate); plate.cakes.Add(cake); model.held = plate;
                    RankRequire(model.Press(Spot.Delivery), "real complete-order facts reach ranking ledger " + order.id);
                }
                model.AdvanceCustomerAfterServing();
            }
            RankRequire(!model.Business.data.registered && model.Business.data.affection == "30", "handing over all four cakes changes affection once per whole order but does not register before cash is collected");
            while (model.moneyOnTable > 0) model.Press(Spot.Delivery);
            TickBusinessPersistence();
            RankRequire(model.Business.Closed && model.balance == 480, "real paid day and single daily fee precede first registration");
            RankRequire(OpenEndRanking(), "completed-day ranking shortcut reaches competition");
            rankingsUi.Sync(); yield return new WaitForSecondsRealtime(.1f);
            RankRequire(page.Mine.flip.Busy && page.Mine.Record.rank == "999" && model.Business.data.lastSatisfaction == "N", "first registration animates N to 999 without prematurely acknowledging display");
            tablet.Back(); rankingsUi.Sync(); yield return new WaitForSecondsRealtime(.7f);
            RankRequire(model.Business.data.lastSatisfaction == "N" && !page.Mine.flip.Busy, "closing during a flip cancels it without advancing saved display metadata");
            tablet.OpenApp(TabletApp.Ranking); rankingsUi.Sync(); Time.timeScale = 0;
            yield return new WaitForSecondsRealtime(.8f); Time.timeScale = 1; TickBusinessPersistence();
            RankRequire(model.Business.data.lastSatisfaction == "999" && !page.Mine.flip.Busy && page.Mine.number.Value == "999", "flip finishes while gameplay is paused and then acknowledges satisfaction only");
            RankRequire(businessSaves.TryRead(out var displayed, out _) && displayed.rules.lastSatisfaction == "999" && displayed.rules.lastWealth == "N", "completed animation is stored in the existing atomic closing checkpoint per board");
            ClickCookingHud(page.moneyTab.Button); yield return new WaitForSecondsRealtime(.8f); TickBusinessPersistence();
            RankRequire(model.Business.data.lastWealth == "999" && page.Mine.Record.value == model.balance.ToString(), "wealth gets its own animation memory and actual post-fee cash");
            yield return CaptureOpening("02_首日999_实际余额.png");
            string npc = string.Join(";", model.Business.data.competitors.Select(n => n.id + ":" + n.satisfaction + ":" + n.wealth));
            ClickCookingHud(page.back.Button); yield return new WaitForSecondsRealtime(.3f);
            RankRequire(tabletDesktop.page.gameObject.activeInHierarchy, "return to desktop also works from the completed-day shortcut");
            tablet.Close(); rankingsUi.Sync();
            RankRequire(TryContinueBusiness(out _), "restoring the same closing checkpoint uses the saved ranking data");
            tablet.OpenApp(TabletApp.Ranking); rankingsUi.Sync(); yield return new WaitForSecondsRealtime(.15f);
            RankRequire(!page.Mine.flip.Busy && page.Mine.number.Value == "999" && string.Join(";", model.Business.data.competitors.Select(n => n.id + ":" + n.satisfaction + ":" + n.wealth)) == npc, "load and reopen neither replay completed flip nor redraw NPC values");
            tablet.Close(); rankingsUi.Sync(); RankRequire(TryStartNextDay(), "next-day competition follows the existing day transition");
            model.Business.data.affection = "1500"; model.Business.data.lastSatisfaction = "999";
            yield return OpenRankingsForCheck(); yield return new WaitForSecondsRealtime(.8f);
            RankRequire(page.Mine.Record.rank == "1" && page.Rows.Count(r => r.Record.player) == 1 && page.Rows.Count == 10, "player takes exactly one real top-ten slot and keeps its fixed row");
            RankRequire(page.Rows[0].Record.player && page.Mine.Record.value == "1500", "top-ten player and fixed row show the same authoritative value");
            yield return CaptureOpening("03_满意度第一名.png");
            tablet.Close(); rankingsUi.Sync(); model.Business.data.affection = "-1000000000000000000000000000000";
            tablet.OpenApp(TabletApp.Ranking); rankingsUi.Sync(); yield return new WaitForSecondsRealtime(.8f); Canvas.ForceUpdateCanvases();
            RankRequire(page.Mine.Record.value.StartsWith("-") && page.Mine.number.Value == model.Business.RankText(BusinessBoard.Satisfaction) && !page.Mine.number.Value.Contains("+"), "negative extended affection and complete large rank come from the business ledger without truncation");
            RankRequire(page.Mine.number.InkVertices.Count > 0 && page.Mine.number.InkBounds.center.sqrMagnitude < .01f && page.Mine.number.InkVertices.All(p => p.magnitude <= page.Mine.number.rectTransform.rect.width / 2), "long rank stays centered and entirely inside the circular badge");
            Screen.SetResolution(1280, 720, false); yield return new WaitForSecondsRealtime(.35f);
            yield return CaptureOpening("04_长名次与负好感_1280.png");
            Screen.SetResolution(1920, 1080, false); yield return new WaitForSecondsRealtime(.35f);
            yield return CaptureOpening("05_美食大赛_1920.png");
            tablet.Close(); rankingsUi.Sync();
            RankRequire(!rankingsUi.IsVisible && !page.Mine.flip.Busy, "Tab-style close cancels page and animation ownership");
            System.IO.File.WriteAllText(System.IO.Path.Combine(EvidenceDirectory, "排行榜接入检查.txt"), "PASS " + rankingChecks + " focused ranking UI and business integration checks. No unrelated suites rerun.");
        }
    }
}
