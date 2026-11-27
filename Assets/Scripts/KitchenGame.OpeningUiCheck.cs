
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using NiniUI.Integration;
using NiniUI.Ordering;
using UnityEngine.EventSystems;
using System.Collections.Generic;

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

        Vector3 DoorStandingSpot()
        {
            Vector3 door = world.door.transform.position;
            Vector3 inward = world.SpawnPosition - door;
            inward.y = 0f;
            if (inward.sqrMagnitude < .01f) inward = -world.door.transform.forward;
            return door + inward.normalized * 1.25f;
        }

        IEnumerator CheckOpeningUi()
        {
            Directory.CreateDirectory(EvidenceDirectory);
            yield return new WaitForSecondsRealtime(.6f);
            KitchenChecks.Require(OpeningUiEnabled && openingMenu && !started && Paused && model.waitingTime == 0f,
                "compiled kitchen opens the menu with the order clock stopped");
            var menu = openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true);
            foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(1440,900), new Vector2Int(1280,720) })
            {
                Screen.SetResolution(size.x, size.y, false);
                yield return new WaitForSecondsRealtime(.3f);
                yield return CaptureOpening("开店主菜单_" + size.x + "x" + size.y + ".png");
            }
            int requested = menu.CompletedClicks;
            ClickOpening(openingMenu.transform, "SettingsButton");
            menu.settingsButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.08f);
            KitchenChecks.Require(menu.IsAnimating && !PlayerSelectionOpen,
                "settings click animates before the business transition");
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(menu.CompletedClicks == requested + 1,
                "repeated settings clicks send a single request");
            var settings = settingsUi != null ? settingsUi.page : null;
            KitchenChecks.Require(settings != null && settings.gameObject.activeInHierarchy,
                "hand-drawn settings page opens");
            settings.lightsButton.onClick.Invoke();
            settings.soundButton.onClick.Invoke();
            settings.volumeSlider.value = 70f;
            yield return new WaitForSecondsRealtime(.15f);
            KitchenChecks.Require(!pref.lightsOn && !SettingsMasterAudio.Enabled && SettingsMasterAudio.Volume == 70 &&
                Mathf.Approximately(world.sunLight.intensity, KitchenWorld.SunIntensityOff) &&
                pref.Store.GetInt(SettingsMasterAudio.VolumeKey, -1) == 70,
                "hand-drawn settings page changes live lights, master sound and saved volume");
            yield return CaptureOpening("开店设置.png");
            settings.lightsButton.onClick.Invoke();
            settings.soundButton.onClick.Invoke();
            settings.backButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.55f);
            KitchenChecks.Require(!settings.gameObject.activeInHierarchy, "settings back closes the hand-drawn page");
            ClickOpening(openingMenu.transform, "OpenBusinessButton");
            menu.openBusinessButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.08f);
            KitchenChecks.Require(!PlayerSelectionOpen && menu.IsAnimating, "opening waits for the button animation");
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(PlayerSelectionOpen && menu.CompletedClicks == requested + 2,
                "the finished opening animation enters cat selection exactly once");
            var selection = fishOpening.Page;
            KitchenChecks.Require(!selection.Confirm.interactable, "blank names prevent opening");
            selection.PlayerName.text = "测试老板";
            selection.ShopName.text = "鱼鱼";
            for (int i = 0; i < 4; i++)
            {
                selection.CardButtons[i].onClick.Invoke();
                yield return new WaitForSecondsRealtime(.3f);
                KitchenChecks.Require((int)SelectedFishCat == i, "artist cat identity retained: " + i);
                for (int cardIndex = 0; cardIndex < selection.CardEffects.Length; cardIndex++)
                {
                    bool chosen = cardIndex == i;
                    NiniUI.FishSpineButton cardEffect = selection.CardButtons[cardIndex].GetComponent<NiniUI.FishSpineButton>();
                    GameObject selectedMark = cardEffect != null ? cardEffect.selectionMark : null;
                    KitchenChecks.Require(selectedMark != null && selectedMark.activeSelf == chosen,
                        "only selected hand-drawn card displays its check mark; card=" + cardIndex +
                        " chosen=" + chosen + " markFound=" + (selectedMark != null) +
                        " active=" + (selectedMark != null && selectedMark.activeSelf));
                }
            }
            foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(1280,720), new Vector2Int(1440,900) })
            {
                Screen.SetResolution(size.x, size.y, false);
                yield return new WaitForSecondsRealtime(.3f);
                yield return CaptureOpening("妮妮选猫_" + size.x + "x" + size.y + ".png");
            }
            selection.Confirm.onClick.Invoke();
            selection.Confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.5f);
            KitchenChecks.Require(ConfirmedFishCat == FishCatChoice.Siamese && PlayerDisplayName == "测试老板" &&
                ShopDisplayName == "鱼鱼" && selection.CompletedClicks == 1,
                "animated opening passes chosen identity and names exactly once; confirmed=" + ConfirmedFishCat +
                " player=" + PlayerDisplayName + " shop=" + ShopDisplayName +
                " completed=" + selection.CompletedClicks);
            KitchenChecks.Require(started && PlayerStartsAccepted == 1 && ConfirmedPlayerId == PlayerId.Siamese &&
                world.usingKitchenArt && model.EconomyEnabled && model.At(Spot.BowlShelf).sharedBowl,
                "chosen Siamese character, integrated kitchen and newest gameplay enter together");
            KitchenChecks.Require(CurrentDayPhase == DayPhase.PreOpen && !model.DayOpen && model.waitingTime == 0f,
                "confirmation enters pre-open with the order clock stopped");
            // 首日开店前教学（王大锤开场/命名/十秒探索/清洁练习）由 -tutorial-integration-check 与
            // FirstDayDirector 的检查负责；这条端到端开场冒烟只核对菜单→选猫→开门→营业→结账→重开，
            // 所以这里按正式流程的「跳过教学」等价状态继续，否则真实店门会被开场门禁挡住。
            model.Business.data.allTeachingSkipped = true;
            if (artistTutorial != null) artistTutorial.Sync();
            yield return null;
            KitchenChecks.Require(FirstDayCanOpenDoor, "skipping teaching leaves the store door openable");
            KitchenChecks.Require(world.door != null && world.door.GetComponent<Collider>() != null,
                "store door has an independent interaction collider");
            // 正式凤泽布局的店门是真实店门（ShopEntranceBinding 的中点），离出生点 8 米多，
            // 玩家要走到门口才看得见提示；旧程序化占位门才在出生点 3.2 米内。
            Teleport(DoorStandingSpot());
            blockHeldKey = false;
            AimWithPlayerCamera(world.door.AimPosition);
            Physics.SyncTransforms();
            FindFocus();
            HudState doorHud = ReadHudState();
            Ray doorRay = world.cameraView.ViewportPointToRay(new Vector3(.5f, .5f));
            Physics.Raycast(doorRay, out RaycastHit doorHitInfo, 9f, ~(1 << 2), QueryTriggerInteraction.Collide);
            KitchenChecks.Require(doorFocus != null && doorHud.target == "店门" && doorHud.hint.Contains("开门营业"),
                "aiming at the store door shows the F prompt [door=" + world.door.transform.position
                    + " cat=" + world.cat.position
                    + " flat=" + FlatDistance(world.door.transform.position, world.cat.position)
                    + " phase=" + CurrentDayPhase + " focus=" + (doorFocus ? doorFocus.name : "none")
                    + " target=" + doorHud.target + " hint=" + doorHud.hint
                    + " rayOrigin=" + doorRay.origin + " firstHit=" + (doorHitInfo.collider ? doorHitInfo.collider.name : "none")
                    + " hitPoint=" + doorHitInfo.point + " hitDistance=" + doorHitInfo.distance + "]");
            yield return CaptureOpening("开店前_店门提示.png");
            // 截图会跨帧，期间正常 Update 可能重算焦点；开门前重新对准一次，避免把截图等待误判成输入失败。
            Teleport(DoorStandingSpot());
            blockHeldKey = false;
            AimWithPlayerCamera(world.door.AimPosition);
            Physics.SyncTransforms();
            FindFocus();
            bool doorOpened = ApplyInteraction(false, true, false, 0f);
            KitchenChecks.Require(doorOpened && CurrentDayPhase == DayPhase.Playing && model.DayOpen && !TryOpenDoor(),
                "F at the store door enters Playing exactly once [opened=" + doorOpened
                    + " phase=" + CurrentDayPhase + " dayOpen=" + model.DayOpen
                    + " openedOnce=" + model.DayOpenedOnce + " message=" + model.message + "]");
            yield return null;
            yield return CaptureOpening("开门后_第一单HUD.png");

            tablet.Open();
            RefreshCursor();
            tabletView.Refresh(true);
            yield return new WaitForSecondsRealtime(.35f);
            yield return CaptureOpening("营业平板.png");
            KitchenChecks.Require(tabletDesktop && tabletDesktop.page.isActiveAndEnabled &&
                !tabletView.Frame.gameObject.activeInHierarchy && tabletDesktop.page.receiptsText.text == "0",
                "artist desktop replaces the old frame and starts with actual zero receipts");
            foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(1440,900), new Vector2Int(1280,720) })
            {
                Screen.SetResolution(size.x,size.y,false);
                yield return new WaitForSecondsRealtime(.3f);
                var footer = (RectTransform)tabletDesktop.page.transform.Find("Footer");
                var caption = (RectTransform)tabletDesktop.page.transform.Find("FooterCaption");
                Vector3 footerCenter = footer.TransformPoint(footer.rect.center);
                Vector3 captionCenter = caption.TransformPoint(caption.rect.center);
                Vector3 desktopCenter = ((RectTransform)tabletDesktop.page.transform).TransformPoint(
                    ((RectTransform)tabletDesktop.page.transform).rect.center);
                KitchenChecks.Require(Vector3.Distance(footerCenter, captionCenter) < .01f &&
                    Mathf.Abs(footerCenter.x - desktopCenter.x) < .01f && footer.rect.width > caption.rect.width &&
                    footer.rect.width < caption.rect.width * 1.2f, "footer is just wider than its caption and both are centered at " + size);
                yield return CaptureOpening("平板桌面_"+size.x+"x"+size.y+".png");
            }
            for (int i=0; i<5; i++)
            {
                var tile = tabletDesktop.page.actionButtons[i];
                KitchenChecks.Require(tile && tile.IsInteractable(), "tablet app tile accepts clicks");
                ClickTabletControl(i);
                tile.onClick.Invoke();
                yield return new WaitForSecondsRealtime(.4f);
                tabletView.Refresh(true);
                KitchenChecks.Require(tablet.Current == TabletState.Apps[i] && tabletView.Frame.gameObject.activeInHierarchy &&
                    !tabletDesktop.page.gameObject.activeSelf, "tablet opens each real app without a second desktop");
                yield return CaptureOpening("平板应用_"+i+".png");
                if (tablet.Current == TabletApp.Settings)
                {
                    var settingsPage = settingsUi != null ? settingsUi.page : null;
                    KitchenChecks.Require(settingsPage != null && settingsPage.gameObject.activeInHierarchy,
                        "tablet settings opens the hand-drawn settings page");
                    settingsPage.backButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(.55f);
                }
                else
                {
                    // 2026-11-25 集成后五个软件各自是交付页，返回控件长在自己页面里；
                    // 旧 Frame/Back 已经不存在（TabletView 的 backButton 因此为 null）。
                    ClickDeliveredAppBack(tablet.Current);
                    yield return new WaitForSecondsRealtime(.55f);
                    tabletView.Refresh(true);
                    yield return null;
                }
                KitchenChecks.Require(tablet.Current == TabletApp.Desktop && tabletDesktop.page.gameObject.activeInHierarchy && Paused,
                    "application back returns to artist desktop and keeps business paused");
            }

            float waitingBeforePhoto = model.waitingTime;
            Vector3 playerBeforePhoto = world.cat.position;
            Vector3 cameraBeforePhoto = world.cameraView.transform.position;
            Quaternion rotationBeforePhoto = world.cameraView.transform.rotation;
            float fieldBeforePhoto = world.cameraView.fieldOfView;
            ClickTabletControl(5);
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(tabletPhotos.IsOpen && Paused && !tabletDesktop.page.gameObject.activeSelf &&
                !tabletView.Frame.gameObject.activeInHierarchy, "camera opens over the kitchen under the existing tablet pause");
            tabletPhotos.DriveCamera(Vector3.right, Vector2.zero, 0f, false, .12f);
            Vector3 movedCamera = world.cameraView.transform.position;
            KitchenChecks.Require(Vector3.Distance(movedCamera, cameraBeforePhoto) > .15f &&
                Vector3.Distance(world.cat.position, playerBeforePhoto) < .001f, "free camera translates independently while the cat stays still");
            tabletPhotos.DriveCamera(Vector3.up, Vector2.zero, 0f, false, .08f);
            KitchenChecks.Require(world.cameraView.transform.position.y > movedCamera.y + .1f, "free camera can rise without moving the player");
            Vector3 beforeLook = world.cameraView.transform.position;
            tabletPhotos.DriveCamera(Vector3.zero, new Vector2(4f, 2f), .25f, false, 0f);
            KitchenChecks.Require(Vector3.Distance(beforeLook, world.cameraView.transform.position) < .001f &&
                Quaternion.Angle(rotationBeforePhoto, world.cameraView.transform.rotation) > 3f &&
                world.cameraView.fieldOfView < fieldBeforePhoto, "free look rotates in place and scroll zoom changes the photo framing");
            yield return null;
            KitchenChecks.Require(Vector3.Distance(beforeLook, world.cameraView.transform.position) < .001f,
                "normal follow camera does not take back control during free photography");
            tabletPhotos.TakePhoto();
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(!tabletPhotos.Busy && File.Exists(tabletPhotos.LastSavedPath) &&
                new FileInfo(tabletPhotos.LastSavedPath).Length > 1000, "camera actually writes a kitchen photo");
            yield return CaptureOpening("拍照模式.png");
            KitchenChecks.Require(tabletPhotos.TryBack() && tablet.IsOpen && tablet.Current == TabletApp.Desktop,
                "camera Escape returns to desktop without resuming business");
            KitchenChecks.Require(Vector3.Distance(world.cameraView.transform.position, cameraBeforePhoto) < .001f &&
                Quaternion.Angle(world.cameraView.transform.rotation, rotationBeforePhoto) < .01f &&
                Mathf.Abs(world.cameraView.fieldOfView - fieldBeforePhoto) < .001f,
                "leaving free camera restores the exact gameplay camera position, orientation and zoom");
            yield return null;
            ClickTabletControl(6);
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(tabletPhotos.IsOpen && tabletPhotos.PhotoCount >= 1 && Paused &&
                Mathf.Abs(model.waitingTime - waitingBeforePhoto) < .001f, "album loads actual saved photos with no business time elapsed");
            yield return CaptureOpening("相册.png");
            tabletPhotos.Close();
            yield return null;
            ClickTabletControl(7);
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(!tablet.IsOpen && !tabletDesktop.page.gameObject.activeSelf,
                "desktop return button closes the live tablet once");
            tablet.Open(); RefreshCursor();
            yield return null;

            tablet.OpenApp(TabletApp.Supply);
            tabletView.Refresh(true);
            yield return null;
            if (orderingUi != null) orderingUi.Sync();
            OrderingRow flourRow = null;
            if (orderingUi != null && orderingUi.Page != null)
                foreach (var row in orderingUi.Page.Rows)
                    if (row.IngredientId == "FLOUR") { flourRow = row; break; }
            KitchenChecks.Require(flourRow != null && flourRow.plus.Button.isActiveAndEnabled &&
                flourRow.plus.Button.IsInteractable(), "delivered ordering page lists flour with a live plus control");
            flourRow.plus.Button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            KitchenChecks.Require(orderingUi.Page.Cart.Quantity("FLOUR") == 1,
                "delivered ordering plus selects exactly one flour portion");
            int balance = model.balance;
            KitchenChecks.Require(orderingUi.Page.confirm.Button.IsInteractable(), "delivered ordering confirm accepts one flour");
            orderingUi.Page.confirm.Button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.35f);
            KitchenChecks.Require(model.commerce.BoxWaiting && model.balance == balance - CommerceState.PackPriceOf(SupplySku.Flour) &&
                model.TodayReceipts == 0, "tablet order charges the real balance and queues a box");
            yield return CaptureOpening("营业订货.png");
            KitchenChecks.Require(DispatchUiCommand(M3UiCommand.CloseTablet), "close the live tablet");
            int flourStock = model.flourStock;
            TapArt(Spot.SupplyWindow);
            KitchenChecks.Require(!model.commerce.BoxWaiting && model.flourStock == flourStock + CommerceState.UnitsPerPack(SupplySku.Flour),
                "actual kitchen receives the paid box and replenishes stock");

            long expectedReceipts = 0;
            foreach (OrderDef order in Orders.All)
            {
                foreach (Ingredient[] ingredients in order.cakes)
                {
                    yield return WaitForCustomerAtCounter();
                    var plate = new Item(Kind.Plate);
                    var cake = new Item(Kind.FoldedCake);
                    cake.contents.AddRange(ingredients);
                    plate.cakes.Add(cake);
                    model.held = plate;
                    TapArt(Spot.Delivery);
                    KitchenChecks.Require(model.served && model.moneyOnTable > 0,
                        "delivering the real plate serves one customer [served=" + model.served + " money=" + model.moneyOnTable +
                        " waiting=" + model.WaitingForCustomer + " held=" + (model.held != null) + "]");
                }
                if (order != Orders.All[2])
                {
                    KitchenChecks.Require(model.TodayReceipts == expectedReceipts, "uncollected customer money is excluded from daily income");
                    int due = model.moneyOnTable;
                    TapArt(Spot.Delivery);
                    expectedReceipts += due;
                    KitchenChecks.Require(model.TodayReceipts == expectedReceipts, "actual collection adds the full sale once");
                    if(order == Orders.All[0])
                    {
                        tablet.Open(); RefreshCursor();
                        yield return new WaitForSecondsRealtime(.35f);
                        KitchenChecks.Require(tabletDesktop.page.unreadText.text == "1" && tabletDesktop.page.unreadBadge.gameObject.activeSelf &&
                            tabletDesktop.page.receiptsText.text == expectedReceipts.ToString(),
                            "income and unread badge use the live order and payment ledger [unread=" + tabletDesktop.page.unreadText.text +
                            " badge=" + tabletDesktop.page.unreadBadge.gameObject.activeSelf + " receipts=" + tabletDesktop.page.receiptsText.text +
                            " expected=" + expectedReceipts + " modelUnread=" + model.reviews.UnreadCount + " reviewCount=" + model.reviews.Count + "]");
                        yield return CaptureOpening("平板_真实收款和未读.png");
                        tabletDesktop.page.actionButtons[1].onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.5f);
                        tablet.Back();
                        yield return new WaitForSecondsRealtime(.2f);
                        KitchenChecks.Require(model.reviews.UnreadCount == 0 && !tabletDesktop.page.unreadBadge.gameObject.activeSelf,
                            "reading actual visible reviews clears the new desktop badge");
                        tablet.Close(); RefreshCursor();
                    }
                    TapArt(Spot.Delivery);
                }
            }
            yield return new WaitForSecondsRealtime(.35f);
            KitchenChecks.Require(CurrentDayPhase == DayPhase.AwaitFinalMoney && endShiftView.FormalPageInstalled &&
                endShiftView.IsVisible && world.PaymentVisual.transform.childCount == 8,
                "last payment uses the real nonblocking end page and eight gold fish");
            yield return CaptureOpening("收工_末款待收.png");
            int finalDue = model.moneyOnTable;
            TapArt(Spot.Delivery);
            expectedReceipts += finalDue;
            yield return new WaitForSecondsRealtime(.35f);
            KitchenChecks.Require(CurrentDayPhase == DayPhase.EndOptions && Paused && model.reviews.Count == 3 && !world.PaymentVisual,
                "collection reaches the settled page with actual reviews and pause");
            KitchenChecks.Require(model.TodayReceipts == expectedReceipts, "all three actual payments are counted without shopping deductions");
            yield return CaptureOpening("收工_已结算.png");
            Transform end = FindOpening(endShiftView.transform, EndShiftView.FormalPageNodeName);
            ClickOpening(end, "ReviewsButton");
            tabletView.Refresh(true);
            KitchenChecks.Require(tablet.Current == TabletApp.Reviews && tabletView.ReviewRowCount == 3,
                "end page opens the three real reviews");
            DispatchUiCommand(M3UiCommand.CloseTablet);
            endShiftView.Refresh();
            ClickOpening(end, "RankingButton");
            KitchenChecks.Require(tablet.Current == TabletApp.Ranking && rankingsUi != null && rankingsUi.Page != null &&
                rankingsUi.Page.gameObject.activeInHierarchy, "end page opens the actual ranking");
            DispatchUiCommand(M3UiCommand.CloseTablet);
            endShiftView.Refresh();
            string oldRound = model.reviews.RoundId;
            ClickOpening(end, "ReplayButton");
            KitchenChecks.Require(!started && PlayerSelectionOpen && model.reviews.RoundId != oldRound &&
                model.reviews.Count == 0 && model.moneyOnTable == 0 && model.TodayReceipts == 0 &&
                SettingsMasterAudio.Volume == 70 && SettingsMasterAudio.Enabled && pref.lightsOn,
                "replay returns to selection, resets the shift and preserves preferences");
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSecondsRealtime(.15f);
                selection.CardButtons[i].onClick.Invoke();
                selection.PlayerName.text = "老板" + i;
                selection.ShopName.text = "试作" + i;
                selection.Confirm.onClick.Invoke();
                yield return new WaitForSecondsRealtime(1.5f);
                KitchenChecks.Require(started && ConfirmedFishCat == (FishCatChoice)i &&
                    ShopDisplayName == "试作" + i + "的蛋烘糕店", "each cat card can open the working kitchen");
                KitchenChecks.Require(Replay(), "each cat can return to selection");
            }
        }

        IEnumerator CaptureOpening(string file)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            if (Application.isBatchMode)
            {
                yield return null;
                try { CaptureOpeningOffscreen(Path.Combine(EvidenceDirectory, file)); }
                catch (Exception error) { FinishSmoke(false, "Opening capture failed: " + error); }
                yield break;
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, file));
            yield return new WaitForSecondsRealtime(.18f);
        }

        void ClickTabletControl(int index)
        {
            var button = tabletDesktop.page.actionButtons[index];
            KitchenChecks.Require(button && button.IsInteractable() && button.isActiveAndEnabled,
                "visible artist control is enabled: " + index);
            Canvas.ForceUpdateCanvases();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(null,
                ((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            KitchenChecks.Require(hits.Count > 0 && (hits[0].gameObject == button.gameObject || hits[0].gameObject.transform.IsChildOf(button.transform)),
                "real pointer ray hits the artist control without an overlapping blocker: " + index);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        void ClickDeliveredAppBack(TabletApp app)
        {
            Button back = null;
            if (app == TabletApp.Reviews && reviewsUi != null && reviewsUi.Page != null)
                back = reviewsUi.Page.back.Button;
            else if (app == TabletApp.Ranking && rankingsUi != null && rankingsUi.Page != null)
                back = rankingsUi.Page.back.Button;
            else if (app == TabletApp.Supply && orderingUi != null && orderingUi.Page != null)
                back = orderingUi.Page.back.Button;
            else if (app == TabletApp.Unlocks && newItemsUi != null && newItemsUi.Page != null)
            {
                foreach (var candidate in newItemsUi.Page.GetComponentsInChildren<Button>(true))
                    if (candidate.name == "BackButton") { back = candidate; break; }
            }
            KitchenChecks.Require(back != null && back.isActiveAndEnabled && back.IsInteractable(),
                "delivered " + app + " page exposes its own visible back control");
            back.onClick.Invoke();
        }

        IEnumerator WaitForCustomerAtCounter()
        {
            // 顾客从店门外沿路线走进来。两条注意：
            // 1) -batchmode 下游戏循环的 dt 不可靠（CustomerArrivalView.Tick 收到 0 就不动），所以和
            //    CookbookCheck/BusinessCheck 一样手动喂固定 dt 推进，不依赖真实时间；
            // 2) 玩家站在门口/路线上会挡住进店路线（spawnPending 分支），等客期间退回出生点并临时
            //    关掉玩家胶囊。
            Teleport(world.SpawnPosition);
            var body = world.cat.GetComponent<CharacterController>();
            bool bodyWasEnabled = body != null && body.enabled;
            if (bodyWasEnabled) body.enabled = false;
            Physics.SyncTransforms();
            yield return null;
            for (int i = 0; i < 80 && (model.WaitingForCustomer || model.served); i++)
            {
                TickCustomerArrival(.1f);
                yield return null;
            }
            if (bodyWasEnabled) body.enabled = true;
            KitchenChecks.Require(!model.WaitingForCustomer && !model.served && model.book.Current != null,
                "a real customer waits at the counter [waiting=" + model.WaitingForCustomer + " served=" + model.served +
                " formal=" + formalWorld + " arrival=" + (customerArrival != null ? customerArrival.Enabled + "/" + (customerArrival.Actor ? customerArrival.Actor.position.ToString("0.0") : "noActor") : "none") +
                " auto=" + model.AutoCustomerFlow + " open=" + model.DayOpen + " order=" + model.book.index + "]");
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
