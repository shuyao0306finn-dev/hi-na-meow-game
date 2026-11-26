using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MeowKitchen
{
 public partial class KitchenGame
 {
  int fridgeFixChecks;
  void FridgeRequire(bool value,string detail){KitchenChecks.Require(value,detail);fridgeFixChecks++;Debug.Log("FRIDGE_GUIDANCE_CHECK "+detail);}
  void PointAtAppliance(Spot spot){FocusArt(spot);FridgeRequire(StationInteraction==world.stations[spot],"actual reticle resolves appliance station "+spot);}
  IEnumerator CheckFridgeGuidanceFix(){
   yield return StartFeedbackFixture("引导核对");model.ConfigureCustomerFlow(true);model.WaitingForCustomer=false;
   var fridge=world.stations[Spot.StrawberryShelf];var freezer=world.stations[Spot.HamShelf];var fridgeRoot=fridge.binding.transform.parent;var freezerRoot=freezer.binding.transform.parent;
   var divider=world.kitchenArtRoot.GetComponentsInChildren<Transform>().Single(t=>t.name=="wall (7)").GetComponent<Renderer>().bounds;
   FridgeRequire(fridgeRoot.GetComponent<Renderer>().bounds.min.x>divider.max.x+.02f,"visible kitchen fridge is entirely on kitchen side of divider");
   FridgeRequire(freezerRoot.name=="Warehouse blue freezer"&&Vector3.Distance(freezer.position,freezerRoot.GetComponent<Renderer>().bounds.center)<1,"freezer station is attached to actual blue freezer rather than ham crate");
   FridgeRequire(Vector3.Distance(freezerRoot.position,new Vector3(-5.029f,.35f,-3.008f))<.02f,"freezer authored pose is unchanged");
   PointAtAppliance(Spot.StrawberryShelf);
   FridgeRequire(activeHighlightedItem==fridgeRoot&&selectedModelRenderers.Count>0,"reticle selects and highlights the same actual magic fridge");
   yield return CaptureBakingTimers("03_厨房冰箱位置与准星选中.png");
   AimWithPlayerCamera(fridge.AimPosition+Vector3.forward*2.5f);FindFocus();
   FridgeRequire(activeHighlightedItem!=fridgeRoot,"looking away clears fridge highlight instead of selecting stale empty-space marker");
   PointAtAppliance(Spot.StrawberryShelf);model.held=new Item(Kind.Strawberry);blockHeldKey=false;ApplyInteraction(true,true,false,.01f);artistTutorial.Sync();
   FridgeRequire(model.held==null&&model.magicFridge.phase!=MagicFridgePhase.Idle,"F at visible magic fridge inserts actual held strawberry");
   blockHeldKey=false;ApplyInteraction(true,false,false,.6f);FridgeRequire(model.magicFridge.progress>0&&model.magicFridge.phase!=MagicFridgePhase.Done,"held F begins real magic-fridge processing");
   ApplyInteraction(false,false,false,.1f);float partial=model.magicFridge.progress;
   FridgeRequire(partial>0,"released F preserves partial magic-fridge progress");
   blockHeldKey=false;ApplyInteraction(true,false,false,1.6f);RefreshVisuals(true);artistTutorial.Sync();
   FridgeRequire(model.magicFridge.phase==MagicFridgePhase.Done&&artistTutorial.CurrentId=="TUT-COLD-02D","two actual F seconds produce jam and retained magic guide asks for empty bowl");
   var bowl=model.At(Spot.BowlShelf);model.slots[Spot.BowlShelf]=null;model.held=bowl;FridgeRequire(bowl?.kind==Kind.SmallBowl,"test holds the real shared white bowl");
   blockHeldKey=false;ApplyInteraction(true,true,false,.01f);
   FridgeRequire(ReferenceEquals(model.held,bowl)&&bowl.kind==Kind.StrawberryJar&&model.magicFridge.phase==MagicFridgePhase.Idle,"jam fills the same real bowl and releases fridge without consuming or creating bowl");
   model.slots[Spot.BowlShelf]=bowl;bowl.kind=Kind.SmallBowl;model.held=null;
   foreach(var ingredient in new[]{Ingredient.Ham,Ingredient.Floss,Ingredient.Strawberry,Ingredient.Cream,Ingredient.Chocolate})model.commerce.TryUnlock(ingredient,out _);
   FridgeRequire(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Floss,1),new CartLine(SupplySku.Cream,1),new CartLine(SupplySku.Chocolate,1)},out _)&&model.commerce.TryReceiveBox(out _),"test uses real paid ordering and receipt to stock freezer");
   PointAtAppliance(Spot.HamShelf);FridgeRequire(activeHighlightedItem==freezerRoot&&selectedModelRenderers.Count>0,"reticle highlights actual blue freezer");
   yield return CaptureBakingTimers("04_仓库冰柜实际位置与高亮.png");
   blockHeldKey=false;ApplyInteraction(true,true,false,.01f);yield return new WaitForSecondsRealtime(.15f);
   FridgeRequire(ColdStorageOpen&&Paused&&coldStorageView.Page.IsOpen,"real F at blue freezer opens delivered freezer UI");
   int ham=model.commerce.StockOf(SupplySku.Ham);FridgeRequire(TryTakeColdFromStorage(ColdSku.Ham,out _)&&model.held?.kind==Kind.Ham&&model.commerce.StockOf(SupplySku.Ham)==ham-1,"actual second-order freezer stock can be taken into hands");
   FridgeRequire(TryPutBackColdFromStorage(out _)&&model.held==null&&model.commerce.StockOf(SupplySku.Ham)==ham,"valid raw ham returns once to same stock");
   CloseColdStorage();model.book.index=0;model.WaitingForCustomer=false;
   // Hazards must work during real business, with no cooking dialogue progression involved.
   model.held=new Item(Kind.Batter,true);FridgeRequire(model.Press(Spot.Pan),"real business batter starts first pan");model.held=null;model.Tick(10,false);artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId!="TUT-BURNT"&&artistTutorial.CurrentId!="TUT-FIRE-A","cooked cake does not produce fabricated burnt or fire guide");
   model.Tick(5,false);artistTutorial.Sync();FridgeRequire(artistTutorial.CurrentId=="TUT-BURNT","first actual fifteen-second burn retains business safety tutorial");
   model.Press(Spot.Pan);artistTutorial.Sync();FridgeRequire(artistTutorial.CurrentId=="TUT-BURNT","picked-up first burnt cake retains discard guidance");model.Press(Spot.Trash);artistTutorial.Sync();
   model.held=new Item(Kind.Batter,true);model.Press(Spot.Pan);model.held=null;model.Tick(20,false);artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId=="TUT-FIRE-A","first actual business fire directs player to extinguisher");
   model.held=model.At(Spot.ExtinguisherShelf);model.slots[Spot.ExtinguisherShelf]=null;artistTutorial.Sync();FridgeRequire(artistTutorial.CurrentId=="TUT-FIRE-B","holding extinguisher changes retained guide to actual burning pan");
   model.Work(Spot.Pan,2.1f);model.held=null;artistTutorial.Sync();FridgeRequire(artistTutorial.CurrentId!="TUT-FIRE-B"&&!model.FireAt(Spot.Pan),"actual extinction completes guide");
   model.held=new Item(Kind.Batter,true);model.Press(Spot.Pan2);model.held=null;model.Tick(20,false);artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId!="TUT-FIRE-A"&&artistTutorial.CurrentId!="TUT-BURNT","later real hazards do not repeat first-time dialogue");model.held=new Item(Kind.Extinguisher);model.Work(Spot.Pan2,2.1f);model.held=null;
   var recipe=Orders.All[0].cakes[0];var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);var plate=new Item(Kind.Plate);plate.cakes.Add(cake);model.held=plate;artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId=="TUT-07","first actual folded plate receives retained delivery guidance");
   FridgeRequire(model.Press(Spot.Delivery),"first actual customer accepts complete plate");artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId=="TUT-08"&&model.PendingPayments.Count==1,"first unpaid customer money triggers retained collection and congratulations line");
   model.held=null;FridgeRequire(model.Press(Spot.Delivery),"actual F collects first customer money");artistTutorial.Sync();FridgeRequire(artistTutorial.CurrentId=="TUT-09","after actual collection mailbox hint is shown");
   tablet.OpenApp(TabletApp.Reviews);reviewsUi.Sync();yield return null;tablet.Close();reviewsUi.Sync();artistTutorial.Sync();
   FridgeRequire(model.reviews.WaitingReplyCount==1&&artistTutorial.CurrentId!="TUT-09","actual first review display completes hint without marking review replied");
   FridgeRequire(model.AdvanceCustomerAfterServing(),"actual customer departure releases first order without waiting for mailbox reply");model.WaitingForCustomer=false;artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId=="TXT-SUP-07","actual supply receipt gets its retained confirmation before freezer handoff");yield return ReadTutorial("TXT-SUP-07");artistTutorial.Sync();
   FridgeRequire(artistTutorial.CurrentId=="TUT-FREEZER","second order retains first freezer visit guidance when not yet visited in that order: "+artistTutorial.CurrentId);
   File.WriteAllText(Path.Combine(EvidenceDirectory,"冰箱与教程修复检查.txt"),"PASS "+fridgeFixChecks+" focused actual reticle/F, source/stock and restored tutorial checks.");
  }
 }
}
