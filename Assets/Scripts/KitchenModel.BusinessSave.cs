using System;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenModel {
  public BusinessCheckpoint CaptureBusiness(PlayerId player,string phase){
   if(Business==null)throw new InvalidOperationException("This mode does not have a business save.");
   var save=new BusinessCheckpoint{day=BusinessDay,balance=balance,startingBalance=config.initialBalance,flour=flourStock,orderIndex=book.index,purchases=TodayPurchases,teachingCost=TeachingCost,receipts=TodayReceipts,phase=phase,player=player,reviewRoundId=reviews.RoundId,shop=new ShopProfile(shop.shopName,shop.coverKey){ownerName=shop.ownerName},rules=JsonUtility.FromJson<BusinessRunData>(JsonUtility.ToJson(Business.data)),supplies=commerce.Capture(),held=ItemSnapshot.From(held),orders=book.orders.Select(OrderSnapshot.From).ToArray()};
   foreach(SupplySku sku in Enum.GetValues(typeof(SupplySku)))if(sku!=SupplySku.Flour)save.stocks.Add(new StockSnapshot{sku=sku,units=commerce.StockOf(sku)});
   foreach(var slot in slots)save.slots.Add(new SlotSnapshot{spot=slot.Key,item=ItemSnapshot.From(slot.Value)});
   foreach(var panSpot in BakingSpots)save.pans.Add(new PanSnapshot{spot=panSpot,cake=ItemSnapshot.From(CakeInPan(panSpot)),elapsed=BakeTimeAt(panSpot)});
   save.reviews=reviews.Entries.Select(ReviewSnapshot.From).ToList();save.magicPhase=magicFridge.phase;save.magicProgress=magicFridge.progress;save.businessElapsedSeconds=BusinessElapsedSeconds;return save;
  }
  public static KitchenModel RestoreBusiness(BusinessCheckpoint save,PrototypeConfig settings=null){
   BusinessSaveStore.Validate(save);
   var model=new KitchenModel(settings,null,true,true);
   model.shop=new ShopProfile(save.shop.shopName,save.shop.coverKey){ownerName=save.shop.ownerName};
   model.balance=save.balance;model.flourStock=save.flour;model.dayRuntime.dayIndex=save.day;
   model.BusinessElapsedSeconds=save.businessElapsedSeconds;
   model.dayRuntime.dayOpen=save.phase=="Opening";model.dayRuntime.openedOnce=model.dayRuntime.dayOpen;
   model.TodayReceipts=save.receipts;model.TodayPurchases=save.purchases;model.TeachingCost=save.teachingCost;
   model.Business=new BusinessRules(model,JsonUtility.FromJson<BusinessRunData>(JsonUtility.ToJson(save.rules)));
   model.shelfStock.Clear();model.coldStock.Clear();foreach(var def in Ingredients.All)model.shelfStock[def.id]=0;
   foreach(var stock in save.stocks){Ingredient ingredient;if(!CommerceState.TryIngredientOf(stock.sku,out ingredient))continue;if(IntroduceAndFridgeContract.IsCold(ingredient))model.coldStock[ingredient]=stock.units;else model.shelfStock[ingredient]=stock.units;}
   model.commerce.Restore(save.supplies);
   model.book.Replace(save.orders.Select(o=>o.ToOrder()).ToArray());model.book.index=save.orderIndex;
   model.reviews.Reset(save.reviewRoundId);model.reviews.BeginDay(save.reviewRoundId,save.day);foreach(var review in save.reviews)model.reviews.Add(review.ToEntry());
   model.slots.Clear();foreach(Spot spot in Enum.GetValues(typeof(Spot)))model.slots[spot]=null;foreach(var slot in save.slots)model.slots[slot.spot]=slot.item?.ToItem();
   foreach(var pan in save.pans){model.PanState(pan.spot).Cake=pan.cake?.ToItem();model.PanState(pan.spot).Elapsed=pan.elapsed;}
   model.held=save.held?.ToItem();model.WaitingForCustomer=model.dayRuntime.dayOpen;
   foreach(var placed in save.placed)model.onFloor.Add(placed.item.ToItem());
   model.RestorePermanentBowls();
   model.magicFridge.phase=save.magicPhase;model.magicFridge.progress=save.magicProgress;
   model.ranking=0;int.TryParse(model.Business.RankText(BusinessBoard.Satisfaction),out model.ranking);
   model.message=save.phase=="Bankrupt"?"小店暂时歇业啦。":save.phase=="Closing"?"已恢复最近完成营业日的收工状态。":"已恢复首日开门起点。";
   return model;
  }
 }
 public sealed partial class CommerceState {
  public SupplySnapshot Capture(){
   var snapshot=new SupplySnapshot{roundId=roundId,sequence=boxSeq,quantityVersion=2,unlocked=unlocked.ToArray()};
   if(box!=null){snapshot.id=box.boxId;snapshot.paid=box.paid;foreach(var line in box.packs)snapshot.lines.Add(new SupplyLineSnapshot{sku=line.Key,packs=line.Value});}
   return snapshot;
  }
  public void Restore(SupplySnapshot snapshot){
   if(snapshot==null)throw new ArgumentException("Missing supply state.");
   roundId=snapshot.roundId;boxSeq=snapshot.sequence;unlocked.Clear();foreach(var item in snapshot.unlocked)unlocked.Add(item);
   box=string.IsNullOrEmpty(snapshot.id)?null:new SupplyBox(snapshot.id,snapshot.paid);
   // Only legacy save migration retains the historical packaging conversion.
   // New purchases and all subsequent snapshots store actual portions directly.
   if(box!=null)foreach(var line in snapshot.lines)box.packs.Add(line.sku,checked(line.packs*(snapshot.quantityVersion<2?(line.sku==SupplySku.Flour?4:2):1)));events.Clear();
  }
 }
}
