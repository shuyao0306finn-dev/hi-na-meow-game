using System;
using System.Collections;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
  IEnumerator CheckBusinessRuntime(){
   yield return new WaitForSecondsRealtime(.6f);
   openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();
   yield return new WaitForSecondsRealtime(.6f);
   fishOpening.Page.PlayerName.text="营业核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();
   yield return new WaitForSecondsRealtime(1.5f);
   firstDay.TryConfirmNames("营业核对","小店",out _);
   firstDay.ObserveMovement(.6f,20);
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   typeof(ArtistTutorialBridge).GetField("openingDone",flags).SetValue(artistTutorial,true);
   typeof(ArtistTutorialBridge).GetField("introPracticeRead",flags).SetValue(artistTutorial,true);
   TutorialSkipConfirmed();artistTutorial.Sync();
   TutorialRequire(TryOpenDoor()&&model.WaitingForCustomer&&HasBusinessSave,"opening writes a checkpoint before first customer arrival");
   for(int i=0;i<8;i++)TickCustomerArrival(2);
   TutorialRequire(!model.WaitingForCustomer,"actual customer reaches counter before orders");
   model.book.index=1;artistTutorial.Sync();
   TutorialRequire(artistTutorial.CurrentId=="TXT-SUP-01","business ingredient teaching retained without repeated cooking");
   tablet.Open();tablet.OpenApp(TabletApp.Unlocks);artistTutorial.Sync();
   TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"ingredient page hides the entire tutorial overlay");
   tablet.Close();artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TXT-SUP-03","learning resumes after closing the tablet");
   int before=model.balance;yield return ReadTutorial("TXT-SUP-03");
   // The delivered new-items page grants each ingredient only after its card
   // request succeeds. Reading the dialogue alone no longer unlocks all five.
   yield return OpenNews();
   foreach(string key in new[]{"X","J","H","C","R"})yield return NewsCard(key);
   tablet.Close();newItemsUi.Sync();artistTutorial.Sync();
   TutorialRequire(SupplyGuideState.AllFiveUnlocked(model)&&model.balance==before,"all five learnings are free");
   TutorialRequire(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Floss,1),new CartLine(SupplySku.Strawberry,1),new CartLine(SupplySku.Cream,1),new CartLine(SupplySku.Chocolate,1)},out _)&&model.balance==before-100,"the teaching supply order costs money");
   model.held=null;TutorialRequire(model.commerce.TryReceiveBox(out _),"paid ingredients require actual receipt");
   artistTutorial.Sync();yield return ReadTutorial("TXT-SUP-07");artistTutorial.Sync();
   TutorialRequire(!(artistTutorial.CurrentId??string.Empty).StartsWith("TXT-SUP-",StringComparison.Ordinal),
    "receipt ends supply teaching while preserving first freezer guidance: "+artistTutorial.CurrentId);
   // Preparation was tested separately. Real deliveries and receipts exercise the new day lifecycle.
   model.book.index=0;
   foreach(var order in model.book.orders.ToArray()){
    model.WaitingForCustomer=false;
    foreach(var recipe in order.cakes){
     model.flourStock--;foreach(var ingredient in recipe){if(IntroduceAndFridgeContract.IsCold(ingredient))model.coldStock[ingredient]--;else model.shelfStock[ingredient]--;}
     var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);var plate=new Item(Kind.Plate);plate.cakes.Add(cake);model.held=plate;
     TutorialRequire(model.Press(Spot.Delivery),"scene model accepts one cake per plate "+order.id);
    }
    TutorialRequire(model.AdvanceCustomerAfterServing(),"scene model advances the completed visit "+order.id);
   }
   while(model.moneyOnTable>0)TutorialRequire(model.Press(Spot.Delivery),"scene collects actual pending payment");
   TickBusinessPersistence();
   TutorialRequire(model.Business.Closed&&CanStartNextBusinessDay&&model.balance==500,"final receipt charges one daily fee and saves completed day");
   TutorialRequire(PendingBusinessNotice=="TXT-END-FEE-01"&&CompleteBusinessNotice("TXT-END-FEE-01")&&!CompleteBusinessNotice("TXT-END-FEE-01"),"first daily-fee explanation is available only after payment and completes once");
   TickBusinessPersistence();
   TutorialRequire(businessSaves.TryRead(out var closing,out _)&&closing.phase=="Closing","saved continuation is Closing");
   TutorialRequire(closing.rules.completedNotices.Contains("TXT-END-FEE-01"),"daily-fee explanation completion persists with the closing checkpoint");
   TutorialRequire(TryStartNextDay()&&model.BusinessDay==2&&CurrentDayPhase==DayPhase.PreOpen,"saved closing permits next day without repeating first-day teaching");
   artistTutorial.Sync();TutorialRequire(!firstDay.Active,
    "later day does not restart opening or practice; pending one-time guidance remains: "+artistTutorial.CurrentId);
   TutorialRequire(businessSaves.TryRead(out var last,out _)&&last.day==1,"mid-next-day progress cannot overwrite completed checkpoint");
   TutorialRequire(TryOpenDoor(),"actual door accepts later-day opening");
   TutorialRequire(TryContinueBusiness(out _)&&model.BusinessDay==1&&CurrentDayPhase==DayPhase.Closing&&model.held==null,"continue restores completed day without phantom held objects");
   TutorialRequire(AcknowledgeBusinessRank(BusinessBoard.Wealth,"999"),"rank acknowledgement accepts only the displayed target");
   TickBusinessPersistence();
   TutorialRequire(businessSaves.TryRead(out var acknowledged,out _)&&acknowledged.rules.lastWealth=="999","completed rank animation is persisted");
   TutorialRequire(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Flour,50)},out _)&&IsBankrupt&&!model.commerce.BoxWaiting,"debt crossing triggers terminal state without a supply box");
   TutorialRequire(CurrentDayPhase==DayPhase.Bankrupt&&!TryStartNextDay()&&!tablet.IsOpen,"terminal state closes conflicting pages and blocks next day");
   TutorialRequire(businessSaves.TryRead(out var terminal,out _)&&terminal.phase=="Bankrupt","bankruptcy checkpoint is immediate");
   string run=model.Business.data.runId;string owner=model.shop.ownerName,shop=model.shop.shopName;var player=ConfirmedPlayerId;
   TutorialRequire(RestartAfterBankruptcy()&&model.Business.data.runId!=run&&model.balance==200&&model.Business.data.allTeachingSkipped,"restart creates a fresh skipped-teaching run at 200");
   TutorialRequire(model.shop.ownerName==owner&&model.shop.shopName==shop&&ConfirmedPlayerId==player&&model.flourStock==8&&model.shelfStock[Ingredient.Potato]==4,"restart preserves chosen identity and restores starting stocks");
   artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy&&model.DayOpen,"restarted business has no first-day or supply teaching");
   yield return CaptureOpening("营业规则联调_破产重开.png");
   System.IO.File.WriteAllText(System.IO.Path.Combine(EvidenceDirectory,"营业规则联调.txt"),"PASS: free learning, paid supplies, receiving, no repeated cooking, actual collections, daily fee, Closing checkpoint, next day, rank acknowledgement, bankruptcy and restart.");
  }
 }
}
