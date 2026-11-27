using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace MeowKitchen
{
 public partial class KitchenGame
 {
  void ShopFeedbackFixture()
  {
   started=true;PlayerStartsAccepted=1;openingSelectionShown=false;ConfirmedPlayerId=SelectedPlayerId;ReplaceIntegratedPlayer(SelectedPlayerId);cookbookDiagnosticFocus=true;
   customerArrival?.Reset();model=new KitchenModel(settings,enableEconomy:true,shareSingleBowl:true);model.SetBusinessOpen(true);model.AutoCustomerFlow=true;model.WaitingForCustomer=false;
   BindBusinessSignals();firstDay.Reset();artistTutorial.Begin();
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   typeof(ArtistTutorialBridge).GetField("openingDone",flags).SetValue(artistTutorial,true);typeof(ArtistTutorialBridge).GetField("introPracticeRead",flags).SetValue(artistTutorial,true);
   RefreshVisuals(true);artistTutorial.Sync();cookingHud.Refresh();
  }
  IEnumerator CheckShopFeedback()
  {
   Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.5f);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shop-route-only")<0)yield return CheckPerCardLearning();
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shop-cards-only")<0)yield return CheckCustomerJourneyAndExploration();
   File.WriteAllText(Path.Combine(EvidenceDirectory,"本次上新路线与留店检查.txt"),"PASS "+visualFeedbackChecks+" focused assertions; no unrelated gameplay replay.");
  }
  IEnumerator CheckPerCardLearning()
  {
   ShopFeedbackFixture();tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.2f);
   var page=newItemsUi.Page;int cash=model.balance;var stock=Enum.GetValues(typeof(SupplySku)).Cast<SupplySku>().Select(model.commerce.StockOf).ToArray();
   var positions=page.Cards.Select(c=>((RectTransform)c.transform).anchoredPosition).ToArray();
   VCheck(page.Cards.Select(c=>c.Definition.key).SequenceEqual(new[]{"T","X","J","H","C","R"})&&!page.content.Find("Section_Learned")&&!page.content.Find("Section_Locked"),"six cards use the screenshot's fixed two-column grid without retired sections");
   VCheck(page.Cards.All(c=>c.title.gameObject.activeSelf&&c.description.gameObject.activeSelf&&c.background.sprite==c.learnedBackground),"unlearned gray cards retain the same original paper, titles and descriptions");
   VCheck(page.Cards.Count(c=>c.Revealed)==1&&page.Cards.Where(c=>c.Definition.key!="T").All(c=>!c.check.gameObject.activeSelf&&c.iconGray.material.shader.name=="NiniUI/NewItems/IngredientGray"),"only potato is colored initially; five real ingredient images use grayscale without the beige mask");
   yield return NewsCard("X");VCheck(!model.commerce.Unlocked(Ingredient.Chocolate),"card clicks before the second-customer tutorial do not learn ingredients");
   tablet.Close();newItemsUi.Sync();model.book.index=1;model.WaitingForCustomer=false;tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.2f);
   yield return CaptureBakingTimers("01_灰色卡保留原图文布局.png");
   ClickCookingHud(artistTutorial.AppContinue);yield return new WaitForSecondsRealtime(.3f);ClickCookingHud(artistTutorial.AppContinue);yield return new WaitForSecondsRealtime(.3f);
   VCheck(!SupplyGuideState.AllFiveUnlocked(model)&&page.Cards.Count(c=>c.Revealed)==1,"reading Wang's continuation never auto-learns any card");
   string request=null;page.LearnRequested+=r=>request=r.RequestId;
   VCheck(!TryLearnNewIngredient("bad","X","wrong-source",out _)&&!TryLearnNewIngredient("bad","FUTURE","TXT-SUP-03",out _),"unknown key and wrong teaching source are rejected");
   yield return NewsCard("X");
   VCheck(model.commerce.Unlocked(Ingredient.Chocolate)&&!model.commerce.Unlocked(Ingredient.Ham)&&page.Cards.Single(c=>c.Definition.key=="X").Revealed,"one actual pointer click learns exactly its card and reveals its colored art");
   VCheck(TryLearnNewIngredient(request,"X","TXT-SUP-03",out _)&&!TryLearnNewIngredient(request,"H","TXT-SUP-03",out _)&&model.Business.data.learningReceipts.Count==1,"duplicate click receipt is idempotent and cannot be reused for another ingredient");
   var partial=KitchenModel.RestoreBusiness(model.CaptureBusiness(ConfirmedPlayerId.Value,"Opening"),settings);
   VCheck(partial.commerce.Unlocked(Ingredient.Chocolate)&&!partial.commerce.Unlocked(Ingredient.Ham),"gameplay snapshot retains partial learning rather than granting the other four");
   tablet.Close();newItemsUi.Sync();tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.2f);
   VCheck(page.Cards.Single(c=>c.Definition.key=="X").Revealed&&page.Cards.Select(c=>((RectTransform)c.transform).anchoredPosition).SequenceEqual(positions),"reopening keeps learned states and every card's original position");
   foreach(string key in new[]{"J","H","C","R"})yield return NewsCard(key);
   VCheck(SupplyGuideState.AllFiveUnlocked(model)&&model.Business.data.learningReceipts.Count==5&&page.Cards.All(c=>c.Revealed),"five individual clicks complete the teaching exactly once");
   VCheck(model.balance==cash&&Enum.GetValues(typeof(SupplySku)).Cast<SupplySku>().Select(model.commerce.StockOf).SequenceEqual(stock)&&!model.commerce.BoxWaiting,"free per-card learning does not charge money, create stock or deliver supplies");
   VCheck(page.Cards.Select(c=>((RectTransform)c.transform).anchoredPosition).SequenceEqual(positions),"learning does not move cards between sections or change row positions");
   page.scroll.verticalNormalizedPosition=1;yield return CaptureBakingTimers("02_逐张点击后彩色卡.png");
   tablet.Close();newItemsUi.Sync();artistTutorial.Sync();VCheck(artistTutorial.CurrentId=="TXT-SUP-04","only after all five actual card clicks does ordering guidance follow");
  }
  void DeliverCurrentFixtureOrder()
  {
   foreach(var recipe in model.Order.cakes){var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);var plate=new Item(Kind.Plate);plate.cakes.Add(cake);model.held=plate;KitchenChecks.Require(model.Press(Spot.Delivery),"route fixture actual plate delivery");}
   TickCustomerArrival(0);
  }
  IEnumerator CheckCustomerJourneyAndExploration()
  {
   tablet.Close();newItemsUi.Sync();ShopFeedbackFixture();Teleport(world.SpawnPosition);BeginCustomerArrival();
   var binding=GetComponent<ShopEntranceBinding>();var path=binding.customerRoute;
   VCheck(path.Length>=6&&Vector3.Distance(path[0],path[1])>=5&&Vector3.Angle(path[1]-path[0],path[2]-path[1])>70,"customer walks a substantial outside street segment before turning toward the door");
   var blockers=new HashSet<string>();Physics.SyncTransforms();
   for(int i=1;i<path.Length;i++)for(float t=0;t<=1;t+=.05f){var p=Vector3.Lerp(path[i-1],path[i],t);foreach(var hit in Physics.OverlapCapsule(p+Vector3.up*.55f,p+Vector3.up*1.1f,.44f,~(1<<2),QueryTriggerInteraction.Ignore))if(hit.bounds.max.y>p.y+.1f)blockers.Add(hit.name);}
   File.WriteAllText(Path.Combine(EvidenceDirectory,"路线碰撞.txt"),string.Join("\n",blockers));
   VCheck(blockers.Count==0,"authored approach and departure path clears scene colliders: "+string.Join(",",blockers));
   var first=customerArrival.Actor;TickCustomerArrival(1);
   VCheck(first.gameObject.activeSelf&&Vector3.Distance(first.position,path[0])>1&&Mathf.Abs(first.position.z-path[0].z)<.03f&&model.WaitingForCustomer&&model.waitingTime==0,"customer visibly walks along the street before turning, without an early order timer");
   for(int n=0;n<600&&!customerArrival.Arrived;n++)TickCustomerArrival(.1f);
   VCheck(customerArrival.Arrived&&!model.WaitingForCustomer,"customer reaches the real ordering counter after the complete bent entrance route");
   DeliverCurrentFixtureOrder();VCheck(customerArrival.Leaving&&first.gameObject.activeSelf,"served customer starts walking out instead of disappearing");
   bool outsideTurn=false;
   for(int n=0;n<700&&first.gameObject.activeSelf;n++){TickCustomerArrival(.1f);if(Vector3.Distance(first.position,path[1])<.12f)outsideTurn=true;if(outsideTurn&&Vector3.Distance(first.position,path[1])>1&&first.gameObject.activeSelf)break;}
   VCheck(outsideTurn&&first.gameObject.activeSelf,"departing customer turns outside the door and remains visible for the street walk");
   for(int n=0;n<700&&first.gameObject.activeSelf;n++)TickCustomerArrival(.1f);
   VCheck(!first.gameObject.activeSelf&&Vector3.Distance(first.position,path[0])<.05f,"customer hides only at the distant street endpoint");
   for(int index=1;index<3;index++){
    TickCustomerArrival(.1f);for(int n=0;n<700&&!customerArrival.Arrived;n++)TickCustomerArrival(.1f);
    DeliverCurrentFixtureOrder();
    if(index==1){var actor=customerArrival.Actor;for(int n=0;n<700&&actor.gameObject.activeSelf;n++)TickCustomerArrival(.1f);}
   }
   var finalActor=customerArrival.Actor;while(model.moneyOnTable>0){model.held=null;KitchenChecks.Require(model.Press(Spot.Delivery),"collect final route fixture receipt");}
   TickBusinessPersistence();
   VCheck(model.Business.Closed&&customerArrival.Leaving&&finalActor.gameObject.activeSelf,"day closing and kitchen cleanup preserve the final customer's actual departure");
   if(PendingBusinessNotice!=null)CompleteBusinessNotice(PendingBusinessNotice);TickBusinessPersistence();CloseDayLedger();artistTutorial.Sync();endShiftView.Refresh();yield return new WaitForSecondsRealtime(.2f);
   VCheck(endShiftView.ExploreButton.gameObject.activeInHierarchy&&endShiftView.LedgerButton.gameObject.activeInHierarchy&&endShiftView.ActionButton.gameObject.activeInHierarchy,"closing presents ledger, stay-in-shop and next-day choices together");
   yield return CaptureBakingTimers("03_收工后可选择留店.png");
   ClickCookingHud(endShiftView.ExploreButton);artistTutorial.Sync();endShiftView.Refresh();yield return new WaitForSecondsRealtime(.15f);
   VCheck(ClosingExploring&&!Paused&&!artistTutorial.Adapter.page.gameObject.activeInHierarchy&&!endShiftView.ActionButton.gameObject.activeInHierarchy&&endShiftView.ReturnButton.gameObject.activeInHierarchy,"stay-in-shop hides the dialogue and large choices, releases gameplay movement and keeps a return entrance");
   int day=model.BusinessDay,balance=model.balance;float clock=model.BusinessElapsedSeconds;Vector3 start=world.cat.position;DrivePlayer(Vector3.right,false,false,.15f);model.Tick(2,false);
   VCheck(Vector3.Distance(start,world.cat.position)>.03f&&model.BusinessDay==day&&model.balance==balance&&model.BusinessElapsedSeconds==clock,"player can actually walk while the completed day's clock, balance and day remain unchanged");
   VCheck(CursorShouldLockForCurrentPage(new UiCursorState{started=true,focused=true}),"free exploration restores normal mouse-look instead of leaving the closing pointer unlocked");
   ClickCookingHud(endShiftView.ReturnButton);artistTutorial.Sync();endShiftView.Refresh();yield return new WaitForSecondsRealtime(.15f);
   VCheck(!ClosingExploring&&endShiftView.ExploreButton.gameObject.activeInHierarchy&&!CursorShouldLockForCurrentPage(new UiCursorState{started=true,focused=true}),"return entrance restores clickable closing choices");
   ClickCookingHud(endShiftView.ActionButton);yield return null;
   VCheck(model.BusinessDay==day+1&&customerArrival.Leaving&&finalActor.gameObject.activeSelf,"starting next preparation preserves an in-progress departure instead of popping the customer away");
   for(int n=0;n<700&&finalActor.gameObject.activeSelf;n++)TickCustomerArrival(.1f);
   VCheck(!finalActor.gameObject.activeSelf&&Vector3.Distance(finalActor.position,path[0])<.05f,"final customer completes the outside street segment even across the next preparation boundary");
  }
 }
}
