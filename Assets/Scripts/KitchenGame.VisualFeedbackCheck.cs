using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace MeowKitchen
{
 public partial class KitchenGame
 {
  int visualFeedbackChecks;
  IEnumerator CheckNameConfirmation()
  {
   Screen.SetResolution(1920,1080,false);yield return new WaitForSecondsRealtime(.5f);
   started=true;PlayerStartsAccepted=1;openingSelectionShown=false;ConfirmedPlayerId=SelectedPlayerId;ReplaceIntegratedPlayer(SelectedPlayerId);cookbookDiagnosticFocus=true;
   model=new KitchenModel(settings,enableEconomy:true,shareSingleBowl:true);BindBusinessSignals();customerArrival?.Reset();BeginFirstDay();RefreshVisuals(true);
   var page=artistTutorial.Adapter.page;
   VCheck(!page.namePanel.activeInHierarchy&&page.nameConfirmButton.targetGraphic.raycastTarget&&page.skipConfirmButton.targetGraphic.raycastTarget&&page.skipCancelButton.targetGraphic.raycastTarget,"hidden modal buttons retain their authored click targets before first display");
   yield return ReadTutorial("TXT-OPEN-01");yield return ReadTutorial("TXT-OPEN-02");
   page.nameInput.text="";page.ValidateName();VCheck(!page.nameConfirmButton.IsInteractable(),"empty name remains rejected rather than bypassing name validation");
   page.nameInput.text="1";page.ValidateName();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.15f);
   VCheck(page.namePanel.activeInHierarchy&&page.nameConfirmButton.IsInteractable(),"single visible character is valid in the actual boss-name modal");
   yield return CaptureOpening("01_老板名确认定位.png");TraceFeedbackPointer(page.nameConfirmButton);ClickCookingHud(page.nameConfirmButton);yield return new WaitForSecondsRealtime(.15f);
   VCheck(firstDay.BossNameConfirmed&&firstDay.BossName=="1"&&artistTutorial.CurrentId=="TXT-OPEN-03","real boss confirmation advances to shop-name dialogue");
   yield return ReadTutorial("TXT-OPEN-03");page.nameInput.text="小猫店";page.ValidateName();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.15f);
   TraceFeedbackPointer(page.nameConfirmButton);ClickCookingHud(page.nameConfirmButton);yield return new WaitForSecondsRealtime(.15f);
   VCheck(firstDay.ShopNameConfirmed&&firstDay.ShopName=="小猫店的蛋烘糕店"&&artistTutorial.CurrentId=="TXT-OPEN-04","real shop confirmation preserves the existing shop suffix and advances to pre-exploration dialogue");
   yield return ReadTutorial("TXT-OPEN-04");yield return null;
   VCheck(artistTutorial.CurrentId=="TXT-OPEN-05A"&&!FirstDayModalOpen,"name confirmation releases the modal into the exploration boundary");
   yield return CaptureOpening("02_确认完成进入探索.png");
   firstDay.ObserveMovement(1,20,true);explorationElapsed=ExplorationSeconds;artistTutorial.Sync();yield return ReadTutorial("TXT-OPEN-06");artistTutorial.Sync();yield return new WaitForSecondsRealtime(.15f);
   VCheck(firstDay.Stage==PreOpenStage.Practice,"directly affected skip dialog fixture starts at the actual practice stage");
   ClickCookingHud(page.skipButton);yield return new WaitForSecondsRealtime(.15f);VCheck(page.skipDialog.activeInHierarchy,"actual pointer opens the previously hidden skip modal");
   ClickCookingHud(page.skipCancelButton);yield return new WaitForSecondsRealtime(.15f);VCheck(!page.skipDialog.activeInHierarchy&&firstDay.Stage==PreOpenStage.Practice,"cancel button really dismisses skip without skipping practice");
   ClickCookingHud(page.skipButton);yield return new WaitForSecondsRealtime(.15f);ClickCookingHud(page.skipConfirmButton);yield return new WaitForSecondsRealtime(.15f);
   VCheck(!page.skipDialog.activeInHierarchy&&firstDay.CanOpenDoor,"confirmation button really accepts practice skip and reaches the open-door boundary");
  }
  void VCheck(bool ok,string label){KitchenChecks.Require(ok,label);visualFeedbackChecks++;Debug.Log("VISUAL_FEEDBACK_CHECK "+label);}
  IEnumerator CheckVisualFeedback()
  {
   Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.5f);
   // Begin at an isolated gameplay fixture; opening/name screens are unchanged and are not part of this feedback pass.
   started=true;PlayerStartsAccepted=1;openingSelectionShown=false;ConfirmedPlayerId=SelectedPlayerId;ReplaceIntegratedPlayer(SelectedPlayerId);
   cookbookDiagnosticFocus=true;
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   model=new KitchenModel(settings,enableEconomy:true,shareSingleBowl:true);model.SetBusinessOpen(true);model.AutoCustomerFlow=true;model.WaitingForCustomer=false;BindBusinessSignals();customerArrival?.Reset();firstDay.Reset();
   artistTutorial.Begin();typeof(ArtistTutorialBridge).GetField("openingDone",flags).SetValue(artistTutorial,true);typeof(ArtistTutorialBridge).GetField("introPracticeRead",flags).SetValue(artistTutorial,true);yield return null;
   RefreshVisuals(true);artistTutorial.Sync();cookingHud.Refresh();
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"-feedback-closing-only")<0){
   VCheck(cookingHud.Page.ingredientSprites.Length==6&&cookingHud.Page.ingredientSprites.All(s=>s),"all six order fillings use actual art rather than text placeholders");
   VCheck(cookingHud.Page.ingredientSprites[1].name=="ReadyHam"&&cookingHud.Page.ingredientSprites[5].name=="ReadyChocolate","approved hand-drawn diced ham and chopped chocolate are bound to their exact order slots");
   var entry=cookingHud.Page.photoButton.transform.parent.Find("Cookbook entry").GetComponent<Button>();
   VCheck(entry.GetComponent<Image>().sprite&&entry.GetComponent<Image>().sprite.name=="CookbookEntry","cookbook entrance uses the provided PSD layer");
   model.book.index=1;RefreshVisuals(true);artistTutorial.Sync();cookingHud.Refresh();HandleCookbookInput();yield return new WaitForSecondsRealtime(.2f);
   VCheck(entry.gameObject.activeInHierarchy,"native PSD cookbook entrance is visible beneath the camera during gameplay");
   yield return CaptureBakingTimers("01_订单图标补齐.png");
   tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();yield return null;
   var appButton=artistTutorial.AppContinue;var ribbon=(RectTransform)appButton.transform.parent;
   VCheck(appButton.GetComponent<Image>().color.a==0,"application continue action is plain text without a rectangular fill");
   VCheck(!ribbon.GetComponentsInChildren<Text>().Any(t=>t.text=="王大锤")&&ribbon.rect.width<1720,"shorter teaching ribbon has no redundant speaker label");
   VCheck(Inside(ribbon,(RectTransform)appButton.transform),"inline continue hit area remains within hand-drawn ribbon");
   yield return CaptureBakingTimers("02_教学条文字按钮.png");
   ClickCookingHud(appButton);yield return new WaitForSecondsRealtime(.3f);ClickCookingHud(appButton);yield return new WaitForSecondsRealtime(.3f);
   VCheck(!SupplyGuideState.AllFiveUnlocked(model),"plain text continuation does not replace the player's card learning clicks");
   foreach(string key in new[]{"X","J","H","C","R"})yield return NewsCard(key);
   tablet.Close();newItemsUi.Sync();artistTutorial.Sync();
   model.book.index=0;
   model.held=new Item(Kind.Batter);VCheck(model.Press(Spot.Pan),"fire timing fixture fills first actual pancake pan");model.Tick(19.5f,false);panWorkEffects.PresentFires(world,model,false);
   VCheck(!panWorkEffects.FireVisual(0).Visible,"artist fire does not appear before 20 seconds");
   model.Tick(.6f,false);model.held=new Item(Kind.Batter);model.Press(Spot.Pan2);model.Tick(20.1f,false);RefreshVisuals(true);artistTutorial.Sync();
   panWorkEffects.PresentFires(world,model,false);yield return new WaitForSecondsRealtime(.5f);
   VCheck(panWorkEffects.FireVisual(0).Visible&&panWorkEffects.FireVisual(1).Visible,"both real burning pans display independent authored fire effects");
   VCheck(panWorkEffects.FireVisual(0).authoredMotion.isPlaying&&panWorkEffects.FireVisual(0).flame.particleCount>0,"Pan's actual baked animation plays with exaggerated continuous flame glow");
   Teleport(world.stations[Spot.Pan].ApproachPosition);AimWithPlayerCamera((world.stations[Spot.Pan].Placement()+world.stations[Spot.Pan2].Placement())*.5f);yield return new WaitForSecondsRealtime(.2f);
   yield return CaptureBakingTimers("03_双锅起火.png");
   panWorkEffects.PresentFires(world,model,true);VCheck(panWorkEffects.FireVisual(0).Frozen&&panWorkEffects.FireVisual(1).flame.isPaused,"pause freezes both authored motion and extra flame particles");panWorkEffects.PresentFires(world,model,false);
   model.held=new Item(Kind.Extinguisher);model.Work(Spot.Pan,1);focus=world.stations[Spot.Pan];floorFocus=null;processingLocked=true;activeProcessingSpot=Spot.Pan;processingEffectOrigin=focus.Placement();PresentWorkEffects();processingUi.Refresh();
   VCheck(!panWorkEffects.FoodPlaying&&panWorkEffects.FoodCovered&&panWorkEffects.WorkCoverWidth>=1.6f,"extinguishing uses large cooking smoke without spraying food");
   float fit=Mathf.Min(((RectTransform)processingUi.Page.transform.parent).rect.width/1920f,((RectTransform)processingUi.Page.transform.parent).rect.height/1080f);
   VCheck(processingUi.IsVisible&&Mathf.Approximately(processingUi.Page.transform.localScale.x,fit*.5f)&&Mathf.Abs(processingUi.Page.Progress-.5f)<.02f,"two-second progress is half the original size and reads actual half-completed extinguishing");
   yield return new WaitForSecondsRealtime(.2f);yield return CaptureBakingTimers("04_灭火烟雾与缩小进度条.png");
   model.Work(Spot.Pan,1.01f);panWorkEffects.PresentFires(world,model,false);VCheck(!panWorkEffects.FireVisual(0).Visible&&panWorkEffects.FireVisual(1).Visible,"extinguishing one pan removes only its fire");
   activeProcessingSpot=Spot.Mixing;processingEffectOrigin=world.stations[Spot.Mixing].Placement();panWorkEffects.Present(world,Spot.Mixing,false,false,processingEffectOrigin);yield return new WaitForSecondsRealtime(.15f);
   VCheck(!panWorkEffects.FoodPlaying&&panWorkEffects.LiveFoodCount==0&&panWorkEffects.FoodCovered,"batter mixing retains white smoke and emits zero food/projectile particles");
   panWorkEffects.SetPaused(true);panWorkEffects.SetPaused(false);VCheck(!panWorkEffects.FoodPlaying,"resume cannot restart removed mixing projectiles");
   Teleport(world.stations[Spot.Mixing].ApproachPosition);AimWithPlayerCamera(world.stations[Spot.Mixing].Placement());yield return CaptureBakingTimers("05_搅拌只留白烟.png");
   activeProcessingSpot=null;processingLocked=false;PresentWorkEffects();
   }
   model=new KitchenModel(settings,enableEconomy:true,shareSingleBowl:true);model.SetBusinessOpen(true);model.AutoCustomerFlow=true;BindBusinessSignals();customerArrival?.Reset();firstDay.Reset();
   for(int index=0;index<3;index++){
    model.WaitingForCustomer=false;
    foreach(var recipe in model.Order.cakes){var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);var plate=new Item(Kind.Plate);plate.cakes.Add(cake);model.held=plate;VCheck(model.Press(Spot.Delivery),"end-flow fixture delivers actual plate "+index);}
    model.AdvanceCustomerAfterServing();
   }
   model.held=null;RefreshVisuals(true);artistTutorial.Sync();cookingHud.Refresh();endShiftView.Refresh();
   VCheck(CurrentDayPhase==DayPhase.AwaitFinalMoney&&artistTutorial.CurrentId=="TXT-END-01","third order finishes in explicit F-to-collect guidance instead of a dead-end system panel");
   yield return ReadTutorial("TXT-END-01");artistTutorial.Sync();
   VCheck(artistTutorial.Adapter.page.continueCaption.text.Contains("F"),"after reading final unpaid message a concrete collection key remains visible");
   VCheck(!pauseView.Canvas.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="AwaitPanel"||t.name=="EndOptionsPanel"||t.name=="EndOptionsFallback"),"retired generated closing UI trees are not installed");
   Teleport(world.SpawnPosition);yaw=world.SpawnRotation.eulerAngles.y;MoveCamera(true);yield return new WaitForSecondsRealtime(.2f);
   yield return CaptureBakingTimers("06_三单后明确收款提示.png");
   ClickCookingHud(cookingHud.Page.photoButton);yield return new WaitForSecondsRealtime(.15f);
   VCheck(tabletPhotos.IsCameraOpen,"actual pointer can reach normal camera while Wang closing guidance is visible");tabletPhotos.Close();tablet.Close();artistTutorial.Sync();
   while(model.moneyOnTable>0)VCheck(model.Press(Spot.Delivery),"actual F collects final pending payment");
   TickBusinessPersistence();artistTutorial.Sync();endShiftView.Refresh();
   VCheck(artistTutorial.CurrentId=="TXT-END-FEE-01","paid final receipts lead to Wang's fee explanation");
   yield return new WaitForSecondsRealtime(.1f);
   for(int i=0;i<14&&artistTutorial.CurrentId=="TXT-END-FEE-01";i++){TraceFeedbackPointer(artistTutorial.Adapter.page.continueButton);ClickCookingHud(artistTutorial.Adapter.page.continueButton);yield return null;artistTutorial.Sync();}
   TickBusinessPersistence();artistTutorial.Sync();endShiftView.Refresh();
   VCheck(artistTutorial.CurrentId=="TXT-DAY-SUMMARY"&&endShiftView.IsVisible,"mouse continuation reaches real ledger with a usable close action");
   ClickCookingHud(artistTutorial.EndPhotoShortcut);yield return new WaitForSecondsRealtime(.15f);VCheck(tabletPhotos.IsCameraOpen,"actual pointer can reach end-of-day camera shortcut");tabletPhotos.Close();tablet.Close();artistTutorial.Sync();endShiftView.Refresh();
   yield return new WaitForSecondsRealtime(.1f);
   for(int i=0;i<6&&CurrentDayPhase==DayPhase.EndOptions;i++){ClickCookingHud(artistTutorial.Adapter.page.continueButton);yield return null;artistTutorial.Sync();endShiftView.Refresh();}
   VCheck(CurrentDayPhase==DayPhase.Closing,"reading ledger's final continuation really exits the ledger instead of waiting forever");
   VCheck(!CursorShouldLockForCurrentPage(new UiCursorState{started=true,focused=true}),"closing releases mouse automatically even with a focused game window");
   VCheck(ButtonsAboveDialogue(),"ledger and next-day buttons are centered above the dialogue without overlap");
   yield return CaptureBakingTimers("07_收工按钮居中且可点击.png");
   int balance=model.balance,fees=model.Business.data.paidFeeDays.Count;
   ClickCookingHud(endShiftView.LedgerButton);yield return null;artistTutorial.Sync();endShiftView.Refresh();
   VCheck(CurrentDayPhase==DayPhase.EndOptions&&model.balance==balance&&model.Business.data.paidFeeDays.Count==fees,"actual mouse opens ledger without charging the daily fee again");
   ClickCookingHud(endShiftView.ActionButton);yield return null;artistTutorial.Sync();endShiftView.Refresh();
   VCheck(CurrentDayPhase==DayPhase.Closing,"actual mouse closes ledger through the centered control");
   ClickCookingHud(endShiftView.ActionButton);yield return null;
   VCheck(model.BusinessDay==2&&CurrentDayPhase==DayPhase.PreOpen,"actual next-day mouse button enters the next preparation phase");
   File.WriteAllText(Path.Combine(EvidenceDirectory,"本次反馈检查.txt"),"PASS "+visualFeedbackChecks+" focused checks. No unrelated old UI or complete cooking replay rerun.");
  }
  static bool Inside(RectTransform outer,RectTransform inner){var c=new Vector3[4];inner.GetWorldCorners(c);return c.All(p=>outer.rect.Contains(outer.InverseTransformPoint(p)));}
  static void TraceFeedbackPointer(Button button){
   Canvas.ForceUpdateCanvases();var rect=(RectTransform)button.transform;
   var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
   var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer,hits);
   Debug.Log("FEEDBACK_POINTER "+button.name+" active="+button.isActiveAndEnabled+" interactable="+button.IsInteractable()+" position="+pointer.position+" hits="+string.Join(",",hits.Select(h=>h.gameObject.name))+" target="+button.targetGraphic.raycastTarget+" culled="+button.targetGraphic.canvasRenderer.cull+" depth="+button.targetGraphic.depth);
  }
  bool ButtonsAboveDialogue(){
   var panel=artistTutorial.DialogueFrame;var c=new Vector3[4];panel.GetWorldCorners(c);float top=c[1].y;
   var a=new Vector3[4];var b=new Vector3[4];((RectTransform)endShiftView.ActionButton.transform).GetWorldCorners(a);((RectTransform)endShiftView.LedgerButton.transform).GetWorldCorners(b);
   float center=(c[1].x+c[2].x)*.5f;return a[0].y>top&&b[0].y>top&&Mathf.Abs((a[2].x+b[1].x)*.5f-center)<3;
  }
 }
}
