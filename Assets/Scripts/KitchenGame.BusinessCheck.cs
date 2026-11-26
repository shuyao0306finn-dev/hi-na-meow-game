using System;
using System.Collections;
using System.Collections.Generic;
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
   var firstDayOrders = model.book.orders.ToArray();
   var teachingCart = new List<CartLine>();
   var requiredIngredients = firstDayOrders.SelectMany(order => order.cakes)
    .SelectMany(recipe => recipe).GroupBy(ingredient => ingredient);
   foreach (var ingredient in requiredIngredients) {
    int shortage = ingredient.Count() - model.commerce.StockOfIngredient(ingredient.Key);
    if (shortage <= 0) continue;
    TutorialRequire(CommerceState.TrySkuOf(ingredient.Key, out var sku), "order ingredient can be purchased");
    teachingCart.Add(new CartLine(sku, shortage));
   }
   int expectedTeachingCost = teachingCart.Sum(line => line.packs * CommerceState.PackPriceOf(line.sku));
   TutorialRequire(model.commerce.TrySubmitOrder(teachingCart, out var teachingOrderError),
    "the teaching supply order is accepted: " + teachingOrderError);
   TutorialRequire(model.balance == before - expectedTeachingCost, "the teaching supply order deducts the sum of item prices");
   model.held=null;TutorialRequire(model.commerce.TryReceiveBox(out _),"paid ingredients require actual receipt");
   artistTutorial.Sync();yield return ReadTutorial("TXT-SUP-07");artistTutorial.Sync();
   TutorialRequire(!(artistTutorial.CurrentId??string.Empty).StartsWith("TXT-SUP-",StringComparison.Ordinal),
    "receipt ends supply teaching while preserving first freezer guidance: "+artistTutorial.CurrentId);
   // Preparation was tested separately. Real deliveries and receipts exercise the new day lifecycle.
   model.book.index=0;
   int expectedClosingBalance = before - expectedTeachingCost + firstDayOrders.Sum(order => order.price) - BusinessRules.DailyFee;
   foreach(var order in firstDayOrders){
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
   TutorialRequire(model.balance == expectedClosingBalance, "final receipt includes the supply cost and one daily fee");
   TutorialRequire(model.Business.Closed && CanStartNextBusinessDay,
    "final receipt saves the completed day: " + BusinessSaveError);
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
   var bankruptcySku = SupplySku.Flour;
   int balanceBeforeBankruptcyOrder = BusinessRules.BankruptcyLine + CommerceState.PackPriceOf(bankruptcySku);
   TutorialRequire(model.Business.TryCash("business-check:near-bankruptcy",
    balanceBeforeBankruptcyOrder - model.balance, "验收准备") && !IsBankrupt,
    "the test business starts just above the debt limit");
   TutorialRequire(model.commerce.TrySubmitOrder(new[] { new CartLine(bankruptcySku, 1) }, out _) &&
    model.balance == BusinessRules.BankruptcyLine && IsBankrupt && !model.commerce.BoxWaiting,
    "a valid order at the current item price crosses the debt limit without generating a supply box");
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
