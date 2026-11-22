using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        IEnumerator RunArtInteractionCheck()
        {
            yield return null;
            var report = new List<string>();
            string failure = null;
            Directory.CreateDirectory(EvidenceDirectory);
            try
            {
                KitchenChecks.Require(world.usingKitchenArt, "art kitchen loaded");
                CheckFengzeAnimation();
                report.Add("PASS Biscuit rig, walk start, gait loop, running and held-item motion dispatch");
                CheckFinishedCakeModels();
                report.Add("PASS order-specific folded cakes and burnt variants; ingredients remain visible for other combinations");
                GameObject room = GameObject.Find("Artist kitchen scene");
                foreach (string name in new[]{"wall (33)","wall", "wall (17)", "wall (20)", "wall (34)", "wall (35)"})
                {
                    Transform segment = room.transform.Find(name);
                    KitchenChecks.Require(segment && segment.GetComponentInChildren<Renderer>().enabled &&
                        segment.Find("Gameplay · Wall").GetComponent<BoxCollider>().enabled,
                        "authored wall/roof visible with collider: " + name);
                }
                report.Add("PASS original roof and front wall meshes remain active with wall colliders");
                bool allSelectable = true;
                foreach (Spot spot in Enum.GetValues(typeof(Spot)))
                {
                    var station = world.stations[spot];
                    try {
                        FocusArt(spot);
                        report.Add($"PASS {spot} on {station.transform.parent.name} at {station.Placement()}");
                    }
                    catch (Exception error) { allSelectable = false; report.Add("FAIL " + spot + ": " + error.Message); }
                }

                KitchenChecks.Require(allSelectable, "every imported station is selectable");
                CheckAimedPlacementAndHud();
                report.Add("PASS exact reticle placement next to the board and onto the floor; bottom HUD hidden with reticle visible");
                CheckWorkshopProps(room.transform);
                report.Add("PASS floor extinguisher return and hand whisk pickup/free placement; requested display props removed");
                KitchenChecks.Require(!room.transform.Find("plate (4)") && room.transform.Find("plate (3)") &&
                    world.stations[Spot.PlateShelf].transform.parent == room.transform.Find("plate (3)") &&
                    !world.placedVisuals.ContainsKey(Spot.PlateShelf),
                    "the leaning plate and separate empty plate are gone; dirty plates require washing at the sink");
                report.Add("PASS the starting dish stack is dirty and washing is the clean-plate source");
                CheckFoodStock();
                report.Add("PASS refrigerator shelf selection, warehouse ingredients, and new food appearance through preparation");
                CheckPlayerStopsAt(room.transform.Find("cuttingboard (77)/Gameplay · Solid").GetComponent<BoxCollider>(), Vector3.back);
                CheckSupplyCarton(room.transform);
                report.Add("PASS dish-side rack stops the character; remaining supply carton appears only for orders and can be received");
                CheckArtWalkability();
                report.Add($"PASS all {world.stations.Count} approaches connected to spawn by character-width walkable space");
                CheckFengzeBindings();
                report.Add("PASS ordering sheet opens Supply, and each baking pan highlights only its own models");
                CheckFourPans();
                CheckPanWorkEffects();
                report.Add("PASS two baking pans and two frying pans selected, processed and cleared independently");
                Restart();
                // The same action dispatcher used by F / E in Update receives the resolved focus.
                Item reusableBowl = model.At(Spot.BowlShelf);
                KitchenChecks.Require(reusableBowl.sharedBowl && reusableBowl.kind == Kind.SmallBowl,
                    "the round begins with one empty white bowl");
                TapArt(Spot.BowlShelf);
                TapArt(Spot.Flour);
                KitchenChecks.Require(model.held.kind == Kind.FlourBowl && model.flourStock == 7, "flour is taken immediately with one F press");
                WorkArt(Spot.Water);
                FloorTarget bowl = PlaceArtItem("kitchencounter_outercorner (4)", Spot.Board);
                Vector3 bowlApproach = world.cat.position;
                TapArt(Spot.ToolShelf);
                FocusLooseArt(bowl, bowlApproach);
                KitchenChecks.Require(ReadHudState().hint.Contains("搅拌面糊"), "loose bowl shows the tabletop mixing hint");
                blockHeldKey = false;
                ApplyInteraction(true, true, false, 1f);
                KitchenChecks.Require(bowl.item.kind == Kind.WetBowl && ReadHudState().workProgress > .45f, "tabletop mixing retains progress before two seconds");
                ApplyInteraction(true, false, false, 1f);
                KitchenChecks.Require(bowl.item.kind == Kind.Batter, "mixing works on the orange preparation counter");
                PlaceArtItem("kitchentable_A_large", Spot.PlateShelf);
                FocusLooseArt(bowl, bowlApproach);
                TapCurrentArt();
                TapArt(Spot.Pan);
                KitchenChecks.Require(model.held == reusableBowl && model.held.kind == Kind.SmallBowl && model.Pouring,
                    "pouring leaves the same empty bowl and starts the pan timer");
                Teleport(world.SpawnPosition);
                Vector3 beforeWalking = world.cat.position;
                DrivePlayer(Vector3.forward, false, false, .06f);
                KitchenChecks.Require(FlatDistance(beforeWalking, world.cat.position) > .03f && model.PanPhase(Spot.Pan) == 0 &&
                    currentCatMotion != "TurnPan", "walking can interrupt the pour animation while the pan timer stays in stage zero");

                FloorTarget emptyBowl = PlaceArtItem("kitchencounter_outercorner (4)", Spot.Board);
                Vector3 emptyBowlApproach = world.cat.position;
                TapArt(Spot.PotatoShelf);
                TapArt(Spot.Board);
                WorkArt(Spot.Board);
                TapArt(Spot.Board);
                KitchenChecks.Require(model.held == null && model.At(Spot.Board)?.kind == Kind.CutPotato,
                    "empty hands cannot create a bowl from chopped potatoes");
                FocusLooseArt(emptyBowl, emptyBowlApproach);
                TapCurrentArt();
                TapArt(Spot.Board);
                KitchenChecks.Require(model.held == reusableBowl && model.held.kind == Kind.CutPotato, "the existing bowl collects raw potato strips");
                TapArt(Spot.Stove);
                KitchenChecks.Require(model.held == reusableBowl && model.held.kind == Kind.SmallBowl,
                    "pouring potato strips leaves the existing bowl in the player's hand");
                emptyBowl = PlaceArtItem("kitchencounter_outercorner (4)", Spot.Board);
                emptyBowlApproach = world.cat.position;
                WorkArt(Spot.Stove);
                model.Tick(16.1f, false);
                RefreshVisuals(true);
                KitchenChecks.Require(CakeRendersAtPan(), "finished cake renders at art pan anchor");
                TapArt(Spot.Pan);
                Item cake = model.held;
                KitchenChecks.Require(cake != null && cake.kind == Kind.OpenCake, "F lifts the baked cake into the hand");
                FloorTarget looseCake = PlaceArtItem("kitchentable_A_large (1)", Spot.Mixing);
                Vector3 cakeApproach = world.cat.position;
                KitchenChecks.Require(looseCake.item == cake, "F places the cake at a free position on the counter");
                FocusLooseArt(looseCake, cakeApproach);
                ApplyInteraction(false, false, true, 0f);
                KitchenChecks.Require(cake.kind == Kind.OpenCake, "E does not fold a loose cake");
                TapArt(Spot.DishSink);
                model.Tick(2f,false);
                RefreshVisuals(true);
                FocusLooseArt(looseCake, cakeApproach);
                TapCurrentArt();
                KitchenChecks.Require(model.held.kind == Kind.Plate && model.held.cakes.Contains(cake), "use a carried plate to pick up the loose cake");
                FloorTarget loosePlate = PlaceArtItem("kitchentable_A_large (1)", Spot.Mixing);
                Vector3 plateApproach = world.cat.position;
                FocusLooseArt(emptyBowl, emptyBowlApproach);
                TapCurrentArt();
                TapArt(Spot.Stove);
                KitchenChecks.Require(model.held == reusableBowl && model.held.kind == Kind.CookedPotato,
                    "the same bowl collects cooked potato strips");
                FocusLooseArt(loosePlate, plateApproach);
                KitchenChecks.Require(!ReadHudState().workVisible && !ReadHudState().hint.Contains("按住"),
                    "seasoning uses a tap without a progress bar");
                TapCurrentArt();
                KitchenChecks.Require(model.held == reusableBowl && model.held.kind == Kind.SmallBowl &&
                    cake.contents.Count == 1 && cake.Has(Ingredient.Potato),
                    "one F press adds cooked potato to the loose plate and leaves the same empty bowl");
                if (model.held != null)
                {
                    Teleport(world.SpawnPosition);
                    world.cat.rotation = world.SpawnRotation;
                    DropToFloor();
                    KitchenChecks.Require(model.held == null, "the empty filling bowl can still be set on the floor");
                }
                FocusLooseArt(loosePlate, plateApproach);
                ApplyInteraction(false, false, true, 0f);
                KitchenChecks.Require(cake.kind == Kind.FoldedCake, "E folds after filling inside the plate");
                TapCurrentArt();
                KitchenChecks.Require(world.heldAnchor.GetComponentInChildren<MeshFilter>() != null &&
                    Array.Exists(world.heldAnchor.GetComponentsInChildren<Transform>(), t => t.name == "White round plate"),
                    "plate held for delivery uses the circular mesh");
                TapArt(Spot.Delivery);
                KitchenChecks.Require(model.moneyOnTable == 100 && model.balance == 200, "delivery places money at the visible hatch");
                KitchenChecks.Require(!room.transform.Find("plate (8)") && room.transform.Find("plate (3)"),
                    "the delivery display plate is gone, with the usable plate stack preserved");
                CheckPaymentDisplay(2);
                TapArt(Spot.Delivery);
                KitchenChecks.Require(model.balance == 300 && model.stars == 5, "F collects payment for the first order");
                CheckPaymentDisplay(0);
                report.Add("PASS first order through F/E, using one reusable bowl for batter and filling, and movement after pouring");

                Restart();
                model.held = new Item(Kind.Mixer);
                DropToFloor();
                KitchenChecks.Require(floorItems.Count == 1 && model.held == null, "drop onto real floor");
                AimWithPlayerCamera(floorItems[0].transform.position + Vector3.up * .2f);
                Physics.SyncTransforms();
                FindFocus();
                KitchenChecks.Require(floorFocus != null, "dropped item can be aimed at");
                blockHeldKey = false;
                ApplyInteraction(true, true, false, 0f);
                KitchenChecks.Require(floorItems.Count == 0 && model.held != null, "F retrieves dropped item");
                report.Add("PASS floor drop and F pickup");
                Restart();
                CheckSeparateDessertPlates();
                report.Add("PASS one cake per plate; two dessert deliveries complete and rate one order");
                Restart();
                CheckSecondOrderPayment();
                report.Add("PASS gold fish counts for all three orders, collection clears payment, tier boundaries match");
                Restart();
            }
            catch (Exception error) { failure = error.ToString(); }

            File.WriteAllLines(Path.Combine(EvidenceDirectory, "场景交互检查.txt"), report);
            if (failure == null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                FocusArt(Spot.Pan);
                yield return new WaitForSecondsRealtime(.5f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "对准实际饼锅.png"));
                yield return new WaitForSecondsRealtime(.35f);
                FocusArt(Spot.PlateShelf);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "白色圆盘.png"));
                yield return new WaitForSecondsRealtime(.35f);
                TapArt(Spot.DishSink);
                model.Tick(2f,false);
                RefreshVisuals(true);
                catActionUntil = 0;
                SetCatMotion("Idle");
                yield return new WaitForSecondsRealtime(.3f);
                world.UpdateHeldAnchorPose();
                Vector3 cat = world.cat.position;
                world.cameraView.transform.position = cat + world.cat.forward * 2.1f + world.cat.right * .45f + Vector3.up * 1.15f;
                world.cameraView.transform.LookAt(cat + Vector3.up * .9f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "饼干手持圆盘.png"));
                yield return new WaitForSecondsRealtime(.35f);
                model.Press(Spot.PlateShelf);
                RefreshVisuals(true);
                foreach (var shot in new[] { (Spot.ToolShelf, "搅拌台.png"), (Spot.ExtinguisherShelf, "灭火器.png"), (Spot.Stove, "空炒锅.png") })
                {
                    FocusArt(shot.Item1);
                    StationTarget station = world.stations[shot.Item1];
                    Vector3 placement = station.Placement();
                    Vector3 side = Vector3.ProjectOnPlane(station.ApproachPosition - placement, Vector3.up).normalized;
                    world.cameraView.transform.position = placement + side * .62f + Vector3.up * .51f;
                    world.cameraView.transform.LookAt(placement + Vector3.up * .10f);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, shot.Item2));
                    yield return new WaitForSecondsRealtime(.35f);
                }
                model.slots[Spot.Stove] = new Item(Kind.CookedPotato);
                model.slots[Spot.Stove2] = new Item(Kind.CutPotato);
                RefreshVisuals(true);
                Vector3 cookwareCenter = (world.stations[Spot.Stove].Placement() + world.stations[Spot.Stove2].Placement()) * .5f;
                world.cameraView.cullingMask &= ~(1 << 2);
                world.cameraView.transform.position = cookwareCenter + new Vector3(-.29f, .8f, .76f);
                world.cameraView.transform.LookAt(cookwareCenter);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "锅内土豆丝.png"));
                yield return new WaitForSecondsRealtime(.35f);
                model.slots[Spot.Stove] = null;
                model.slots[Spot.Stove2] = null;
                RefreshVisuals(true);

                model.held = new Item(Kind.WetBowl);
                FloorTarget example = PlaceArtItem("kitchencounter_outercorner (4)", Spot.Board);
                FocusLooseArt(example, world.cat.position);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "物件高亮与自由放置.png"));
                yield return new WaitForSecondsRealtime(.35f);
                foreach (var view in new[] { (Spot.StrawberryShelf, "冰箱两层货物.png"), (Spot.HamShelf, "仓库食物备货.png") })
                {
                    FocusArt(view.Item1);
                    SetModelHighlight(null);
                    Transform display = world.StockVisual(world.stations[view.Item1]);
                    bool refrigerator = view.Item1 == Spot.StrawberryShelf;
                    Vector3 center = refrigerator ? display.position + Vector3.down * .18f : new Vector3(-7.18f,.46f,.28f);
                    world.cameraView.cullingMask &= ~(1 << 2);
                    world.cameraView.transform.position = center + (refrigerator ? new Vector3(1.60f,.43f,.17f) : new Vector3(2.44f,1.8f,.19f));
                    world.cameraView.transform.LookAt(center);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, view.Item2));
                    yield return new WaitForSecondsRealtime(.35f);
                }
                var plated = new Item(Kind.Plate);
                var sweet = new Item(Kind.OpenCake);
                sweet.contents.Add(Ingredient.Strawberry);
                sweet.contents.Add(Ingredient.Cream);
                plated.cakes.Add(sweet);
                model.slots[Spot.PlateShelf] = plated;
                StationTarget plateStation = world.stations[Spot.PlateShelf];
                Vector3 platedCenter = plateStation.Placement();
                world.cameraView.transform.position = platedCenter + new Vector3(.27f,.57f,-.65f);
                world.cameraView.transform.LookAt(platedCenter);
                foreach (string shot in new[] { "草莓奶油饼.png", "巧克力奶油对折饼.png", "焦版巧克力奶油对折饼.png" })
                {
                    RefreshVisuals(true);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, shot));
                    yield return new WaitForSecondsRealtime(.35f);
                    if (sweet.kind == Kind.OpenCake)
                    {
                        sweet.contents[0] = Ingredient.Chocolate;
                        model.FoldPlate(plated);
                    }
                    else sweet.burnt = true;
                }
                var potatoCake = new Item(Kind.OpenCake);
                plated.cakes[0] = potatoCake;
                foreach (string shot in new[] { "盘里展开饼.png", "盘里土豆丝饼.png", "第一单对折.png", "第二单对折.png" })
                {
                    RefreshVisuals(true);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, shot));
                    yield return new WaitForSecondsRealtime(.35f);
                    if (shot == "盘里展开饼.png") potatoCake.contents.Add(Ingredient.Potato);
                    if (shot == "盘里土豆丝饼.png") model.FoldPlate(plated);
                    if (shot == "第一单对折.png")
                    {
                        potatoCake.contents.Add(Ingredient.Ham);
                        potatoCake.contents.Add(Ingredient.Floss);
                    }

                }
                Transform table = world.kitchenArtRoot.Find("kitchentable_A_large (1)");
                Bounds tabletop = table.GetComponentInChildren<MeshRenderer>().bounds;
                Vector3 dessertCenter = new Vector3(tabletop.center.x, tabletop.max.y + .012f, tabletop.center.z);
                Vector3 dessertSide = tabletop.size.x >= tabletop.size.z ? Vector3.right : Vector3.forward;
                foreach (var plate in CreateDessertPlates())
                {
                    world.ItemVisual(plate, world.viewRoot, dessertCenter + dessertSide * .255f);
                    dessertSide *= -1f;
                }
                Vector3 front = world.stations[Spot.Mixing].ApproachPosition - dessertCenter;
                front.y = 0f;
                world.cameraView.transform.position = dessertCenter + (front.normalized * .72f + Vector3.up * .72f);
                world.cameraView.transform.LookAt(dessertCenter + Vector3.up * .07f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "第三单_两盘分装.png"));
                yield return new WaitForSecondsRealtime(.35f);

                var hatch = world.stations[Spot.Delivery];
                Vector3 paymentCenter = KitchenWorld.PaymentCenter(hatch);
                Vector3 paymentFront = hatch.ApproachPosition - paymentCenter;
                paymentFront.y = 0f;
                world.cameraView.transform.position = paymentCenter + paymentFront.normalized * .62f + Vector3.up * .53f;
                world.cameraView.transform.LookAt(paymentCenter);
                model.served = true;
                for (int i = 0; i < Orders.All.Length; i++)
                {
                    model.book.index = i;
                    OrderDef order = model.Order;
                    model.moneyOnTable = order.price;
                    RefreshVisuals(true);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, $"出餐口金鱼干_{order.price}.png"));
                    yield return new WaitForSecondsRealtime(.35f);
                }
            }
            FinishSmoke(failure == null, failure ?? "Art interaction check passed.");
        }

        static Item[] CreateDessertPlates()
        {
            var plates = new Item[2];
            for (int i = 0; i < plates.Length; i++)
            {
                var cake = new Item(Kind.FoldedCake);
                cake.contents.AddRange(Orders.All[2].cakes[i]);
                plates[i] = new Item(Kind.Plate);
                plates[i].cakes.Add(cake);
            }
            return plates;
        }

        void CheckPaymentDisplay(int count)
        {
            GameObject payment = world.PaymentVisual;
            if (count == 0)
            {
                KitchenChecks.Require(!payment, "no fish are displayed when there is nothing to collect");
                return;
            }
            KitchenChecks.Require(payment && payment.transform.childCount == count &&
                payment.GetComponentsInChildren<MeshRenderer>().Length == count,
                "the real gold model is displayed on the counter for every fish in the tier");
            StationTarget hatch = world.stations[Spot.Delivery];
            Bounds mat = hatch.binding.transform.parent.GetComponent<MeshRenderer>().bounds;
            Vector3 centroid = Vector3.zero;
            foreach (Transform fish in payment.transform)
            {
                centroid += fish.position;
                Bounds rendered = fish.GetComponentInChildren<MeshRenderer>().bounds;
                KitchenChecks.Require(rendered.min.x >= mat.min.x && rendered.max.x <= mat.max.x &&
                    rendered.min.z >= mat.min.z && rendered.max.z <= mat.max.z,
                    "every gold fish is above the serving mat and inside its edges");
            }
            KitchenChecks.Require(FlatDistance(centroid / count, mat.center) < .001f,
                "each order amount is arranged around the exact center of the serving mat");
            AimWithPlayerCamera(payment.transform.position);
            Physics.SyncTransforms();
            FindFocus();
            KitchenChecks.Require(StationInteraction == hatch, "the player can aim directly at the centered cash");
        }

        void CheckSecondOrderPayment()
        {
            foreach (var boundary in new[] { (0,0), (1,2), (100,2), (101,4), (150,4), (151,6), (200,6),
                (201,8), (250,8), (251,10), (300,10) })
                KitchenChecks.Require(KitchenWorld.PaymentFishCount(boundary.Item1) == boundary.Item2,
                    "cash amount matches gold fish tier: " + boundary.Item1);
            model.book.index = 1;
            var plate = new Item(Kind.Plate);
            var cake = new Item(Kind.FoldedCake);
            cake.contents.AddRange(model.Order.cakes[0]);
            plate.cakes.Add(cake);
            model.held = plate;
            TapArt(Spot.Delivery);
            KitchenChecks.Require(model.moneyOnTable == 160, "second order pays 160");
            CheckPaymentDisplay(6);
            TapArt(Spot.Delivery);
            CheckPaymentDisplay(0);
        }

        void CheckSeparateDessertPlates()
        {
            model.book.index = 2;
            Item[] desserts = CreateDessertPlates();
            model.held = desserts[0];
            KitchenChecks.Require(!model.PutCakeInHeldPlate(desserts[1].cakes[0]) && model.held.cakes.Count == 1,
                "a carried plate cannot pick up a second cake");
            model.held = desserts[1].cakes[0];
            KitchenChecks.Require(!model.PutInPlate(desserts[0]) && model.held == desserts[1].cakes[0],
                "placing the second cake on an occupied plate is rejected without losing it");

            model.held = desserts[1];
            TapArt(Spot.Delivery);
            KitchenChecks.Require(model.held == null && !model.served && model.moneyOnTable == 0 &&
                model.reviews.Count == 0 && model.message.Contains("1 / 2"),
                "first dessert plate is accepted without payment or review");
            CheckPaymentDisplay(0);
            TapArt(Spot.Delivery);
            KitchenChecks.Require(model.moneyOnTable == 0 && model.Order.id == "ORDER-03", "empty hands cannot finish the order");
            model.held = desserts[0];
            TapArt(Spot.Delivery);
            KitchenChecks.Require(model.held == null && model.served && model.moneyOnTable == 240 &&
                model.reviews.Count == 1 && model.stars == 5, "second plate completes the same order regardless of serving order");
            CheckPaymentDisplay(8);
            int before = model.balance;
            TapArt(Spot.Delivery);
            KitchenChecks.Require(model.AllOrdersDone && model.balance - before == 240, "payment is collected once for both dishes");
            CheckPaymentDisplay(0);
        }

        bool CakeRendersAtPan() => world.foodRoot.childCount > 0 &&
            Vector3.Distance(world.foodRoot.GetChild(0).position, world.stations[Spot.Pan].Placement()) < .02f;

        void CheckFinishedCakeModels()
        {
            foreach (var variant in new[]
            {
                (new[] { Ingredient.Potato }, "FoldedPotatoCake"),
                (new[] { Ingredient.Cream, Ingredient.Strawberry }, "FoldedStrawberryCreamCake"),
                (new[] { Ingredient.Chocolate, Ingredient.Cream }, "FoldedChocolateCreamCake"),
                (new[] { Ingredient.Floss, Ingredient.Potato, Ingredient.Ham }, "FoldedHamPotatoFlossCake")
            })
            {
                var cake = new Item(Kind.OpenCake);
                cake.contents.AddRange(variant.Item1);
                var plate = new Item(Kind.Plate);
                plate.cakes.Add(cake);
                var open = world.ItemVisual(plate, world.viewRoot, Vector3.zero);
                KitchenChecks.Require(Array.Exists(open.GetComponentsInChildren<Transform>(), t => t.name == "DoughVisual"),
                    "ingredients display before the cake is folded");
                Destroy(open);
                KitchenChecks.Require(model.FoldPlate(plate), "the cake folds on a plate");
                foreach (bool burnt in new[] { false, true })
                {
                    cake.burnt = burnt;
                    var view = world.ItemVisual(plate, world.viewRoot, Vector3.zero);
                    KitchenChecks.Require(Array.Exists(view.GetComponentsInChildren<Transform>(),
                            t => t.name == variant.Item2 + (burnt ? "Burnt" : "") && t.GetComponentInChildren<MeshRenderer>()),
                        "the folded cake uses the right plated model: " + variant.Item2 + ", burnt: " + burnt);
                    Destroy(view);
                }
            }

            var mixed = new Item(Kind.FoldedCake);
            mixed.contents.Add(Ingredient.Cream);
            mixed.contents.Add(Ingredient.Chocolate);
            mixed.contents.Add(Ingredient.Strawberry);
            var fallback = world.ItemVisual(mixed, world.viewRoot, Vector3.zero);
            KitchenChecks.Require(fallback.transform.Find("ChocolatePieces") && fallback.transform.Find("CakeCreamPieces"),
                "a cake with an extra ingredient keeps its actual toppings");
            Destroy(fallback);
        }

        void CheckFengzeAnimation()
        {
            KitchenChecks.Require(catMotion, "the playable biscuit cat uses the delivered Animation component");
            foreach (string state in new[]{"Idle","WalkStart","Walk","Run","CarryRun","Use","Chop","AddFilling","TurnPan","CookingLook","Think","Celebrate"})
                KitchenChecks.Require(catMotion.GetClip(state) && catMotion.GetClip(state).length > 0,
                    "the delivered clip is bound: " + state);
            catActionUntil = 0;
            DrivePlayer(Vector3.zero,false,false,0f);
            KitchenChecks.Require(catMotion.IsPlaying("Idle"), "idle motion plays");
            DrivePlayer(Vector3.forward,false,true,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("WalkStart") && catMotion["WalkStart"].wrapMode == WrapMode.Once &&
                catMotion["WalkStart"].speed < catMotion["WalkStart"].length / .9f, "Ctrl starts the delivered one-shot transition at a slower rate");
            catMotion["WalkStart"].time = catMotion["WalkStart"].length;
            DrivePlayer(Vector3.forward,false,true,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("Walk") && catMotion["Walk"].wrapMode == WrapMode.Loop &&
                catMotion["Walk"].speed < 1f, "sustained slow movement continues on the new gait loop");
            DrivePlayer(Vector3.forward,false,false,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("Walk") && catMotion["Walk"].speed == 1f, "normal movement plays Walk");
            DrivePlayer(Vector3.zero,false,false,.02f);
            DrivePlayer(Vector3.forward,false,false,.02f);
            KitchenChecks.Require(currentCatMotion == "WalkStart" && catMotion["WalkStart"].time < .05f,
                "a new step from idle restarts the walk transition");
            DrivePlayer(Vector3.forward,true,false,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("Run"), "Shift movement plays Run");
            model.held = new Item(Kind.Plate);
            DrivePlayer(Vector3.forward,true,false,.02f);
            KitchenChecks.Require(currentCatMotion == "CarryRun" && catMotion.IsPlaying("CarryRun"), "running with a plate uses CarryRun");
            model.held = null;
            TriggerCatAction("Use");
            KitchenChecks.Require(catMotion.IsPlaying("Use") && world.heldAnchor.parent.name == "hand.R_end",
                "interacting plays the delivered Use clip and props follow the animated hand");
            catActionUntil = 0;
            SetCatMotion("Idle");
        }

        void CheckFengzeBindings()
        {
            var sheet = FindObjectOfType<SceneOrderSheetBinding>();
            KitchenChecks.Require(sheet, "Fengze's ordering sheet marker is present");
            Vector3 target = sheet.transform.TransformPoint(sheet.interactionCenter);
            foreach (Vector3 offset in new[]{new Vector3(-1.2f,0,-.4f),new Vector3(-1.3f,0,.2f),new Vector3(.9f,0,-.5f)})
            {
                Vector3 point = target + offset;
                point.y = .04f;
                if (!ArtCapsuleFits(point)) continue;
                Teleport(point);
                AimWithPlayerCamera(target);
                Physics.SyncTransforms();
                FindFocus();
                if (sheetFocus == sheet) break;
            }
            KitchenChecks.Require(sheetFocus == sheet, "the ordering sheet is reachable with the art walls enabled");
            blockHeldKey = false;
            ApplyInteraction(true,true,false,0f);
            KitchenChecks.Require(tablet.Current == TabletApp.Supply && tablet.IsOpen, "F on the sheet opens the supply page");
            tablet.Close();

            FocusArt(Spot.Pan);
            var first = new HashSet<Renderer>(selectedModelRenderers);
            KitchenChecks.Require(first.Count > 0 && !highlight, "pan 1 uses model highlight");
            FocusArt(Spot.Pan2);
            KitchenChecks.Require(selectedModelRenderers.Count > 0 && !highlight, "pan 2 uses model highlight");
            foreach (Renderer renderer in selectedModelRenderers)
                KitchenChecks.Require(!first.Contains(renderer), "switching pans highlights a different set of models");
        }

        void CheckFourPans()
        {
            TapArt(Spot.BowlShelf);
            Item bowl = model.held;
            bowl.kind = Kind.CutPotato;
            TapArt(Spot.Stove);
            bowl.kind = Kind.CutPotato;
            TapArt(Spot.Stove2);
            foreach (Spot spot in new[] { Spot.Stove, Spot.Stove2 })
            {
                Transform pile = world.placedVisuals[spot].transform.Find("RawPotatoPieces");
                Bounds pot = world.stations[spot].binding.transform.parent.GetComponent<MeshRenderer>().bounds;
                var origin = world.stations[spot].Placement();
                KitchenChecks.Require(pile && Vector3.Distance(origin, pile.position) < .01f && origin.y < pot.center.y &&
                    pile.GetComponentInChildren<MeshRenderer>().bounds.max.y < pot.max.y,
                    "potato strips are centered under the rim of the frying pan: " + spot);
            }
            model.slots[Spot.BowlShelf] = bowl;
            model.held = null;
            WorkArt(Spot.Stove2);
            KitchenChecks.Require(model.At(Spot.Stove2).kind == Kind.CookedPotato && model.At(Spot.Stove).kind == Kind.CutPotato,
                "cooking at frying pan 2 does not process frying pan 1");
            WorkArt(Spot.Stove);
            TapArt(Spot.BowlShelf);
            TapArt(Spot.Stove2);
            KitchenChecks.Require(model.held == bowl && model.held.kind == Kind.CookedPotato && model.At(Spot.Stove2) == null &&
                model.At(Spot.Stove).kind == Kind.CookedPotato, "take the finished side from the selected frying pan");

            model.Reset();
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan);
            model.Tick(12f, false);
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan2);
            model.held = null;
            model.Tick(8.1f, false);
            KitchenChecks.Require(model.PanPhase(Spot.Pan) == 2 && model.PanPhase(Spot.Pan2) == 1,
                "the two baking pans have independent timers");
            RefreshVisuals(true);
            foreach (Spot spot in KitchenModel.BakingSpots)
                KitchenChecks.Require(Array.Exists(world.foodRoot.GetComponentsInChildren<Transform>(),
                    t => t.parent == world.foodRoot && Vector3.Distance(t.position, world.stations[spot].Placement()) < .02f),
                    "cake renders at the selected pan: " + spot);
            Item first = model.CakeInPan(Spot.Pan);
            TapArt(Spot.Pan);
            KitchenChecks.Require(model.held == first && model.CakeInPan(Spot.Pan2) != null, "pan 1 lifts its own cake");
            model.held = null;
            model.Tick(8f, false);
            Item second = model.CakeInPan(Spot.Pan2);
            TapArt(Spot.Pan2);
            KitchenChecks.Require(second != null && model.held == second && model.CakeInPan(Spot.Pan2) == null, "pan 2 lifts its own cake");

            model.Reset();
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan2);
            model.Tick(12f, false);
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan);
            model.Tick(20.1f, false);
            model.held = new Item(Kind.Extinguisher);
            WorkArt(Spot.Pan2);
            KitchenChecks.Require(model.CakeInPan(Spot.Pan2) == null && model.PanPhase(Spot.Pan) == 2,
                "extinguishing baking pan 2 leaves the first cake and its timer alone");
        }

        void CheckSupplyCarton(Transform room)
        {
            foreach (string name in new[] { "deliiver_box1", "deliiver_box1 (1)", "deliiver_box1 (2)", "deliiver_box1 (3)" })
                KitchenChecks.Require(!room.Find(name), "decorative carton removed: " + name);
            if (!model.EconomyEnabled) return;

            KitchenChecks.Require(!world.viewRoot.Find("SupplyCarton"), "an empty order has no visible carton");
            model.held = null;
            int stock = model.flourStock;
            KitchenChecks.Require(model.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Flour), out _), "order one pack of flour");
            RefreshVisuals(true);
            Transform carton = world.viewRoot.Find("SupplyCarton");
            KitchenChecks.Require(carton && carton.GetComponent<MeshRenderer>(), "ordering displays the supply carton");
            TapArt(Spot.SupplyWindow);
            KitchenChecks.Require(!model.commerce.BoxWaiting && model.flourStock == stock + CommerceState.FlourUnitsPerPack &&
                !carton.gameObject.activeSelf, "receiving the order updates stock and clears the supply carton");
            Restart();
        }

        void CheckPlayerStopsAt(BoxCollider obstacle, Vector3 outward)
        {
            Vector3 candidate = obstacle.bounds.center + outward * (.35f + controller.radius +
                Vector3.Dot(obstacle.bounds.extents, new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z))));
            candidate.y = .04f;
            KitchenChecks.Require(ArtCapsuleFits(candidate), "clear approach to " + obstacle.transform.parent.name);
            Teleport(candidate);
            Vector3 bottom = candidate + controller.center + Vector3.up * (controller.radius - controller.height * .5f);
            Vector3 top = bottom + Vector3.up * (controller.height - 2f * controller.radius);
            KitchenChecks.Require(Physics.CapsuleCast(bottom, top, controller.radius, -outward, out var hit, 1.2f,
                ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.collider == obstacle,
                "the named fixture is the first obstacle: " + obstacle.transform.parent.name);

            CollisionFlags contact = CollisionFlags.None;
            for (int i = 0; i < 24 && (contact & CollisionFlags.Sides) == 0; i++)
                contact = controller.Move(-outward * .055f);
            KitchenChecks.Require((contact & CollisionFlags.Sides) != 0 &&
                Vector3.Dot(world.cat.position - obstacle.bounds.center, outward) > controller.radius,
                "the controller stops before entering " + obstacle.transform.parent.name);
        }

        void CheckArtWalkability()
        {
            const float step = .14f;
            const int maxCells = 24000;
            Vector3 start = world.SpawnPosition;
            var visited = new HashSet<Vector2Int> { Vector2Int.zero };
            var pending = new Queue<Vector2Int>();
            pending.Enqueue(Vector2Int.zero);
            Vector2Int[] neighbours = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (pending.Count > 0)
            {
                Vector2Int cell = pending.Dequeue();
                foreach (Vector2Int direction in neighbours)
                {
                    Vector2Int next = cell + direction;
                    if (visited.Contains(next)) continue;
                    Vector3 point = start + step * new Vector3(next.x, 0, next.y);
                    Vector3 halfStep = .5f * step * new Vector3(direction.x, 0, direction.y);
                    if (!ArtCapsuleFits(point) || !ArtCapsuleFits(point - halfStep)) continue;
                    visited.Add(next);
                    pending.Enqueue(next);
                    KitchenChecks.Require(visited.Count < maxCells, "art walkable area is bounded");
                }
            }
            foreach (var station in world.stations.Values)
            {
                Vector3 local = (station.ApproachPosition - start) / step;
                var nearest = new Vector2Int(Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.z));
                bool connected = visited.Contains(nearest);
                foreach (Vector2Int direction in neighbours) connected |= visited.Contains(nearest + direction);
                KitchenChecks.Require(connected && ArtCapsuleFits(station.ApproachPosition), "reachable art station " + station.spot);
            }
        }

        bool ArtCapsuleFits(Vector3 point)
        {
            const float bottomClearance = .045f;
            if (!world.TryArtFloor(point, out Vector3 ground)) return false;
            float radius = controller.radius;
            return !Physics.CheckCapsule(ground + Vector3.up * (radius + bottomClearance),
                ground + Vector3.up * (controller.height - radius + bottomClearance), radius,
                ~(1<<2), QueryTriggerInteraction.Ignore);
        }

        void CheckWorkshopProps(Transform room)
        {
            float plateDiameter = world.RoundPlateArt.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size.x *
                world.RoundPlateArt.GetComponentInChildren<MeshFilter>().transform.localScale.x;
            KitchenChecks.Require(plateDiameter > .44f, "the interactive round plate is enlarged");
            KitchenChecks.Require(room.Find("plate").localScale.x > .40f && room.Find("lid_B (1)"),
                "other authored plates and the trash lid remain in place");
            foreach (string name in new[] { "food_ingredient_dough_base", "food_ingredient_dough_base (1)",
                "food_ingredient_dough_base (2)", "food_ingredient_dough_base (3)", "food_ingredient_dough_base (4)",
                "饼干fbx (6)", "饼干fbx (7)", "饼干fbx (8)",
                "plate (4)", "plate (7)", "plate (13)", "plate (14)", "plate (15)", "plate (16)", "plate (17)", "lid_B",
                "pot_B (2)", "bowl", "pan_A (3)", "pan_A (5)" })
                KitchenChecks.Require(!room.Find(name), "display prop removed: " + name);
            KitchenChecks.Require(room.Find("pot_B_stew").GetComponent<MeshFilter>().sharedMesh ==
                room.Find("pot_B (1)").GetComponent<MeshFilter>().sharedMesh, "stove uses the empty pot mesh");
            Vector3 extinguisher = world.stations[Spot.ExtinguisherShelf].Placement();
            KitchenChecks.Require(world.TryArtFloor(extinguisher, out Vector3 floor) && Mathf.Abs(extinguisher.y - floor.y) < .04f,
                "extinguisher starts on the floor");
            foreach (var tool in new[] { (Spot.ToolShelf, Kind.Mixer), (Spot.ExtinguisherShelf, Kind.Extinguisher) })
            {
                RefreshVisuals(true);
                Transform display = world.placedVisuals[tool.Item1].transform;
                KitchenChecks.Require(tool.Item2 == Kind.Mixer ? display.Find("HandWhisk(Clone)") != null :
                    display.Find("FireExtinguisher(Clone)") != null, "tool is on its station: " + tool.Item2);
                TapArt(tool.Item1);
                KitchenChecks.Require(model.held.kind == tool.Item2 && model.At(tool.Item1) == null &&
                    world.heldAnchor.GetComponentInChildren<MeshRenderer>(), "tool can be picked up: " + tool.Item2);
                if (tool.Item2 == Kind.Mixer)
                {
                    TapArt(Spot.Board);
                    TapArt(Spot.Stove);
                    KitchenChecks.Require(model.held.kind == Kind.Mixer && model.At(Spot.Board) == null && model.At(Spot.Stove) == null,
                        "a whisk cannot be left on the chopping board or in the frying pan");
                    FloorTarget whisk = PlaceArtItem("kitchentable_A_large", Spot.PlateShelf);
                    FocusLooseArt(whisk, world.cat.position);
                    KitchenChecks.Require(selectedModelRenderers.Count > 0 && !highlight, "portable item highlights its mesh without a frame");
                    model.held = new Item(Kind.Potato);
                    TapCurrentArt();
                    KitchenChecks.Require(model.held.kind == Kind.Potato && floorItems.Contains(whisk), "objects cannot be stacked on a countertop item");
                    model.held = null;
                    TapCurrentArt();
                    KitchenChecks.Require(model.held.kind == Kind.Mixer && !floorItems.Contains(whisk), "F picks up the exact freely placed object");
                    whisk = PlaceArtItem("kitchencounter_outercorner (3)", Spot.Delivery);
                    FocusLooseArt(whisk, world.cat.position);
                    TapCurrentArt();
                    KitchenChecks.Require(model.held.kind == Kind.Mixer, "a clear patch beside the serving area also supports free placement");
                    model.Press(tool.Item1);
                    RefreshVisuals(true);
                    continue;
                }
                TapArt(tool.Item1);
                KitchenChecks.Require(model.held == null && model.At(tool.Item1).kind == tool.Item2, "tool can be returned: " + tool.Item2);
            }
        }

        void CheckAimedPlacementAndHud()
        {
            hudView.Refresh(true);
            KitchenChecks.Require(hudView.Frame.Find(HudLayout.Crosshair).gameObject.activeSelf, "the center reticle is visible");
            foreach (string name in new[] { HudLayout.HeldCard, HudLayout.InteractionCard, HudLayout.Controls, HudLayout.Message })
                KitchenChecks.Require(!hudView.Frame.Find(name).gameObject.activeSelf, "old bottom prompt hidden: " + name);

            Item bowl = new Item(Kind.Bowl);
            model.held = bowl;
            Vector3 approach = world.stations[Spot.Board].ApproachPosition;
            Teleport(approach);
            Bounds board = world.kitchenArtRoot.Find("cuttingboard").GetComponent<MeshRenderer>().bounds;
            Bounds table = world.kitchenArtRoot.Find("kitchencounter_outercorner (2)").GetComponent<MeshRenderer>().bounds;
            Vector3 aimed = new Vector3(board.max.x + .19f, table.max.y, board.center.z - .08f);
            AimWithPlayerCamera(aimed);
            Physics.SyncTransforms();
            FindFocus();
            KitchenChecks.Require(countertopAimed, "the clear surface just beside the board is recognized");
            Vector3 surfaceHit = placementPoint;
            TapCurrentArt();
            KitchenChecks.Require(model.held == null, "iron bowl can be set down beside the board: " + model.message + " " + world.Countertops.FitDiagnostic);
            FloorTarget placed = floorItems.Find(target => target.item == bowl);
            KitchenChecks.Require(placed && placed.onCountertop && FlatDistance(placed.transform.position, surfaceHit) < .001f,
                "the bowl's center is at the point under the reticle");
            FocusLooseArt(placed, approach);
            TapCurrentArt();

            Teleport(world.SpawnPosition);
            AimWithPlayerCamera(world.SpawnPosition + new Vector3(.55f, -.055f, .58f));
            Physics.SyncTransforms();
            FindFocus();
            KitchenChecks.Require(groundAimed, "reticle detects a clear nearby floor");
            Vector3 groundHit = placementPoint;
            TapCurrentArt();
            placed = floorItems.Find(target => target.item == bowl);
            KitchenChecks.Require(placed && !placed.onCountertop && FlatDistance(placed.transform.position, groundHit) < .001f,
                "floor placement also uses the reticle position");
            FocusLooseArt(placed, world.SpawnPosition);
            TapCurrentArt();
            KitchenChecks.Require(model.held == bowl, "the exact bowl can be picked up again");
            model.held = null;
            RefreshVisuals(true);
        }

        void CheckFoodStock()
        {
            StationTarget jam = world.stations[Spot.StrawberryShelf];
            StationTarget cream = world.stations[Spot.CreamShelf];
            KitchenChecks.Require(jam.transform.parent == cream.transform.parent && jam.transform.parent.name == "fridge_B" &&
                jam.position.y > cream.position.y, "jam and cream are bound to two separate fridge shelves");
            foreach (Spot spot in new[] { Spot.Flour, Spot.PotatoShelf, Spot.HamShelf, Spot.FlossShelf, Spot.ChocolateShelf,
                Spot.StrawberryShelf, Spot.CreamShelf })
                KitchenChecks.Require(world.StockVisual(world.stations[spot]).GetComponentInChildren<MeshRenderer>(), "modeled stock display: " + spot);

            foreach (var stock in new[] { (Spot.PotatoShelf, "crate"), (Spot.FlossShelf, "crate (1)"),
                (Spot.ChocolateShelf, "crate (4)"), (Spot.HamShelf, "crate (5)") })
            {
                Transform display = world.StockVisual(world.stations[stock.Item1]);
                MeshRenderer crate = display.parent.GetComponent<MeshRenderer>();
                KitchenChecks.Require(crate && crate.enabled && crate.name == stock.Item2 &&
                    crate.GetComponent<MeshFilter>().sharedMesh.name == "crate",
                    "stock sits inside the original visible warehouse crate: " + stock.Item1);
            }

            model.shelfStock[Ingredient.Ham] = 1;
            TapArt(Spot.HamShelf);
            KitchenChecks.Require(model.held.kind == Kind.Ham && model.shelfStock[Ingredient.Ham] == 0 &&
                world.heldAnchor.GetComponentInChildren<MeshFilter>(), "the warehouse crate gives one whole ham");
            model.held = null;
            if (!model.EconomyEnabled) { Restart(); return; }

            KitchenChecks.Require(model.shelfStock[Ingredient.Floss] == 0 && model.shelfStock[Ingredient.Chocolate] == 0,
                "floss and chocolate still require a restock at the start of economy mode");
            model.shelfStock[Ingredient.Chocolate] = 1;
            TapArt(Spot.ChocolateShelf);
            KitchenChecks.Require(model.held == null && model.shelfStock[Ingredient.Chocolate] == 1,
                "the chocolate crate cannot create a bowl");
            TapArt(Spot.BowlShelf);
            Item reusableBowl = model.held;
            foreach (var portion in new[] { (Ingredient.Chocolate, Spot.ChocolateShelf, Kind.ChoppedChocolate),
                (Ingredient.Floss, Spot.FlossShelf, Kind.FlossJar), (Ingredient.Strawberry, Spot.StrawberryShelf, Kind.StrawberryJar),
                (Ingredient.Cream, Spot.CreamShelf, Kind.CreamBottle) })
            {
                model.shelfStock[portion.Item1] = 1;
                TapArt(portion.Item2);
                KitchenChecks.Require(model.held == reusableBowl && model.held.kind == portion.Item3 && model.shelfStock[portion.Item1] == 0 &&
                    Array.Exists(world.heldAnchor.GetComponentsInChildren<Transform>(), t => t.name == "SmallBowl"),
                    "stock fills the one existing white bowl: " + portion.Item1);
                if (portion.Item1 != Ingredient.Cream)
                    KitchenChecks.Require(model.Press(Spot.Trash) && reusableBowl.kind == Kind.SmallBowl,
                        "discarding the filling preserves the bowl");
            }
            FloorTarget whipping = PlaceArtItem("kitchencounter_outercorner (4)", Spot.Board);
            Vector3 approach = world.cat.position;
            TapArt(Spot.ToolShelf);
            FocusLooseArt(whipping, approach);
            blockHeldKey = false;
            ApplyInteraction(true, true, false, 1f);
            ApplyInteraction(true, false, false, 1f);
            KitchenChecks.Require(whipping.item.kind == Kind.WhippedCream, "cream whips on a free countertop");
            model.held = null;
            FocusLooseArt(whipping, approach);
            TapCurrentArt();
            var plate = new Item(Kind.Plate);
            var cake = new Item(Kind.OpenCake);
            plate.cakes.Add(cake);
            model.slots[Spot.PlateShelf] = plate;
            RefreshVisuals(true);
            TapArt(Spot.PlateShelf);
            KitchenChecks.Require(model.held == reusableBowl && model.held.kind == Kind.SmallBowl && cake.contents.Contains(Ingredient.Cream) &&
                Array.Exists(world.placedVisuals[Spot.PlateShelf].GetComponentsInChildren<Transform>(), t => t.name == "CakeCreamPieces"),
                "whipped cream is shown on the cake and the bowl is left empty");
            Restart();
        }

        void FocusArt(Spot spot)
        {
            var station = world.stations[spot];
            KitchenChecks.Require(station.binding && station.binding.placement, "art binding is present for " + spot);
            Physics.SyncTransforms();
            KitchenChecks.Require(world.TryArtFloor(station.ApproachPosition, out _), "walkable approach for " + spot);
            Teleport(station.ApproachPosition);
            AimWithPlayerCamera(station.AimPosition);
            Physics.SyncTransforms();
            FindFocus();
            if (focus != station)
            {
                Ray ray = world.cameraView.ViewportPointToRay(new Vector3(.5f, .5f));
                Physics.Raycast(ray, out RaycastHit hit, 9f, ~(1<<2), QueryTriggerInteraction.Collide);
                throw new InvalidOperationException($"aiming at {spot} selected {(focus ? focus.spot.ToString() : "nothing")}; first hit {hit.collider?.name} {hit.point}; player {world.cat.position}; camera {ray.origin}; aim {station.AimPosition}; target bounds {station.GetComponent<BoxCollider>().bounds}; clear {ClearInteractionLine(station.AimPosition)}");
            }
        }

        void AimWithPlayerCamera(Vector3 target)
        {
            Vector3 flat = target - world.cat.position;
            yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            pitch = 32f;
            for (int i = 0; i < 16; i++)
            {
                MoveCamera(true);
                Vector3 direction = (target - world.cameraView.transform.position).normalized;
                yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                pitch = ClampCameraPitch(-Mathf.Asin(direction.y) * Mathf.Rad2Deg);
            }
            MoveCamera(true);
        }

        void TapArt(Spot spot)
        {
            FocusArt(spot);
            TapCurrentArt();
        }

        void TapCurrentArt()
        {
            blockHeldKey = false;
            ApplyInteraction(true, true, false, 0f);
            RefreshVisuals(true);
        }

        FloorTarget PlaceArtItem(string tableName, Spot near)
        {
            Transform table = world.kitchenArtRoot.Find(tableName);
            Bounds bounds = table.GetComponentInChildren<MeshRenderer>().bounds;
            Teleport(world.stations[near].ApproachPosition);
            float[] offsets = { 0f, -.07f, .07f, -.14f, .14f, -.21f, .21f, -.28f, .28f, -.35f, .35f, -.42f, .42f };
            Item item = model.held;
            KitchenChecks.Require(item != null, "holding an item to place on " + tableName);
            var attempts = new HashSet<string>();
            foreach (float z in offsets)
            foreach (float x in offsets)
            {
                Vector3 position = new Vector3(bounds.center.x + bounds.size.x * x, bounds.max.y + .055f,
                    bounds.center.z + bounds.size.z * z);
                if (!world.Countertops.Trace(new Ray(position, Vector3.down), out RaycastHit hit) ||
                    hit.collider.name != tableName || !KitchenCountertops.IsTable(hit)) continue;
                AimWithPlayerCamera(hit.point);
                Physics.SyncTransforms();
                FindFocus();
                if (!countertopAimed || Vector3.Distance(placementPoint,hit.point) > .14f) continue;
                TapCurrentArt();
                if (model.held == null) return floorItems.Find(target => target.item == item && target.onCountertop);
                attempts.Add(world.Countertops.FitDiagnostic ?? model.message);
            }
            throw new InvalidOperationException("No reachable empty position for " + item.Name + " on " + tableName + " " + bounds +
                ": " + model.message + " [" + string.Join("; ", attempts) + "]");
        }

        void FocusLooseArt(FloorTarget item, Vector3 approach)
        {
            Teleport(approach);
            Physics.SyncTransforms();
            AimWithPlayerCamera(item.GetComponent<BoxCollider>().bounds.center);
            Physics.SyncTransforms();
            FindFocus();
            if (floorFocus != item)
            {
                Ray ray = world.cameraView.ViewportPointToRay(new Vector3(.5f, .5f));
                Physics.Raycast(ray, out RaycastHit hit, 9f, ~(1 << 2), QueryTriggerInteraction.Collide);
                throw new InvalidOperationException($"Cannot select tabletop {item.name} at {item.transform.position}: first hit {hit.collider?.name}, {hit.point}; player {world.cat.position}");
            }
        }

        void WorkArt(Spot spot)
        {
            FocusArt(spot);
            blockHeldKey = false;
            KitchenChecks.Require(ApplyInteraction(true, true, false, 1f), "F starts processing at " + spot);
            KitchenChecks.Require(ApplyInteraction(true, false, false, 1f), "F continues processing at " + spot);
            RefreshVisuals(true);
        }

    }
}




