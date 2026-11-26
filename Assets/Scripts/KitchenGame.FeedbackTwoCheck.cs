using System;
using System.Collections;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
 IEnumerator CheckKitchenStockUi(){
 yield return new WaitForSecondsRealtime(.6f);openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="冰柜核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("冰柜核对","小店",out _);typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);artistTutorial.Sync();
 TutorialRequire(OpenColdStorage(),"current freezer page opens in running kitchen");yield return new WaitForSecondsRealtime(.5f);
 var texts=coldStorageView.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t=>t.text).ToArray();
 TutorialRequire(texts.Any(t=>t.Contains("整段火腿、稀奶油、巧克力")) && !texts.Any(t=>t.Contains("整颗草莓")||t.Contains("火腿/草莓")),"freezer title and usage text match three actual ingredients");
 TutorialRequire(!cookingHud.Page.gameObject.activeInHierarchy && !artistTutorial.Adapter.page.gameObject.activeInHierarchy,"freezer title and controls are unobstructed by order HUD or dialogue");
 yield return CaptureOpening("07_冰柜三卡与文案无遮挡.png");
 }
 IEnumerator CheckKitchenFeedbackTwo(){
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-kitchen-stock-ui-only")>=0){yield return CheckKitchenStockUi();yield break;}
 yield return new WaitForSecondsRealtime(.6f);
 openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="厨房核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("厨房核对","小店",out _);firstDay.ObserveMovement(.6f,20);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 typeof(ArtistTutorialBridge).GetField("introPracticeRead",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 TutorialRequire(world.stations[Spot.BowlShelf].transform.parent.name=="kitchencounter_outercorner (4)" && world.stations[Spot.ToolShelf].transform.parent.name=="kitchentable_A_large (1)","bowl starts on orange counter and whisk on gray table");
 model.Press(Spot.BowlShelf);TutorialRequire(model.held?.sharedBowl==true,"moved bowl marker picks the actual unique bowl");model.Press(Spot.BowlShelf);
 model.Press(Spot.ToolShelf);TutorialRequire(model.held?.kind==Kind.Mixer,"moved whisk marker picks real manual whisk");model.Press(Spot.ToolShelf);
 RefreshVisuals(true);FocusArt(Spot.ToolShelf);artistTutorial.Sync();yield return CaptureOpening("01_初始碗与搅拌器位置.png");
 var potato=world.StockVisual(world.stations[Spot.PotatoShelf]);var berry=world.StockVisual(world.stations[KitchenModel.StrawberryStockSpot]);var floss=world.StockVisual(world.stations[Spot.FlossShelf]);
 TutorialRequire(potato.gameObject.activeInHierarchy && !berry.gameObject.activeSelf && !floss.gameObject.activeSelf,"initial baskets show potato only");
 var crates=world.kitchenArtRoot.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="crate"||t.name.StartsWith("crate (")).ToArray();var positions=crates.Select(t=>t.position).ToArray();
 foreach(var id in new[]{Ingredient.Ham,Ingredient.Floss,Ingredient.Strawberry,Ingredient.Chocolate,Ingredient.Cream})model.commerce.TryUnlock(id,out _);
 RefreshVisuals(true);TutorialRequire(!berry.gameObject.activeSelf&&!floss.gameObject.activeSelf,"unlocking alone does not create decorative stock or items");
 model.held=new Item(Kind.Batter,true);TutorialRequire(model.Press(Spot.Pan),"first actual batter loads pan");model.Press(Spot.BowlShelf);RefreshVisuals(true);FocusArt(Spot.Pan);artistTutorial.Sync();panCookingProgress.Refresh();
 TutorialRequire(artistTutorial.CurrentId!="TUT-BURNT"&&artistTutorial.CurrentId!="TUT-FIRE-A"&&artistTutorial.CurrentId!="TUT-03C","fresh batter does not trigger premature burnt/fire/timing dialogue");
 TutorialRequire(panCookingProgress.Visible(0)&&panCookingProgress.FillRatio(0)==0,"empty progress begins at zero for loaded pan");
 model.Tick(5,false);panCookingProgress.Refresh();TutorialRequire(Mathf.Abs(panCookingProgress.FillRatio(0)-.25f)<.001f,"bubble marker is five seconds of real pan time");
 model.Tick(5,false);panCookingProgress.Refresh();artistTutorial.Sync();TutorialRequire(Mathf.Abs(panCookingProgress.FillRatio(0)-.5f)<.001f&&model.PanPhase(Spot.Pan)==2&&artistTutorial.CurrentId!="TUT-BURNT","cooked node is ten seconds and is not treated as burnt");
 yield return CaptureOpening("02_饼锅分段进度_熟了.png");
 model.Tick(5,false);panCookingProgress.Refresh();artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-BURNT"&&Mathf.Abs(panCookingProgress.FillRatio(0)-.75f)<.001f,"first real fifteen-second burn emits one burnt warning");
 yield return ReadTutorial("TUT-BURNT");artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId!="TUT-BURNT","read burnt warning does not reopen for same pan");
 model.Tick(5,false);artistTutorial.Sync();panCookingProgress.Refresh();TutorialRequire(!panCookingProgress.Visible(0)&&artistTutorial.CurrentId=="TUT-FIRE-A","twenty-second fire removes full bar and begins first extinguisher guidance");
 yield return CaptureOpening("03_首次起火_灭火引导.png");
 model.held=null;model.Press(Spot.ExtinguisherShelf);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-FIRE-B","first fire points from actual extinguisher pickup to burning pan");
 model.Work(Spot.Pan,2.1f);artistTutorial.Sync();TutorialRequire(model.CakeInPan(Spot.Pan)==null&&artistTutorial.CurrentId!="TUT-FIRE-B","actual extinguishing ends first-fire guide");
 model.held=new Item(Kind.Batter,true);model.Press(Spot.Pan2);model.held=null;model.Tick(15,false);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId!="TUT-BURNT","later burnt pancake in other pan never repeats warning");
 model.Tick(5,false);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId!="TUT-FIRE-A"&&artistTutorial.CurrentId!="TUT-FIRE-B","later real fire does not repeat first-fire dialogue");
 model.held=new Item(Kind.Extinguisher);model.Work(Spot.Pan2,2.1f);model.held=null;
 // Actual F paths wire the new particles, including a bowl set on a free counter.
 model.held=new Item(Kind.FlourBowl,true);FocusArt(Spot.Water);blockHeldKey=false;ApplyInteraction(true,false,false,.4f);PresentWorkEffects();
 TutorialRequire(activeProcessingSpot==Spot.Water&&panWorkEffects.FoodCovered&&!panWorkEffects.FoodPlaying&&panWorkEffects.LiveFoodCount==0,"water runs exaggerated cutting smoke without radial food pieces");
 yield return CaptureOpening("04_接水烟雾.png");
 panWorkEffects.Present(world,null,false,false);model.held=new Item(Kind.Mixer);
 var wet=new Item(Kind.WetBowl,true);var loose=world.ItemVisual(wet,null,world.stations[Spot.Mixing].Placement()+Vector3.right*.32f).AddComponent<FloorTarget>();loose.item=wet;loose.onCountertop=true;floorItems.Add(loose);model.onFloor.Add(wet);floorFocus=loose;focus=null;blockHeldKey=false;
 ApplyInteraction(true,false,false,.4f);PresentWorkEffects();TutorialRequire(activeProcessingSpot==Spot.Mixing&&panWorkEffects.FoodPlaying&&panWorkEffects.FoodCovered&&Vector3.Distance(panWorkEffects.WorkOrigin,loose.transform.position)<.3f,"free-table mixing uses cutting particles anchored to actual bowl");
 yield return CaptureOpening("05_搅面糊粒子.png");
 panWorkEffects.Present(world,null,false,false);floorFocus=null;floorItems.Remove(loose);model.onFloor.Remove(wet);Destroy(loose.gameObject);model.held=null;
 var cartLines=new[]{new CartLine(SupplySku.Strawberry,1),new CartLine(SupplySku.Floss,1),new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Cream,1),new CartLine(SupplySku.Chocolate,1)};
 TutorialRequire(model.commerce.TrySubmitOrder(cartLines,out _),"five unlocked ingredients create one paid pending box");RefreshVisuals(true);
 TutorialRequire(!berry.gameObject.activeSelf&&!floss.gameObject.activeSelf&&model.commerce.StockOfIngredient(Ingredient.Strawberry)==0,"placing order does not bypass receiving or show stock early");
 TutorialSkipConfirmed();TryOpenDoor();model.book.index=1;model.WaitingForCustomer=false;artistTutorial.Sync();
 TutorialRequire(artistTutorial.CurrentId=="TXT-SUP-06","pending box explicitly directs player to receive stock");
 TutorialRequire(model.Press(Spot.SupplyWindow),"real F supply-window operation receives purchased box");RefreshVisuals(true);artistTutorial.Sync();
 TutorialRequire(berry.gameObject.activeSelf&&floss.gameObject.activeSelf&&artistTutorial.CurrentId=="TXT-SUP-07","receiving reveals berries/floss and acknowledges actual delivery");
 for(int i=0;i<crates.Length;i++)TutorialRequire(crates[i].position==positions[i],"crate stays in authored position "+i);
 TutorialRequire(model.Press(KitchenModel.StrawberryStockSpot)&&model.held.kind==Kind.Strawberry,"basket provides whole strawberry directly into empty hand");model.held=null;
 TutorialRequire(!IntroduceAndFridgeContract.IsCold(Ingredient.Strawberry)&&IntroduceAndFridgeContract.IsCold(Ingredient.Chocolate),"cold stock mapping is ham cream chocolate with berries in warehouse");
 TutorialRequire(TryTakeColdFromStorage(ColdSku.Chocolate,out _)&&model.held.kind==Kind.Chocolate,"freezer provides raw chocolate for cutting");TutorialRequire(TryPutBackColdFromStorage(out _),"untouched chocolate can return to freezer without duplication");
 TutorialRequire(TryTakeColdFromStorage(ColdSku.Ham,out _)&&model.held.kind==Kind.Ham,"freezer provides whole ham");TryPutBackColdFromStorage(out _);
 model.held=new Item(Kind.SmallBowl,true);var container=model.held;TutorialRequire(TryTakeColdFromStorage(ColdSku.Cream,out _)&&model.held==container&&container.kind==Kind.CreamBottle,"freezer fills original small bowl with raw cream");TryPutBackColdFromStorage(out _);model.held=null;
 OpenColdStorage();yield return new WaitForSecondsRealtime(.3f);var labels=coldStorageView.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t=>t.text).ToArray();
 TutorialRequire(labels.Contains("整段火腿")&&labels.Contains("稀奶油")&&labels.Contains("巧克力")&&!labels.Contains("整颗草莓"),"freezer UI contains exactly the new three food cards");
 yield return CaptureOpening("06_冰柜原料三卡.png");CloseColdStorage();
 }
 }
}
