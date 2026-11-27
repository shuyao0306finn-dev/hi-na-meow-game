using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
 bool tutorialIntegrationCheck;
 IEnumerator RunTutorialIntegrationCheck() {
 Directory.CreateDirectory(EvidenceDirectory);
 var stack=new System.Collections.Generic.Stack<IEnumerator>();stack.Push(CheckTutorialIntegration());
 while(stack.Count>0){var check=stack.Peek();bool more;try{more=check.MoveNext();}catch(Exception e){Debug.LogException(e);FinishSmoke(false,e.ToString());yield break;}if(!more){stack.Pop();continue;}if(check.Current is IEnumerator nested){stack.Push(nested);continue;}yield return check.Current;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-exterior-walk-only")>=0){FinishSmoke(true,"Exterior only: actual controller street walking, object collision, closed park boundary and preserved indoor return.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shop-feedback-only")>=0){FinishSmoke(true,Array.IndexOf(Environment.GetCommandLineArgs(),"-shop-route-only")>=0?"Route/closing only: outside customer turns, departure survives closing and next preparation, optional free exploration.":Array.IndexOf(Environment.GetCommandLineArgs(),"-shop-cards-only")>=0?"Cards only: per-card free learning, original gray/color layout and ordering handoff.":"Focused shop feedback: per-card learning, original gray/color layout, outside customer turns and optional closing exploration.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-name-confirm-only")>=0){FinishSmoke(true,"Name confirmation only: real pointer boss/shop confirmation and next tutorial boundary.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cookbook-only")>=0){FinishSmoke(true,Array.IndexOf(Environment.GetCommandLineArgs(),"-cookbook-no-key-injection")>=0?"Cookbook program checks passed. Physical-key recheck is BLOCKED pending real input; final artist UI remains pending.":"Cookbook order lines, pause, recipe data and UI reset.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-feedback-visuals-only")>=0){FinishSmoke(true,Array.IndexOf(Environment.GetCommandLineArgs(),"-feedback-closing-only")>=0?"Closing-only checks: final payment guidance, real pointer camera, ledger continuation, centered controls and next day.":"Focused feedback: inline teaching, real pointer camera/closing controls, complete order art, authored fire, smoke mixing/extinguish and smaller progress.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-earth-bowl-only")>=0){FinishSmoke(true,"Terracotta/white bowl independence, original practice flow, type gates, cleanup, stage snapshots and in-app ingredient teaching.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-start-footer-only")>=0){FinishSmoke(true,"Opening footer only: recipe removed, settings/quit larger and adjacent.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fengze-layout-only")>=0){FinishSmoke(true,"Fengze scene integration: station anchors, appliance focus, actual entrance route, one gameplay camera and exterior rendering.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-merge-ui-audio-only")>=0){FinishSmoke(true,"Merge conflicts only: shared animated buttons retain one action and one audio event, cancellation and real tablet navigation.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recipe-style-only")>=0){FinishSmoke(true,"Recipe footer style only: ZCOOL font, light fill, thin brown outline and visual comparison with adjacent native buttons.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recipe-cat-motion-only")>=0){FinishSmoke(true,"Focused recipe ZCOOL font and four cat-card interactions, selection callbacks and cancellation.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-ordering-buttons-only")>=0){FinishSmoke(true,"Focused ordering, learned-only list, portion payments, saved reservations, four start/eight tablet motions and new food icons/stock colours.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-playtest-feedback-only")>=0){FinishSmoke(true,"Focused reported feedback: appliance body hit/reach, scene-backed pages, arrival-triggered magic fridge and Wang closing flow.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-processing-ui-only")>=0){FinishSmoke(true,"Delivered processing UI reads real two-second operations, both stoves, both extinguishers, portable mixing, wash and pause/completion; processing-only checks.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-new-items-ui-only")>=0||Array.IndexOf(Environment.GetCommandLineArgs(),"-fridge-guidance-fix-only")>=0){FinishSmoke(true,"Focused current changes: free card learning and/or restored safety/payment guidance with real fridge/freezer interaction bindings.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-baking-timer-size-only")>=0){FinishSmoke(true,"Baking timer size only: both cards reduced twenty percent, aligned to real pans with no overlap or cropped edges.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-baking-timer-ui-only")>=0){FinishSmoke(true,"Delivered baking timer follows two real pans independently, five-second stages, pause gate, pickup, extinction and recovery; timer-only checks.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-pause-ui-only")>=0){FinishSmoke(true,"Delivered pause menu, command routing, real paused clocks, restart confirmation and cancelled click feedback; focused pause checks only.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-reviews-ui-only")>=0){FinishSmoke(true,"Mailbox page, durable replies, latest-twenty shop score, camera photo ownership and recovery; focused mailbox checks only.");yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rankings-ui-only")>=0){FinishSmoke(true,"Artist ranking page integrated with authoritative business values, independent display memories and existing save checkpoints; focused ranking checks only.");yield break;}
 FinishSmoke(true,Array.IndexOf(Environment.GetCommandLineArgs(),"-character-preview-only")>=0 ? "Character appearance previews only; gameplay assertions are in the separate characters-only run." : Array.IndexOf(Environment.GetCommandLineArgs(),"-characters-only")>=0 ? "Four card identities and delivered player models, shared Biscuit actions and bowl anchor, three actual customer models and arrival-gated orders." : Array.IndexOf(Environment.GetCommandLineArgs(),"-paw-cursor-only")>=0 ? "Paw cursor texture, hotspot, menu visibility, lock/release and pointer click." : Array.IndexOf(Environment.GetCommandLineArgs(),"-sink-water-only")>=0 ? "Sink basin and draining board interaction, larger water smoke and temporary held-bowl hiding." : Array.IndexOf(Environment.GetCommandLineArgs(),"-carton-guidance-only")>=0 ? "Detailed supply box and pre-open-only tutorial with strawberry magical fridge exception." : Array.IndexOf(Environment.GetCommandLineArgs(),"-freezer-collision-only")>=0 ? "Customer/player collision, delivered freezer UI transactions, raw chocolate model and chopping workflow." : Array.IndexOf(Environment.GetCommandLineArgs(),"-kitchen-feedback2-only")>=0 ? "Kitchen feedback: bowl/whisk positions, real one-time burnt/fire guidance, segmented pot clock, mixing/water effects, stock visibility and freezer routing." : Array.IndexOf(Environment.GetCommandLineArgs(),"-tutorial-feedback-only")>=0 ? "Feedback only: ten-second exploration, interactive pages hide tutorial, first-order cooking has no repeated guidance, payment reminder retained." : "Tutorial UI: intro/name/move/practice/skip; pre-open order gate; same bowl jam and filling; 10/15/20 baking boundaries.");
 }
 IEnumerator CheckTutorialFeedback(){
 var idleDirector=new FirstDayDirector();idleDirector.Begin();idleDirector.TryConfirmNames("老板","小店",out _);
 TutorialRequire(!idleDirector.ObserveMovement(0,0,false,false) && idleDirector.Stage==PreOpenStage.Move,"idle exploration cannot finish before time gate");
 TutorialRequire(idleDirector.ObserveMovement(0,0,true,false) && idleDirector.Stage==PreOpenStage.Practice,"ten-second timer may finish exploration without forcing more button presses");
 yield return new WaitForSecondsRealtime(.6f);
 openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();
 yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="反馈核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();
 yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("反馈核对","小店",out _);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 artistTutorial.Sync();
 ObserveFirstDayMovement(Vector3.zero,Vector3.right*.6f,20,.1f);artistTutorial.Sync();
 TutorialRequire(firstDay.Stage==PreOpenStage.Move && artistTutorial.CurrentId=="TXT-OPEN-05A","one movement and camera input cannot skip ten-second exploration");
 tablet.Open();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.3f);
 float pausedTime=explorationElapsed;ObserveFirstDayMovement(Vector3.zero,Vector3.zero,0,4);
 TutorialRequire(explorationElapsed==pausedTime && !artistTutorial.Adapter.page.gameObject.activeInHierarchy,"tablet pauses exploration and removes tutorial graphics");
 yield return CaptureOpening("01_平板优先_对白隐藏.png");
 tablet.Close();artistTutorial.Sync();yield return null;
 while(explorationElapsed<9.9f){ObserveFirstDayMovement(Vector3.zero,Vector3.zero,0,Mathf.Min(Time.unscaledDeltaTime,9.9f-explorationElapsed));artistTutorial.Sync();yield return null;}
 TutorialRequire(firstDay.Stage==PreOpenStage.Move && artistTutorial.CurrentId=="TXT-OPEN-05A","exploration remains free before ten seconds");
 yield return CaptureOpening("02_自由探索未满十秒.png");
 ObserveFirstDayMovement(Vector3.zero,Vector3.zero,0,.11f);artistTutorial.Sync();
 TutorialRequire(firstDay.Stage==PreOpenStage.Practice && artistTutorial.CurrentId=="TXT-OPEN-06","next dialogue starts only after full ten seconds");
 yield return ReadTutorial("TXT-OPEN-06");TutorialSkipConfirmed();TryOpenDoor();TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);artistTutorial.Sync();yield return null;
 TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy && cookingHud.Page.orderRoot.activeInHierarchy,"first customer order appears without repeated tutorial");
 model.held=new Item(Kind.Batter,true);model.Press(Spot.Pan);artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"first-order pour has no tutorial");
 model.Tick(10.1f,false);artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"first-order cooked cake has no repeated tutorial");
 model.Tick(10f,false);artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"first-order cooking hazards do not reintroduce removed tutorial");
 model.held=new Item(Kind.Extinguisher);model.Work(Spot.Pan,2.1f);model.held=null;
 var dish=new Item(Kind.Plate);var cake=new Item(Kind.FoldedCake);cake.contents.Add(Ingredient.Potato);dish.cakes.Add(cake);model.held=dish;model.Press(Spot.Delivery);artistTutorial.Sync();
 TutorialRequire(artistTutorial.CurrentId=="TUT-08" && artistTutorial.Adapter.page.gameObject.activeInHierarchy,"first-order payment reminder is preserved");
 yield return CaptureOpening("03_第一单交付后收钱提示.png");
 // Isolate the reported second-order tablet state; previous receipt remains independent.
 yield return ReadTutorial("TUT-08");model.held=null;model.Press(Spot.Delivery);TickCustomerArrival(0);model.book.index=1;model.WaitingForCustomer=false;
 artistTutorial.Sync();yield return ReadTutorial("TUT-09");artistTutorial.Sync();
 tablet.Open();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.3f);
 TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"second-order tablet hides every tutorial graphic");
 ClickTabletControl(2);yield return new WaitForSecondsRealtime(.35f);artistTutorial.Sync();
 TutorialRequire(tablet.Current==TabletApp.Unlocks && !artistTutorial.Adapter.page.gameObject.activeInHierarchy,"real pointer reaches Unlocks without blocked UI");
 yield return CaptureOpening("04_上新界面可点击_无遮挡.png");
 tablet.Close();artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TXT-SUP-03","unread free-teaching dialogue resumes after closing tablet");
 int money=model.balance;yield return ReadTutorial("TXT-SUP-03");
 TutorialRequire(SupplyGuideState.AllFiveUnlocked(model)&&model.balance==money,"moving teaching outside tablet preserves free unlock results");
 OpenColdStorage();artistTutorial.Sync();yield return null;TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"cold-storage page also takes priority");CloseColdStorage();
 menuOpen=true;artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"pause menu also takes priority");menuOpen=false;
 tablet.Open();tabletPhotos.OpenCamera();artistTutorial.Sync();yield return null;TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"photo page also takes priority");tabletPhotos.Close();tablet.Close();
 }
 IEnumerator CheckTutorialOverlay(){
 yield return new WaitForSecondsRealtime(.6f);
 openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();
 yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="界面核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();
 yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("界面核对","小店",out _);firstDay.ObserveMovement(.6f,20);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 typeof(ArtistTutorialBridge).GetField("introPracticeRead",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 TutorialSkipConfirmed();TryOpenDoor();TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);
 model.book.index=1;tablet.Open();tablet.OpenApp(TabletApp.Unlocks);artistTutorial.Sync();yield return new WaitForSecondsRealtime(.4f);
 TutorialRequire(artistTutorial.CurrentId=="TXT-SUP-03" && !artistTutorial.Adapter.page.ExternalModal,"supply teaching is readable over tablet");
 TutorialRequire(artistTutorial.Adapter.page.transform.GetSiblingIndex()==artistTutorial.Adapter.page.transform.parent.childCount-1,"supply dialogue is above tablet artwork");
 yield return CaptureOpening("05_上新教程位于平板上层.png");
 }
 void TutorialRequire(bool value,string text){KitchenChecks.Require(value,text);Debug.Log("TUTORIAL_CHECK "+text);}
 IEnumerator ReadTutorial(string id) {
 TutorialRequire(artistTutorial.CurrentId==id,"expected tutorial "+id+" actual="+artistTutorial.CurrentId);
 for(int i=0;i<150 && artistTutorial.CurrentId==id && !artistTutorial.Adapter.page.DialogueRead && !artistTutorial.Adapter.page.namePanel.activeSelf;i++){
 artistTutorial.Adapter.page.Advance();yield return null;}
 }
 IEnumerator CheckTutorialIntegration(){
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-exterior-walk-only")>=0){yield return CheckExteriorWalking();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shop-feedback-only")>=0){yield return CheckShopFeedback();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-name-confirm-only")>=0){yield return CheckNameConfirmation();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-feedback-visuals-only")>=0){yield return CheckVisualFeedback();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-earth-bowl-only")>=0){yield return CheckEarthBowl();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-start-footer-only")>=0){yield return CheckStartFooter();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cookbook-only")>=0){yield return CheckCookbook();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fengze-layout-only")>=0){yield return CheckFengzeLayout();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-merge-ui-audio-only")>=0){yield return CheckOrderingButtons();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recipe-style-only")>=0){yield return CheckRecipeCatMotion();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recipe-cat-motion-only")>=0){yield return CheckRecipeCatMotion();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-ordering-buttons-only")>=0){yield return CheckOrderingButtons();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-playtest-feedback-only")>=0){yield return CheckPlaytestFeedback();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-processing-ui-only")>=0){yield return CheckProcessingUi();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-new-items-ui-only")>=0){yield return CheckNewItemsIntegration();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fridge-guidance-fix-only")>=0){yield return CheckFridgeGuidanceFix();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-baking-timer-size-only")>=0){yield return CheckBakingTimerSize();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-baking-timer-ui-only")>=0){yield return CheckBakingTimerUi();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-pause-ui-only")>=0){yield return CheckPauseUi();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-reviews-ui-only")>=0){yield return CheckReviewsUi();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rankings-visual-only")>=0){yield return CheckRankingsVisuals();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rankings-ui-only")>=0){yield return CheckRankingsUi();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-business-rules-only")>=0){yield return CheckBusinessRuntime();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-characters-only")>=0){yield return CheckCharacterIntegration();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-paw-cursor-only")>=0){yield return CheckPawCursor();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sink-water-only")>=0){yield return CheckSinkWaterFeedback();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-carton-guidance-only")>=0){yield return CheckCartonGuidance();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-freezer-collision-only")>=0){yield return CheckFreezerCollision();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-kitchen-feedback2-only")>=0){yield return CheckKitchenFeedbackTwo();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tutorial-feedback-only")>=0){yield return CheckTutorialFeedback();yield break;}
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tutorial-overlay-only")>=0){yield return CheckTutorialOverlay();yield break;}
 yield return new WaitForSecondsRealtime(.6f);
 TutorialRequire(artistTutorial && !started,"tutorial installed without legacy tutorial view");
 openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();
 yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="教程老板";fishOpening.Page.ShopName.text="小猫";
 fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 TutorialRequire(started && FirstDayModalOpen && model.waitingTime==0 && !model.DayOpen,"selection enters pre-open introduction without order timer");
 TutorialRequire(firstDayView==null && artistTutorial.CurrentId=="TXT-OPEN-01","artist introduction replaces programmer frame");
 yield return CaptureOpening("01_开场对话.png");
 yield return ReadTutorial("TXT-OPEN-01");yield return ReadTutorial("TXT-OPEN-02");
 TutorialRequire(artistTutorial.Adapter.page.namePanel.activeSelf,"boss name dialog actually appears");
 artistTutorial.Adapter.page.nameInput.text="教程老板";artistTutorial.Adapter.page.nameConfirmButton.onClick.Invoke();yield return null;
 TutorialRequire(firstDay.BossNameConfirmed,"boss confirmation writes gameplay profile");
 yield return ReadTutorial("TXT-OPEN-03");
 artistTutorial.Adapter.page.nameInput.text="小猫";artistTutorial.Adapter.page.nameConfirmButton.onClick.Invoke();yield return null;
 TutorialRequire(firstDay.ShopNameConfirmed,"shop confirmation writes gameplay profile");
 yield return ReadTutorial("TXT-OPEN-04");yield return null;
 TutorialRequire(!FirstDayModalOpen && artistTutorial.CurrentId=="TXT-OPEN-05A" && !TryOpenDoor(),"movement lesson is nonmodal and door remains gated");
 ObserveFirstDayMovement(Vector3.zero,Vector3.right*.6f,0);artistTutorial.Sync();
 TutorialRequire(artistTutorial.CurrentId=="TXT-OPEN-05B","movement and camera requirements are separate");
 ObserveFirstDayMovement(Vector3.zero,Vector3.zero,20);artistTutorial.Sync();
 yield return ReadTutorial("TXT-OPEN-06");yield return null;
 TutorialRequire(firstDay.Stage==PreOpenStage.Practice,"practice begins from measured movement");
 int balanceBefore=model.balance,flourBefore=model.flourStock;
 TutorialRequire(model.Press(Spot.BowlShelf),"take real shared white bowl");var original=model.held;
 TutorialRequire(model.Press(Spot.Flour),"instant flour into the same bowl");artistTutorial.Sync();
 TutorialRequire(artistTutorial.CurrentId=="TUT-02A","actual flour changes lesson");
 model.Work(Spot.Water,2.1f);model.Press(Spot.Mixing);model.Press(Spot.ToolShelf);model.Work(Spot.Mixing,2.1f);model.Press(Spot.ToolShelf);model.Press(Spot.Mixing);artistTutorial.Sync();
 TutorialRequire(model.held==original && model.held.kind==Kind.Batter,"mixing preserves unique bowl");
 TutorialRequire(model.Press(Spot.Pan),"tap pours batter immediately");artistTutorial.Sync();
 TutorialRequire(model.held==original && original.kind==Kind.SmallBowl,"pour leaves original empty bowl");
 model.Tick(9.99f,false);TutorialRequire(model.PanPhase(Spot.Pan)<2,"cake is not cooked before ten seconds");
 model.Tick(.02f,false);TutorialRequire(model.PanPhase(Spot.Pan)==2,"cake cooks at ten seconds");
 model.Tick(5f,false);TutorialRequire(model.PanPhase(Spot.Pan)==3,"cake burns at fifteen seconds");
 model.Tick(5f,false);TutorialRequire(model.FireAt(Spot.Pan),"cake catches fire at twenty seconds");
 TutorialRequire(model.waitingTime==0,"no customer wait accrues while practicing");
 artistTutorial.Sync();yield return CaptureOpening("02_练习与起火提示.png");
 // Reset the cooking fixture, preserving the practice cost snapshot. Exercise skip using the real UI.
 model.held=new Item(Kind.Extinguisher);model.Work(Spot.Pan,2.1f);artistTutorial.Sync();
 artistTutorial.Adapter.page.OpenSkip();TutorialRequire(FirstDayModalOpen,"skip confirmation pauses interaction");
 artistTutorial.Adapter.page.CancelSkip();TutorialRequire(!firstDay.CanOpenDoor,"cancel skip changes no practice fact");
 artistTutorial.Adapter.page.OpenSkip();artistTutorial.Adapter.page.ConfirmSkip();yield return null;
 TutorialRequire(firstDay.CanOpenDoor && model.held==null && model.flourStock==flourBefore-1 && model.balance==balanceBefore,"skip clears practice without refunding flour or deducting cash");
 TutorialRequire(artistTutorial.CurrentId=="TXT-OPEN-08","completed cleanup points to door");
 TutorialRequire(TryOpenDoor() && !TryOpenDoor(),"door accepts one opening only");
 TutorialRequire(customerArrival!=null && customerArrival.Enabled && model.WaitingForCustomer && model.waitingTime==0,"real door starts walking customer without starting wait timer");
 TutorialRequire(world.door.name=="实际店门 · F 开店","no temporary opening sign is generated");
 var route=GetComponent<ShopEntranceBinding>().customerRoute;
 var obstructions=new System.Collections.Generic.HashSet<string>();
 Physics.SyncTransforms();
 for(int segment=1;segment<route.Length;segment++)
  for(float t=0;t<=1;t+=.04f){var point=Vector3.Lerp(route[segment-1],route[segment],t);foreach(var hit in Physics.OverlapCapsule(point+Vector3.up*.35f,point+Vector3.up*.95f,.23f,~(1<<2),QueryTriggerInteraction.Ignore))obstructions.Add(hit.name+" @ "+hit.bounds);}
 foreach(var hit in obstructions)Debug.LogWarning("CUSTOMER_ROUTE_OBSTRUCTION "+hit);
 TutorialRequire(obstructions.Count==0,"authored customer path clears solid furniture and walls");
 TickCustomerArrival(0);model.Tick(2,false);TutorialRequire(model.waitingTime==0,"customer travel does not accrue waiting");
 TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);
 TutorialRequire(customerArrival.Arrived && !model.WaitingForCustomer,"physical customer arrival releases order and clock");
 model.Tick(1,false);TutorialRequire(model.waitingTime==1,"waiting starts only after physical arrival");
 RefreshVisuals(true);artistTutorial.Sync();yield return new WaitForSecondsRealtime(.5f);
 TutorialRequire(cookingHud.Page.orderRoot.activeInHierarchy && artistTutorial.Adapter.page.taskStrip.gameObject.activeInHierarchy,"order card and tutorial task are visible together");
 var orderCorners=new Vector3[4];var taskCorners=new Vector3[4];((RectTransform)cookingHud.Page.orderRoot.transform).GetWorldCorners(orderCorners);((RectTransform)artistTutorial.Adapter.page.taskStrip.transform).GetWorldCorners(taskCorners);
 TutorialRequire(taskCorners[1].y<orderCorners[0].y,"tutorial task sits below order without overlap");
 yield return CaptureOpening("03_顾客到店后出单.png");
 Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.6f);
 ((RectTransform)cookingHud.Page.orderRoot.transform).GetWorldCorners(orderCorners);((RectTransform)artistTutorial.Adapter.page.taskStrip.transform).GetWorldCorners(taskCorners);
 TutorialRequire(taskCorners[1].y<orderCorners[0].y,"simultaneous order and task remain separated at 16:10");
 yield return CaptureOpening("04_订单与教程_1440x900.png");
 // Customer two is summoned automatically even while the first payment remains on the counter.
 var paidPlate=new Item(Kind.Plate);var paidCake=new Item(Kind.FoldedCake);paidCake.contents.Add(Ingredient.Potato);paidPlate.cakes.Add(paidCake);model.held=paidPlate;
 TutorialRequire(model.Press(Spot.Delivery),"first customer receives a real separate plate");
 int pendingFirst=model.moneyOnTable;TickCustomerArrival(0);
 TutorialRequire(model.book.index==1 && pendingFirst>0 && model.PendingPayments.Count==1 && model.WaitingForCustomer,"next customer is queued without collecting previous payment or pressing F again");
 artistTutorial.Sync();yield return ReadTutorial("TUT-08");
 TickCustomerArrival(3.7f);TickCustomerArrival(2.1f);TickCustomerArrival(2.4f);TickCustomerArrival(0);
 TutorialRequire(customerArrival.Actor.gameObject.activeSelf && model.WaitingForCustomer,"next customer physically starts at the entrance after previous departure");
 TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);
 TutorialRequire(customerArrival.Arrived && model.moneyOnTable==pendingFirst,"next customer arrives while old payment stays intact");
 model.held=null;TutorialRequire(model.Press(Spot.Delivery) && model.PendingPayments.Count==0,"old payment can be collected during next active order");
 artistTutorial.Sync();yield return ReadTutorial("TUT-09");
 // Isolated third-order food fixture tests the newly connected magical-fridge container contract.
 model.book.index=2;model.held=new Item(Kind.Strawberry){coldRaw=true};
 TutorialRequire(model.Press(Spot.StrawberryShelf),"whole strawberry enters magical fridge");
 model.Work(Spot.StrawberryShelf,1);TutorialRequire(model.magicFridge.phase!=MagicFridgePhase.Done,"one second does not finish jam");
 model.Work(Spot.StrawberryShelf,1.1f);TutorialRequire(model.magicFridge.phase==MagicFridgePhase.Done,"two seconds finish jam");
 model.Press(Spot.BowlShelf);var bowl=model.held;
 TutorialRequire(bowl!=null && bowl.sharedBowl,"cleanup restores one reusable bowl");
 TutorialRequire(model.Press(Spot.StrawberryShelf) && ReferenceEquals(bowl,model.held) && bowl.kind==Kind.StrawberryJar && bowl.sharedBowl,"jam fills held bowl without replacing it");
 var plate=new Item(Kind.Plate);plate.cakes.Add(new Item(Kind.OpenCake));
 TutorialRequire(model.TryTapFilling(plate) && ReferenceEquals(bowl,model.held) && bowl.kind==Kind.SmallBowl,"tap adds jam to pancake and retains empty original bowl");
 TutorialRequire(!model.Press(Spot.StrawberryShelf),"jam cannot be taken twice");
 // Second order unlocks only once and never manufactures purchased stock.
 model.held=null;model.book.index=1;model.served=model.settled=false;
 tablet.Open();tablet.OpenApp(TabletApp.Unlocks);artistTutorial.Sync();
 int beforeTeach=model.balance;
 yield return ReadTutorial("TXT-SUP-03");
 TutorialRequire(SupplyGuideState.AllFiveUnlocked(model) && model.balance==beforeTeach && !model.commerce.BoxWaiting,"free teaching unlocks without charging or placing an order");
 tablet.Close();
 // Third order: one plate per cake; strawberry already delivered means chocolate is next.
 model.book.index=2;var first=new Item(Kind.Plate);var firstCake=new Item(Kind.FoldedCake);firstCake.contents.Add(Ingredient.Strawberry);firstCake.contents.Add(Ingredient.Cream);first.cakes.Add(firstCake);model.held=first;
 TutorialRequire(model.Press(Spot.Delivery) && model.PendingDeliveredPlateCount==1 && !model.served,"first of two separate plates does not finish third order");
 model.slots[Spot.Filling]=new Item(Kind.Plate);model.slots[Spot.Filling].cakes.Add(new Item(Kind.OpenCake));artistTutorial.Sync();
 TutorialRequire(artistTutorial.CurrentId=="TUT-DOUBLE" && artistTutorial.Adapter.page.guideArrow.Target==world.stations[Spot.ChocolateShelf].transform,"second third-order cake points to chocolate rather than repeating strawberry");
 var director=new FirstDayDirector();director.Begin();director.TryConfirmNames("老板","小店",out _);director.ObserveMovement(.6f,20);
 var folded=new Item(Kind.Plate);var example=new Item(Kind.FoldedCake){burnt=true};example.contents.Add(Ingredient.Potato);folded.cakes.Add(example);model.slots[Spot.Filling]=null;model.onFloor.Add(folded);director.Tick(model);
 TutorialRequire(director.Step!=PracticeStep.Recycle,"burnt practice cake does not complete lesson");example.burnt=false;director.Tick(model);
 TutorialRequire(director.CompletePractice(),"valid practice plate on a free surface can finish lesson");
 // Three simultaneous pending receipts retain their original identities and amounts.
 var ledger=new KitchenModel(settings,null,true,true);ledger.AutoCustomerFlow=true;ledger.TryOpenDay();int initialBalance=ledger.balance;int expected=0;
 for(int orderIndex=0;orderIndex<3;orderIndex++){
 ledger.WaitingForCustomer=false;var definition=ledger.Order;expected+=definition.price;
 foreach(var fillings in definition.cakes){var dish=new Item(Kind.Plate);var food=new Item(Kind.FoldedCake);food.contents.AddRange(fillings);dish.cakes.Add(food);ledger.held=dish;TutorialRequire(ledger.Press(Spot.Delivery),"ledger fixture accepts plate for order "+orderIndex);}
 TutorialRequire(ledger.AdvanceCustomerAfterServing() && ledger.balance==initialBalance,"advancing customer never auto-collects cash "+orderIndex);
 }
 TutorialRequire(ledger.PendingPayments.Count==3 && ledger.moneyOnTable==expected && DayFlowState.EvaluateDayPhase(ledger)==DayPhase.AwaitFinalMoney,"three unpaid orders coexist and day cannot end early");
 int received=0;for(int i=0;i<3;i++){var payment=ledger.PendingPayments[0];TutorialRequire(payment.orderId==ledger.book.orders[i].id,"receipt retains original order id "+i);received+=payment.amount;TutorialRequire(ledger.Press(Spot.Delivery) && ledger.balance==initialBalance+received && ledger.moneyOnTable==expected-received,"one F collects exactly one pending order "+i);}
 TutorialRequire(!ledger.Press(Spot.Delivery) && DayFlowState.EvaluateDayPhase(ledger)==DayPhase.EndOptions,"last receipt releases day-end and cannot be collected twice");
 var realModel=model;model=ledger;
 typeof(ArtistTutorialBridge).GetField("round",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,ledger.reviews.RoundId);
 artistTutorial.Sync();yield return ReadTutorial("TXT-END-02");yield return ReadTutorial("TXT-PHOTO-01");
 TutorialRequire(OpenEndRanking(),"day-end ranking opens through existing core command");yield return null;artistTutorial.Sync();yield return ReadTutorial("TXT-END-03");tablet.Close();artistTutorial.Sync();
 artistTutorial.EndPhotoShortcut.onClick.Invoke();yield return new WaitForSecondsRealtime(.25f);
 TutorialRequire(tabletPhotos.IsCameraOpen,"camera remains available at day-end instead of immediately closing");
 yield return ReadTutorial("TXT-PHOTO-02");TutorialRequire(tabletPhotos.IsCameraOpen,"dismissing photo guidance leaves camera available");
 tabletPhotos.Close();tablet.Close();model=realModel;
 customerArrival.Reset();world.door.SetOpened(false);
 TutorialRequire(!customerArrival.Actor.gameObject.activeSelf && !model.WaitingForCustomer,"round cleanup removes customer and pending arrival gate");
 yield return null;
 }
 }
}
