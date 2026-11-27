using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        IEnumerator CheckCookbook()
        {
            TutorialRequire(!TryToggleCookbook(), "cookbook is gated before starting");
            yield return new WaitForSecondsRealtime(.6f);
            openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.6f);
            fishOpening.Page.PlayerName.text = "菜谱核对";
            fishOpening.Page.ShopName.text = "小店";
            fishOpening.Page.Confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.5f);
            // Keep actual customer flow and start gates; only deterministic clock tests ignore desktop focus.
            cookbookDiagnosticFocus=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-cookbook-no-key-injection")>=0;
            firstDay.TryConfirmNames("菜谱核对", "小店", out _);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(ArtistTutorialBridge).GetField("openingDone", flags).SetValue(artistTutorial, true);
            typeof(ArtistTutorialBridge).GetField("introPracticeRead", flags).SetValue(artistTutorial, true);
            artistTutorial.Sync();
            ObserveFirstDayMovement(Vector3.zero,Vector3.right,90,10.1f);
            TutorialSkipConfirmed();
            artistTutorial.Sync();
            bool opened=TryOpenDoor();TutorialRequire(opened, "open the shop through the formal flow: started="+started+", stage="+firstDay.Stage+", paused="+Paused+", message="+model.message);
            TutorialRequire(businessSaves.TryRead(out var openingSave,out _)&&openingSave.phase=="Opening","opening replaces the pre-open checkpoint rather than resuming practice after reopening");
            for (int i = 0; i < 8; i++) TickCustomerArrival(2);
            TutorialRequire(!model.WaitingForCustomer && model.AutoCustomerFlow, "customer arrives and automatic customer flow is enabled");
            HandleCookbookInput();
            cookingHud.Refresh();
            var button = cookingHud.Page.photoButton.transform.parent.Find("Cookbook entry").GetComponent<Button>();
            TutorialRequire(button.gameObject.activeInHierarchy &&
                ((RectTransform)button.transform).anchoredPosition.y < ((RectTransform)cookingHud.Page.photoButton.transform).anchoredPosition.y,
                "the cookbook entry is active below the camera button");
            int unavailable=0;button.GetComponent<NiniUI.BasicMotion.BasicButtonInteraction>().onUnavailable.AddListener(()=>unavailable++);
            button.onClick.Invoke();
            TutorialRequire(CookbookOpen && Paused, "HUD click acquires the unified pause immediately");
            TutorialRequire(cookbookOrder == model.Order &&
                CookbookRecipes.Find(cookbookOrder.cakes[0]).Id == "P01", "first order resolves from actual target ingredients");
            TutorialRequire(CookbookRecipes.RawIconKeys(CookbookRecipes.Find(cookbookOrder.cakes[0]))
                .SequenceEqual(new[] { "F", "T" }), "potato order uses the two raw icons");
            yield return CaptureOpening("cookbook-p01.png");
            TutorialRequire(unavailable==0,"accepted immediate cookbook entry does not emit disabled feedback after bounce");

            foreach (var pan in KitchenModel.BakingSpots)
            {
                model.held = new Item(Kind.Batter);
                TutorialRequire(model.Press(pan), "batter is poured into a real pan");
                model.Tick(1,false);
            }
            model.Tick(2, false);
            float firstPan = model.BakeTimeAt(Spot.Pan);
            float secondPan = model.BakeTimeAt(Spot.Pan2);
            float waited = model.waitingTime;
            model.Tick(PauseGate.BusinessDelta(5, Inputs), false);
            TutorialRequire(model.BakeTimeAt(Spot.Pan) == firstPan && model.BakeTimeAt(Spot.Pan2) == secondPan &&
                model.waitingTime == waited, "both pan clocks and customer wait stay frozen in the cookbook");
            menuOpen = true;
            TutorialRequire(!TryToggleCookbook(), "covered cookbook cannot consume the pause menu input");
            menuOpen = false;
            TutorialRequire(TryToggleCookbook() && !Paused, "closing releases only the cookbook pause");
            model.Tick(PauseGate.BusinessDelta(1, Inputs), false);
            TutorialRequire(model.BakeTimeAt(Spot.Pan) == firstPan + 1 && model.BakeTimeAt(Spot.Pan2) == secondPan + 1 &&
                model.waitingTime == waited + 1, "resumes from the remaining time");

            yield return CheckCookbookProgramGuards();
            model.ClearPracticeItems();

            var firstRoundOrders = model.book.orders.ToArray();
            TutorialRequire(firstRoundOrders.Length == 3 && firstRoundOrders.Sum(order => order.CakeCount) == 4,
                "formal first round has three orders and four cakes");
            foreach (var order in firstRoundOrders)
            {
                model.WaitingForCustomer = false;
                yield return null;
                TutorialRequire(TryToggleCookbook() && cookbookOrder == order && cookbookLine == 0, "new order starts on its first plate");
                TutorialRequire(TryToggleCookbook(), "close reference page before delivery");
                if(model.book.index==1)yield return BuyCookbookFirstRoundIngredients();
                foreach (var filling in order.cakes.Reverse())
                {
                    ProduceCookbookCheckPlate(filling);
                    TutorialRequire(model.Press(Spot.Delivery),"real first-round produced plate is accepted at counter");
                    if (model.served) continue;
                    yield return null;
                    TutorialRequire(TryToggleCookbook() && cookbookLine == 0 &&
                        model.ReadDeliveredOrderLines().SequenceEqual(new[] { false, true }), "delivering plate 2 selects plate 1");
                    TutorialRequire(TrySelectCookbookLine(1) && TryToggleCookbook(), "can review a delivered plate");
                    yield return null;
                    TutorialRequire(TryToggleCookbook() && cookbookLine == 1, "same order reopening retains manual selection");
                    TutorialRequire(TryToggleCookbook(), "close before delivering the other plate");
                }
                yield return null;
                TutorialRequire(TryToggleCookbook() && cookbookOrder == null, "served order shows the empty page");
                TutorialRequire(TryToggleCookbook(), "close the empty page before advancing");
                TutorialRequire(model.AdvanceCustomerAfterServing(), "customer advances after complete delivery");
            }

            model.held = null;
            while (model.moneyOnTable > 0)
                TutorialRequire(model.Press(Spot.Delivery), "collect a pending payment through the real counter");
            TutorialRequire(model.AllOrdersDone && model.Business.Closed, "the first round reaches closing after the fourth plate and all payments");
            TutorialRequire(model.balance==540&&model.TodayReceipts==500&&model.reviews.Entries.Count()==3&&model.reviews.Entries.All(r=>r.stars==5),"three actual recipes and four cakes close with 500 receipts, 60 purchase cost, 100 fee and 540 balance; three perfect reviews");
            TickBusinessPersistence();

            foreach (bool sameFlavor in new[] { false, true })
            {
                var unique = firstRoundOrders[2];
                var order = sameFlavor
                    ? new OrderDef { id = "cookbook-check", cakes = new[] { unique.cakes[0], unique.cakes[0] } }
                    : unique;
                customerArrival.Reset();
                model = new KitchenModel(settings, new[] { order }, enableEconomy: true, shareSingleBowl: true);
                model.SetBusinessOpen(true);
                model.AutoCustomerFlow = true;
                BindBusinessSignals();
                DeliverCookbookCheckPlate(order.cakes[0]);
                yield return null;
                TutorialRequire(TryToggleCookbook(), "isolated double order opens after delivery");
                TutorialRequire(cookbookLine == 1 && model.ReadDeliveredOrderLines().SequenceEqual(new[] { true, false }),
                    "delivering plate 1 selects plate 2, including identical flavors");
                ResetCookbook();
                TutorialRequire(!CookbookOpen && cookbookOrder == null, "reset releases the pause and clears the selection");
            }

            var cream = CookbookRecipes.Find(new[] { Ingredient.Cream, Ingredient.Cream });
            TutorialRequire(cream.Id == "P11" && CookbookRecipes.RawIconKeys(cream).SequenceEqual(new[] { "F", "C" }) &&
                CookbookRecipes.Steps(cream).Count(step => step.title == "加入盘内") == 2,
                "double cream has one icon and two separate prep/add cycles");
            var triple = CookbookRecipes.Find(new[] { Ingredient.Cream, Ingredient.Strawberry, Ingredient.Chocolate });
            TutorialRequire(triple.Id == "P12" && CookbookRecipes.Steps(triple).Count() == 9,
                "dessert triple uses the complete scrollable step sequence");
            yield return null;
            TutorialRequire(TryToggleCookbook(), "open a page to validate the long recipe layout");
            cookbook.Present(CookbookDiagnosticSnapshot(triple));
            Canvas.ForceUpdateCanvases();
            var scroll = cookbook.GetComponentInChildren<ScrollRect>();
            TutorialRequire(scroll.content.rect.height > scroll.viewport.rect.height &&
                scroll.verticalNormalizedPosition > .98f, "long recipe overflows the viewport and begins at the top");
            yield return CaptureOpening("cookbook-p12-top.png");
            scroll.verticalNormalizedPosition = 0f;
            yield return null;
            TutorialRequire(scroll.verticalNormalizedPosition < .02f, "the end of the recipe is reachable");
            yield return CaptureOpening("cookbook-p12-end.png");
            var pendingBack=cookbook.GetComponentsInChildren<NiniUI.BasicMotion.BasicButtonInteraction>(true).First();
            pendingBack.TryActivate();
            ApplyRestoredBusiness(KitchenModel.RestoreBusiness(openingSave,settings),openingSave);
            TutorialRequire(!CookbookOpen&&cookbookOrder==null&&!pendingBack.Busy,"restoring opening save closes page, cancels pending callbacks and drops old order/run selection");
            yield return null;
            model.WaitingForCustomer=false;artistTutorial.Sync();
            TutorialRequire(TryToggleCookbook()&&cookbookLine==0,"restored order begins with first reference plate");
            TutorialRequire(model.Business.TryCash("cookbook-bankruptcy-check",-500,"isolated lifecycle verification"),"actual cash transaction reaches bankruptcy threshold");
            TutorialRequire(IsBankrupt&&!CookbookOpen&&!TryToggleCookbook(),"bankruptcy immediately closes and blocks reference page");
            string previousRun=model.Business.data.runId;
            TutorialRequire(RestartAfterBankruptcy()&&model.Business.data.runId!=previousRun&&!CookbookOpen&&cookbookOrder==null,"bankruptcy restart owns a fresh run without stale reference page");
            ResetCookbook();
        }

        void DeliverCookbookCheckPlate(Ingredient[] filling)
        {
            var cake = new Item(Kind.FoldedCake);
            cake.contents.AddRange(filling);
            var plate = new Item(Kind.Plate);
            plate.cakes.Add(cake);
            model.held = plate;
            TutorialRequire(model.Press(Spot.Delivery), "real delivery accepts a folded cake on a plate");
        }
    }
}
