using System;
using System.Linq;
namespace MeowKitchen
{
 public partial class KitchenModel
 {
  Item terracottaBowl,whiteFillingBowl;
  void ResetPermanentBowls()
  {
   if(!useSharedBowl){slots[Spot.BowlShelf]=new Item(Kind.Bowl);return;}
   if(terracottaBowl==null)terracottaBowl=new Item(Kind.Bowl);
   if(whiteFillingBowl==null)whiteFillingBowl=new Item(Kind.SmallBowl,true);
   ClearBowl(terracottaBowl);ClearBowl(whiteFillingBowl);
   slots[Spot.BatterShelf]=terracottaBowl;slots[Spot.BowlShelf]=whiteFillingBowl;
  }
  static void ClearBowl(Item item)
  {item.kind=item.bowlType==BowlType.Terracotta?Kind.Bowl:Kind.SmallBowl;item.progress=0;item.task=null;item.stock=0;item.coldRaw=false;item.contents.Clear();item.cakes.Clear();item.batchServings=item.selectedServings=1;}
  internal void RestorePermanentBowls()
  {
   if(!useSharedBowl)return;
   var items=AllItems().Where(i=>i!=null).Distinct().ToArray();
   terracottaBowl=items.SingleOrDefault(i=>i.bowlType==BowlType.Terracotta);
   whiteFillingBowl=items.SingleOrDefault(i=>i.bowlType==BowlType.WhiteFilling);
   if(terracottaBowl==null){terracottaBowl=new Item(Kind.Bowl);if(!ReturnItem(terracottaBowl,Spot.BatterShelf))throw new InvalidOperationException("Missing terracotta bowl restore space");}
   if(whiteFillingBowl==null){whiteFillingBowl=new Item(Kind.SmallBowl,true);if(!ReturnItem(whiteFillingBowl,Spot.BowlShelf))throw new InvalidOperationException("Missing filling bowl restore space");}
  }
 }
}
