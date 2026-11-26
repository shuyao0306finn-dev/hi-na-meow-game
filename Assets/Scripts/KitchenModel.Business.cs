using System;
using System.Linq;
namespace MeowKitchen {
 public partial class KitchenModel {
  public BusinessRules Business {get;private set;}
  public float BusinessElapsedSeconds {get;internal set;}
  public int BusinessMinute=>Math.Min(1439,(int)(BusinessElapsedSeconds/60));
  public void ConfigureCustomerFlow(bool automatic)=>AutoCustomerFlow=automatic;
  OrderDef[] initialBusinessOrders;
  void InitializeBusinessRules(){
   BusinessElapsedSeconds=0;
   if(!economy){Business=null;return;}
   if(initialBusinessOrders==null)initialBusinessOrders=book.orders.ToArray();
   book.Replace(initialBusinessOrders);
   string seed=Business?.data.profileSeed;
   Business=new BusinessRules(this);if(seed!=null)Business.data.profileSeed=seed;
   reviews.Reset(Business.data.runId+":day:1");commerce.Reset(Business.data.runId);
   reviews.BeginDay(Business.data.runId+":day:1",1);
   Business.StartDay(InventoryAssetValue());
  }
  public int InventoryAssetValue(){
   long total=(long)flourStock*5+(commerce.BoxWaiting?commerce.Box.paid:0);
   foreach(var ingredient in Ingredients.All)total+=(long)commerce.StockOfIngredient(ingredient.id)*10;
   return checked((int)total);
  }
  public bool FinishBusinessDay(){
   if(Business==null||!AllOrdersDone||pendingPayments.Count>0)return false;
   bool changed=Business.TryCloseDay(true,checked((int)TodayReceipts),TodayPurchases,TeachingCost,InventoryAssetValue());
   if(changed&&!Business.Bankrupt){ClearDailyKitchen();int.TryParse(Business.RankText(BusinessBoard.Satisfaction),out ranking);}
   return changed;
  }
  void ClearDailyKitchen(){
   deliveredCakes.Clear();onFloor.Clear();slots.Clear();foreach(Spot spot in Enum.GetValues(typeof(Spot)))slots[spot]=null;
   slots[Spot.BowlShelf]=useSharedBowl?new Item(Kind.SmallBowl,true):new Item(Kind.Bowl);
   slots[Spot.ToolShelf]=new Item(Kind.Mixer);slots[Spot.ExtinguisherShelf]=new Item(Kind.Extinguisher);
   slots[Spot.PlateShelf]=useSharedBowl?null:new Item(Kind.Plate);
   firstPan.Clear();secondPan.Clear();held=null;wash.Reset();magicFridge.ResetDay();
  }
  public bool CanOperateBusiness=>Business==null||(!Business.Bankrupt&&!Business.SaveBlocked&&!Business.Closed);
  public float ProcessingDuration(Item item)=>config.processingSeconds*(item!=null&&item.kind==Kind.WetBowl?Math.Max(1,item.batchServings):1);
  public bool SelectBatterBatch(int servings){
   int capacity=Business?.data.bowlTier??1;
   if(!CanOperateBusiness||held==null||!(HasEmptySharedBowl||held.kind==Kind.Bowl)||servings<1||servings>capacity)return false;
   held.selectedServings=servings;return true;
  }
  public bool TryBuyBowlUpgrade(int capacity,out string reason){
   if(Business==null||Business.Bankrupt||Business.SaveBlocked){reason="当前不能购买升级。";return false;}
   if(capacity<2||capacity>3||capacity<=Business.data.bowlTier){reason="该容量已经拥有或无效。";return false;}
   int day=capacity==2?3:5,price=capacity==2?600:950;
   if(BusinessDay<day){reason="第 "+day+" 天才开放。";return false;}
   if(balance<price){reason="升级不能赊账，小鱼干还不够。";return false;}
   if(!Business.TryCash(Business.data.runId+":bowl:"+capacity,-price,"面糊容量升级")){reason="升级未完成。";return false;}
   Business.data.bowlTier=capacity;Business.CompleteMutation();reason="";return true;
  }
 }
}
