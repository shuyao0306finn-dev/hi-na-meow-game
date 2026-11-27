using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MeowKitchen
{
 public partial class KitchenGame
 {
  int earthChecks;
  void ECheck(bool ok,string label){KitchenChecks.Require(ok,label);earthChecks++;Debug.Log("EARTH_BOWL_CHECK "+label);}
  void EPress(Spot spot){ECheck(model.Press(spot),"F succeeds at "+spot+": "+model.message);artistTutorial.Sync();RefreshVisuals(true);}
  IEnumerator CheckEarthBowl()
  {
   Screen.SetResolution(1440,900,false);
   yield return new WaitForSecondsRealtime(.6f);
   openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.4f);
   fishOpening.Page.PlayerName.text="双碗核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   typeof(ArtistTutorialBridge).GetField("openingDone",flags).SetValue(artistTutorial,true);typeof(ArtistTutorialBridge).GetField("introPracticeRead",flags).SetValue(artistTutorial,true);
   firstDay.TryConfirmNames("双碗核对","小店",out _);model.shop.ownerName="双碗核对";model.shop.shopName="小店";
   SavePreOpenStage("Named");
   ECheck(businessSaves.TryRead(out var named,out _)&&named.phase=="Named","names checkpoint saved before any practice consumption");
   artistTutorial.Sync();
   ObserveFirstDayMovement(Vector3.zero,Vector3.right,90,10.1f);artistTutorial.Sync();
   var clay=model.At(Spot.BatterShelf);var white=model.At(Spot.BowlShelf);string clayId=clay.instanceId,whiteId=white.instanceId;
   ECheck(clay.bowlType==BowlType.Terracotta&&white.bowlType==BowlType.WhiteFilling&&clayId!=whiteId,"initial two bowls have distinct stable types and instance ids");
   ECheck(Vector3.Distance(world.stations[Spot.BatterShelf].Placement(),world.stations[Spot.BowlShelf].Placement())<.5f,"clay bowl starts beside the white bowl");
   ECheck(Resources.Load<GameObject>("Food/TerracottaBowl")&&world.placedVisuals.ContainsKey(Spot.BatterShelf),"delivered FBX renders through independent terracotta prefab");
   ECheck(artistTutorial.CurrentId=="TUT-01A"&&artistTutorial.Adapter.page.guideArrow.Target==world.placedVisuals[Spot.BatterShelf].transform,"tutorial points to actual clay bowl instead of white bowl; actual="+artistTutorial.CurrentId);
   Teleport(world.stations[Spot.BowlShelf].ApproachPosition);AimWithPlayerCamera((world.stations[Spot.BatterShelf].Placement()+world.stations[Spot.BowlShelf].Placement())*.5f);yield return new WaitForSecondsRealtime(.5f);
   yield return CaptureBakingTimers("01_陶土碗和白色配料碗.png");
   EPress(Spot.BowlShelf);int flour=model.flourStock;
   ECheck(!model.Press(Spot.Flour)&&model.flourStock==flour&&ReferenceEquals(model.held,white),"white bowl cannot take flour and remains intact");
   ECheck(!model.CanHold(Spot.Water),"white bowl cannot start flour-water processing");EPress(Spot.BowlShelf);
   EPress(Spot.BatterShelf);EPress(Spot.Flour);model.Work(Spot.Water,1f);
   ECheck(clay.kind==Kind.FlourBowl&&clay.progress>0,"water partial progress remains on original clay bowl");
   model.Work(Spot.Water,1.01f);ECheck(clay.kind==Kind.WetBowl&&model.flourStock==flour-1,"water completion changes only contents and flour deducted once");
   EPress(Spot.Mixing);EPress(Spot.ToolShelf);model.WorkMix(clay,1);ECheck(clay.progress>0&&clay.kind==Kind.WetBowl,"portable clay mixing preserves partial progress");
   model.WorkMix(clay,1.01f);EPress(Spot.ToolShelf);
   ECheck(clay.kind==Kind.Batter&&white.kind==Kind.SmallBowl&&artistTutorial.CurrentId=="TUT-04A","batter can remain while tutorial advances to potato preparation");
   EPress(Spot.PotatoShelf);EPress(Spot.Board);model.Work(Spot.Board,2.01f);artistTutorial.Sync();
   ECheck(artistTutorial.CurrentId=="TUT-04D","cut potato requests empty white bowl with clay batter retained");
   EPress(Spot.BowlShelf);EPress(Spot.Board);EPress(Spot.Stove);ECheck(white.kind==Kind.SmallBowl&&clay.kind==Kind.Batter,"raw strips leave original white bowl empty without touching batter");
   EPress(Spot.BowlShelf);model.Work(Spot.Stove,2.01f);EPress(Spot.BowlShelf);EPress(Spot.Stove);
   ECheck(white.kind==Kind.CookedPotato&&clay.kind==Kind.Batter,"cooked filling and batter coexist in their respective original bowls");
   EPress(Spot.BowlShelf);EPress(Spot.Mixing);EPress(Spot.Pan);
   ECheck(clay.kind==Kind.Bowl&&ReferenceEquals(model.held,clay)&&white.kind==Kind.CookedPotato,"instant pour empties clay bowl without transforming into white bowl");
   EPress(Spot.BatterShelf);model.Tick(10.01f,false);EPress(Spot.Pan);EPress(Spot.Spare);
   ECheck(model.StartWash(),"clean plate still requires real washing");model.Tick(2.01f,false);EPress(Spot.Spare);EPress(Spot.Filling);EPress(Spot.BowlShelf);EPress(Spot.Filling);
   ECheck(white.kind==Kind.SmallBowl&&model.At(Spot.Filling).cakes[0].Has(Ingredient.Potato),"filling transfers once and original white bowl becomes empty");
   ECheck(model.Fold(Spot.Filling),"practice cake folds on plate");TickFirstDay();artistTutorial.Sync();
   ECheck(firstDay.CanOpenDoor&&model.At(Spot.BatterShelf).instanceId==clayId&&model.At(Spot.BowlShelf).instanceId==whiteId,"practice cleanup retains both original permanent bowls");
   ECheck(businessSaves.TryRead(out var ready,out _)&&ready.phase=="ReadyToOpen"&&ready.flour==flour-1,"ready-to-open checkpoint saves exact practice consumption");
   var restored=KitchenModel.RestoreBusiness(ready,settings);
   ECheck(restored.At(Spot.BatterShelf).instanceId==clayId&&restored.At(Spot.BowlShelf).instanceId==whiteId,"checkpoint restores independent bowl identities without extra bowls");
   var namedModel=KitchenModel.RestoreBusiness(named,settings);ECheck(namedModel.flourStock==flour&&namedModel.At(Spot.BatterShelf).kind==Kind.Bowl,"interrupted practice restores whole named snapshot rather than half-used ingredients");
   ECheck(TryOpenDoor(),"ready-to-open phase still opens actual door");
   model.book.index=1;model.WaitingForCustomer=false;model.served=false;model.held=null;tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.2f);
   ECheck(artistTutorial.AppTeachingId=="TXT-SUP-03"&&artistTutorial.AppContinue.gameObject.activeInHierarchy,"new-items teaching continues inside actual page");
   ECheck(!newItemsUi.Page.content.Find("Section_Learned")&&!newItemsUi.Page.content.Find("Section_Locked")&&newItemsUi.Page.Cards[0].Definition.key=="T","original six-card grid stays fixed in both learned and gray states");
   yield return NewsCard("H");
   ECheck(model.commerce.Unlocked(Ingredient.Ham)&&!model.commerce.Unlocked(Ingredient.Cream),"one card click learns only its own ingredient");
   artistTutorial.ContinueApplicationTeaching();yield return null;tablet.Close();newItemsUi.Sync();artistTutorial.Sync();tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();
   ECheck(!SupplyGuideState.AllFiveUnlocked(model),"closing or reading dialogue cannot learn remaining cards");
   yield return CaptureBakingTimers("02_上新页内王大锤教学.png");int balance=model.balance;
   ClickCookingHud(artistTutorial.AppContinue);yield return new WaitForSecondsRealtime(.35f);newItemsUi.Sync();artistTutorial.Sync();
   ECheck(!SupplyGuideState.AllFiveUnlocked(model),"continuation does not automatically learn the other cards");
   foreach(string key in new[]{"X","J","C","R"})yield return NewsCard(key);
   ECheck(SupplyGuideState.AllFiveUnlocked(model)&&model.balance==balance&&model.ColdStockOf(Ingredient.Cream)==0,"individual card learning completes teaching without cash or stock grants");
   ECheck(newItemsUi.Page.Cards.Count==6&&newItemsUi.Page.Cards.All(c=>c.Revealed),"learning retains six original cards without duplicated sections");
   tablet.Back();tablet.OpenApp(TabletApp.Supply);orderingUi.Sync();artistTutorial.Sync();yield return new WaitForSecondsRealtime(.15f);
   var arrow=(UnityEngine.UI.Text)typeof(ArtistTutorialBridge).GetField("appArrow",flags).GetValue(artistTutorial);
   ECheck(artistTutorial.AppTeachingId=="TXT-SUP-04"&&arrow.gameObject.activeInHierarchy&&!orderingUi.Page.confirm.GetComponent<UnityEngine.UI.Button>().interactable,"ordering teaching points to visible missing ingredient before confirmation");
   ECheck(arrow.transform.GetSiblingIndex()==arrow.transform.parent.childCount-1,"in-app guide arrow renders above the ordering page rather than behind it");
   yield return CaptureBakingTimers("03_订货页内教学和缺料箭头.png");
   artistTutorial.ContinueApplicationTeaching();yield return null;artistTutorial.ContinueApplicationTeaching();yield return null;
   ECheck(model.balance==balance&&!model.commerce.BoxWaiting,"reading ordering dialogue never purchases or receives stock");
   foreach(var key in new[]{"HAM","FLOSS"})
   {
    var row=orderingUi.Page.Rows.First(r=>r.IngredientId==key);ClickCookingHud(row.plus.GetComponent<UnityEngine.UI.Button>());yield return new WaitForSecondsRealtime(.35f);artistTutorial.Sync();
    ECheck(orderingUi.Page.Cart.Quantity(key)==1,"actual missing ingredient plus works while in-app teaching is visible: "+key);
   }
   var confirmRect=(RectTransform)orderingUi.Page.confirm.transform;var confirmCorners=new Vector3[4];confirmRect.GetWorldCorners(confirmCorners);
   ECheck(arrow.gameObject.activeInHierarchy&&Vector3.Distance(arrow.transform.position,(confirmCorners[1]+confirmCorners[2])*.5f)<60,"after quantities are chosen arrow switches to actual confirm button");
   ClickCookingHud(orderingUi.Page.confirm.GetComponent<UnityEngine.UI.Button>());yield return new WaitForSecondsRealtime(.35f);artistTutorial.Sync();
   ECheck(model.commerce.BoxWaiting&&model.balance==balance-20&&model.ColdStockOf(Ingredient.Ham)==0,"real confirmation charges once and creates pending box without granting stock");
   tablet.Close();newItemsUi.Sync();artistTutorial.Sync();
   model.held=clay;model.magicFridge.phase=MagicFridgePhase.Done;
   ECheck(!model.Press(Spot.StrawberryShelf)&&model.magicFridge.phase==MagicFridgePhase.Done,"terracotta bowl cannot take jam");model.held=white;
   ECheck(model.Press(Spot.StrawberryShelf)&&ReferenceEquals(model.held,white),"jam enters the original white bowl without losing it");
   model.Press(Spot.Trash);model.held=clay;ECheck(!model.commerce.CanTakeCold(Ingredient.Cream,out _),"terracotta bowl cannot take cream from freezer");
   model.ClearPracticeItems();ECheck(model.At(Spot.BatterShelf).instanceId==clayId&&model.At(Spot.BowlShelf).instanceId==whiteId,"cleanup after ingredient handling restores both containers once");
   ApplyRestoredBusiness(restored,ready);artistTutorial.Sync();
   ECheck(firstDay.CanOpenDoor&&!model.DayOpen&&artistTutorial.CurrentId=="TXT-OPEN-08","continue from saved practice result restores ready-to-open without repeating practice");
   ApplyRestoredBusiness(namedModel,named);artistTutorial.Sync();
   ECheck(firstDay.Stage==PreOpenStage.Move&&model.flourStock==flour&&!model.DayOpen,"continue from named stage restores exploration and original stock rather than half-finished practice");
   File.WriteAllText(Path.Combine(EvidenceDirectory,"陶土双碗与新版教学检查.txt"),"PASS "+earthChecks+" focused checks. Other unchanged UI and long-line systems were not rerun.");
  }
 }
}
