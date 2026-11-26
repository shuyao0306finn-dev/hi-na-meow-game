using System;
using System.Collections;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
 IEnumerator CheckCartonArt(){
 yield return new WaitForSecondsRealtime(.6f);openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="箱子核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("箱子核对","小店",out _);firstDay.ObserveMovement(.6f,20);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 TutorialSkipConfirmed();TryOpenDoor();
 model.commerce.TryUnlock(Ingredient.Floss,out _);model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Floss,1)},out _);RefreshVisuals(true);
 var prop=world.viewRoot.GetComponentsInChildren<MeshFilter>().First(m=>m.sharedMesh==Resources.Load<GameObject>("Art/SupplyCarton").GetComponent<MeshFilter>().sharedMesh);
 var bounds=prop.GetComponent<Renderer>().bounds;TutorialRequire(Mathf.Abs(Mathf.Max(bounds.size.x,bounds.size.z)-.46f)<.001f,"detailed carton keeps original world footprint");
 FocusArt(Spot.SupplyWindow);artistTutorial.Sync();yield return CaptureOpening("02_纸箱正面标签与封箱细节.png");
 }
 IEnumerator CheckCartonGuidance(){
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-carton-art-only")>=0){yield return CheckCartonArt();yield break;}
 yield return new WaitForSecondsRealtime(.6f);openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="引导核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("引导核对","小店",out _);firstDay.ObserveMovement(.6f,20);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 typeof(ArtistTutorialBridge).GetField("introPracticeRead",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-01A","pre-open practical lesson stays available");TutorialSkipConfirmed();TryOpenDoor();TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);
 foreach(int order in new[]{0,1,2}){
  model.book.index=order;model.held=null;artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"no repeated cooking or supply lesson on business order "+order);
 }
 model.book.index=1;foreach(var food in new[]{Ingredient.Ham,Ingredient.Floss,Ingredient.Strawberry,Ingredient.Cream,Ingredient.Chocolate})model.commerce.TryUnlock(food,out _);
 TutorialRequire(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Strawberry,1),new CartLine(SupplySku.Floss,1)},out _),"manual order still creates normal delivery box without tutorial mutation");
 RefreshVisuals(true);artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"pending delivery no longer opens post-opening receipt tutorial");
 var box=world.viewRoot.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m=>m.sharedMesh==Resources.Load<GameObject>("Art/SupplyCarton").GetComponent<MeshFilter>().sharedMesh);
 TutorialRequire(box && box.sharedMesh.vertexCount>200 && box.GetComponent<MeshRenderer>().sharedMaterials.Length>=4,"delivery box includes modeled flap tape label and printed details");
 FocusArt(Spot.SupplyWindow);yield return CaptureOpening("01_细节补货箱_无营业教学.png");
 TutorialRequire(model.Press(Spot.SupplyWindow),"detailed delivery box keeps the actual F receiving transaction");RefreshVisuals(true);artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"receiving supplies does not reopen tutorial");
 model.moneyOnTable=100;artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"payment does not trigger removed dialogue");model.moneyOnTable=0;
 model.held=new Item(Kind.Strawberry);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-COLD-02A","strawberry magical-fridge introduction is preserved");yield return ReadTutorial("TUT-COLD-02A");artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-COLD-02B","magic guide instructs inserting whole strawberry");
 model.Press(Spot.StrawberryShelf);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-COLD-02C","actual fridge insertion shows only magic processing guide");
 model.Work(Spot.StrawberryShelf,2.1f);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-COLD-02D","finished jam retains empty-bowl collection instruction");
 model.Press(Spot.BowlShelf);model.Press(Spot.StrawberryShelf);artistTutorial.Sync();TutorialRequire(artistTutorial.CurrentId=="TUT-COLD-02E","original bowl receives jam with preserved magic-specific guidance");
 var plate=new Item(Kind.Plate);plate.cakes.Add(new Item(Kind.OpenCake));model.TryTapFilling(plate);artistTutorial.Sync();TutorialRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"finishing magic food does not fall through into flour or folding tutorial");
 }
 }
}
