using System;
using System.IO;
using System.Linq;
using MeowKitchen;
using UnityEngine;
public static class BusinessModelChecks {
 static int count;
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;Debug.Log("BUSINESS_MODEL_PASS "+text);}
 static Item Cake(Ingredient[] ingredients){var item=new Item(Kind.FoldedCake);item.contents.AddRange(ingredients);return item;}
 static void Unlock(KitchenModel model){foreach(var ingredient in Ingredients.All)if(ingredient.id!=Ingredient.Potato)model.commerce.TryUnlock(ingredient.id,out _);}
 public static void Run(){
  count=0;
  var model=new KitchenModel(null,null,true,true);model.ConfigureCustomerFlow(true);model.flourStock--;model.shelfStock[Ingredient.Potato]--;model.RecordTeachingCost(15);Unlock(model);
  // The delivery loop consumes food directly, so give the kitchen enough stock for the whole day.
  model.flourStock=8;
  foreach(var def in Ingredients.All){if(IntroduceAndFridgeContract.IsCold(def.id))model.coldStock[def.id]=10;else model.shelfStock[def.id]=10;}
  Check(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Floss,1),new CartLine(SupplySku.Strawberry,1),new CartLine(SupplySku.Cream,1),new CartLine(SupplySku.Chocolate,1)},out _),"five actual paid supply packs");
  Check(model.commerce.TryReceiveBox(out _)&&!model.commerce.TryReceiveBox(out _),"receiving actual supply box once");
  var firstOpening=model.CaptureBusiness(PlayerId.Tabby,"Opening");firstOpening.openingDone=firstOpening.introPracticeRead=true;
  var root="D:/business-model-evidence/"+Guid.NewGuid().ToString("N");var store=new BusinessSaveStore(root);
  Check(store.TryWrite(firstOpening,out var error),"first opening checkpoint writes: "+error);
  Check(model.TryOpenDay(),"actual first door state opens");
  foreach(var order in model.book.orders.ToArray()){
   typeof(KitchenModel).GetProperty("WaitingForCustomer").SetValue(model,false); // Arrival fixture; scene walking is checked separately.
   int beforePayments=model.Business.data.payments.Count;
   foreach(var recipe in order.cakes.Reverse()){
    // Food preparation itself was verified earlier; these fixtures isolate new accounting.
    model.flourStock--;foreach(var ingredient in recipe){if(IntroduceAndFridgeContract.IsCold(ingredient))model.coldStock[ingredient]--;else model.shelfStock[ingredient]--;}
    var plate=new Item(Kind.Plate);plate.cakes.Add(Cake(recipe));model.held=plate;
    Check(model.Press(Spot.Delivery),"actual delivery accepts a single plate "+order.id);
   }
   Check(model.Business.data.payments.Count==beforePayments+1,"one settlement per completed order "+order.id);
   Check(model.AdvanceCustomerAfterServing(),"customer advances independently of pending money "+order.id);
  }
  long openingBalance=model.balance;
  Check(model.moneyOnTable==500&&model.balance==openingBalance&&!model.Business.Closed&&model.Business.RankText(BusinessBoard.Wealth)=="N",
        "uncollected money does not enter balance, fee or rank; actual money="+model.moneyOnTable+
        " balance="+model.balance+" closed="+model.Business.Closed+" rank="+model.Business.RankText(BusinessBoard.Wealth));
  for(int i=0;i<3;i++)Check(model.Press(Spot.Delivery),"actual receipt collection "+i);
  long closedBalance=model.balance;
  var summary=model.Business.data.summary;
  Check(model.Business.Closed&&closedBalance==openingBalance+500-summary.fixedExpenses&&
        model.TodayProfit==summary.receipts-summary.soldCost-summary.teachingCost-summary.wasteCost-summary.fixedExpenses&&
        model.Business.data.summary.wasteCost==0,
        "actual final receipt closes once and profit follows today's real ledger; closed="+model.Business.Closed+
        " balance="+closedBalance+" expected="+(openingBalance+500-summary.fixedExpenses)+" profit="+model.TodayProfit+
        " receipts="+model.TodayReceipts+" purchases="+model.TodayPurchases+" teaching="+model.TeachingCost+
        " sold="+summary.soldCost+" fixed="+summary.fixedExpenses+" waste="+summary.wasteCost);
  Check(model.Business.data.paidFeeDays.Count==1&&!model.FinishBusinessDay(),"duplicate close cannot charge another fee");
  Check(model.held==null&&model.pan==null&&model.slots.Values.Count(i=>i!=null&&i.sharedBowl)==1,"end-of-day food cleanup keeps one white bowl");
  var closing=model.CaptureBusiness(PlayerId.Tabby,"Closing");Check(store.TryWrite(closing,out error),"completed round checkpoint writes: "+error);
  Check(store.TryRead(out var restoredSave,out _)&&restoredSave.phase=="Closing","continue targets completed round");
  var restored=KitchenModel.RestoreBusiness(restoredSave);
  Check(restored.balance==closedBalance&&restored.Business.data.paidFeeDays.SequenceEqual(new[]{1})&&restored.reviews.Count==3,"restore cash, fees and all reviews");
  Check(restored.reviews.MarkReadUpTo(20)==0&&restored.reviews.UnreadCount==3,"viewing reviews cannot turn reply state into read state");
  var review=restored.reviews.Entries[0];Check(restored.reviews.TryReply(review.reviewId,"谢谢光顾喵！")&&!restored.reviews.TryReply(review.reviewId,"重复"),"reply commits once");
  long profitBeforePurchase=restored.TodayProfit;
  Check(restored.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Flour,1)},out _)&&restored.balance==closedBalance-5&&restored.TodayProfit==profitBeforePurchase,"unused purchase changes cash but not consumed-food profit");
  string box=restored.commerce.Box.boxId;
  var withBox=restored.CaptureBusiness(PlayerId.Tabby,"Closing");Check(store.TryWrite(withBox,out error)&&store.TryWrite(withBox,out error),"closed-round edits update checkpoint without another fee");
  Check(restored.BeginNextDay()&&restored.BusinessDay==2&&restored.commerce.Box.boxId==box&&!restored.DayOpen,"next day keeps paid pending box and starts before opening");
  Check(restored.book.orders.Length>=3&&restored.book.orders.Length<=5&&restored.book.orders.All(o=>Orders.All.Any(c=>c.customer==o.customer)),"later queues use three to five visits without changing customer identities");
  string signature=string.Join("|",restored.book.orders.Select(o=>o.customer+o.RequestLine()));
  Check(signature==string.Join("|",BusinessMenu.Generate(restored).Select(o=>o.customer+o.RequestLine())),"same run seed and day retain queue");
  Check(store.TryRead(out var previousDay,out _)&&previousDay.day==1&&previousDay.phase=="Closing","starting another day does not replace completed checkpoint");
  var validFile=Path.Combine(root,"BusinessSaves/main/checkpoint.json");File.WriteAllText(validFile,"damaged");
  Check(store.TryRead(out var recovered,out var message)&&recovered.balance==closedBalance-5&&message.Contains("备份"),"damaged current save restores validated backup");
  var debt=KitchenModel.RestoreBusiness(recovered);Check(debt.reviews.Entries[0].Replied&&debt.reviews.Entries[0].replyText=="谢谢光顾喵！","reply state survives round restore");
  Check(debt.commerce.TryReceiveBox(out _),"pending paid box can be received after restore");
  long bankruptcySetup=-299-debt.balance;Check(debt.Business.TryCash("bankruptcy setup",(int)bankruptcySetup,"测试")&&debt.balance==-299&&!debt.Business.Bankrupt,"bankruptcy setup leaves the till solvent");
  Check(debt.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Flour,1)},out _)&&debt.Business.Bankrupt&&!debt.commerce.BoxWaiting,"bankrupt purchase is paid but creates no receivable goods");
  int terminalBalance=debt.balance;Check(!debt.commerce.TryReceiveBox(out _)&&!debt.Press(Spot.Flour)&&!debt.Business.TryCash("late rescue",1000,"餐费"),"terminal model refuses receiving, food and queued cash");
  var terminal=debt.CaptureBusiness(PlayerId.Tabby,"Bankrupt");Check(store.TryWrite(terminal,out error),"terminal record writes immediately: "+error);
  Check(store.TryWrite(recovered,out error)&&store.TryRead(out var terminalWins,out _)&&terminalWins.phase=="Bankrupt"&&terminalWins.balance==terminalBalance,"terminal record wins over older closing checkpoint");
  var restarted=new KitchenModel(null,null,true,true);restarted.shop=new ShopProfile("测试店","shop.cover"){ownerName="测试老板"};restarted.Business.data.allTeachingSkipped=true;Unlock(restarted);
  var restart=restarted.CaptureBusiness(PlayerId.Tabby,"Opening");restart.supersedesRunId=terminal.rules.runId;restart.openingDone=restart.introPracticeRead=true;
  BusinessCheckpoint restartRead=null;
  Check(store.TryWrite(restart,out error)&&store.TryRead(out restartRead,out _)&&restartRead.balance==200&&restartRead.player==PlayerId.Tabby&&restartRead.rules.allTeachingSkipped,"bankruptcy restart replaces terminal checkpoint with preserved identity");
  var restartModel=KitchenModel.RestoreBusiness(restartRead);Check(!restartModel.Business.Collect(model.Business.data.payments[0].id,100),"old-run receipt cannot enter restarted run");
  string blockedRoot=root+"-blocked";File.WriteAllText(blockedRoot,"file occupies expected directory");var failingStore=new BusinessSaveStore(blockedRoot);
  Check(!failingStore.TryWrite(restart,out error)&&error.Contains("存档没写好"),"save I/O failure is explicit");File.Delete(blockedRoot);
  Check(failingStore.TryWrite(restart,out _)&&restart.balance==200,"save retry writes same result without another cash transaction");
  var batch=new KitchenModel(new PrototypeConfig{processingSeconds=2,bakingStageSeconds=5},null,true,true);batch.dayRuntime.dayIndex=3;batch.Business.TryCash("test fixture income",400,"测试收入");
  Check(batch.TryBuyBowlUpgrade(2,out _)&&!batch.TryBuyBowlUpgrade(2,out _),"medium capacity paid upgrade only once");
  batch.held=batch.At(Spot.BowlShelf);batch.slots[Spot.BowlShelf]=null;
  Check(batch.SelectBatterBatch(2)&&!batch.SelectBatterBatch(3)&&batch.Press(Spot.Flour)&&batch.flourStock==6,"batch flour is deducted once for selected two portions");
  batch.Work(Spot.Water,2);var batter=batch.held;batch.slots[Spot.Mixing]=batter;batch.held=new Item(Kind.Mixer);
  batch.WorkMix(batter,1.9f);batch.WorkMix(batter,2f);Check(batter.kind==Kind.WetBowl,"two-portion mixing is not done before four effective seconds");
  batch.WorkMix(batter,.1f);batch.slots[Spot.Mixing]=null;batch.held=batter;
  Check(batter.kind==Kind.Batter&&batch.Press(Spot.Pan)&&batter.batchServings==1&&!batch.Press(Spot.Pan)&&batter.batchServings==1&&batch.Press(Spot.Pan2)&&batch.held.sharedBowl&&batch.held.kind==Kind.SmallBowl,"each empty pan takes one portion; occupied pan cannot consume the remainder");
  var poor=new KitchenModel(null,null,true,true);poor.Business.TryCash("debt",-499,"采购");
  Check(poor.commerce.TryUnlock(Ingredient.Cream,out _)&&poor.balance==-299&&poor.commerce.StockOf(SupplySku.Cream)==0,"negative but solvent balance still permits free learning without free goods");
  Directory.CreateDirectory("D:/business-model-evidence");File.WriteAllText("D:/business-model-evidence/result.txt","PASS "+count+" actual-model accounting, save and batch checks\n"+root);Debug.Log("BUSINESS_MODEL_CHECKS_PASS "+count);
 }
}
