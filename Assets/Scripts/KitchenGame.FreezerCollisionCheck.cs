using System;
using System.Collections;
using System.Linq;
using NiniUI.Freezer;
using UnityEngine;
using UnityEngine.EventSystems;
namespace MeowKitchen {
 public partial class KitchenGame {
 IEnumerator CheckFreezerLayout(){
 yield return new WaitForSecondsRealtime(.6f);openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="背景核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("背景核对","小店",out _);typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);artistTutorial.Sync();
 foreach(var ingredient in new[]{Ingredient.Ham,Ingredient.Cream,Ingredient.Chocolate})model.commerce.TryUnlock(ingredient,out _);
 OpenColdStorage();
 var page=coldStorageView.Page;var card=(RectTransform)page.FindCard("ING-HAM").transform;var native=card.sizeDelta;var back=(RectTransform)page.transform.Find("Background");var corners=new Vector3[4];
 foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1440,900),new Vector2Int(1600,720)}){
 Screen.SetResolution(size.x,size.y,false);yield return new WaitForSecondsRealtime(.5f);Canvas.ForceUpdateCanvases();back.GetWorldCorners(corners);
 var low=RectTransformUtility.WorldToScreenPoint(null,corners[0]);var high=RectTransformUtility.WorldToScreenPoint(null,corners[2]);
 TutorialRequire(low.x<=0 && low.y<=0 && high.x>=Screen.width && high.y>=Screen.height,"gradient fully covers viewport "+Screen.width+"x"+Screen.height);
 TutorialRequire(card.sizeDelta==native,"freezer cards retain artist layout while only gradient expands");
 yield return CaptureOpening("冰柜全屏渐变_"+Screen.width+"x"+Screen.height+".png");}
 }
 IEnumerator CheckFreezerCollision(){
 if(Array.IndexOf(Environment.GetCommandLineArgs(),"-freezer-layout-only")>=0){yield return CheckFreezerLayout();yield break;}
 yield return new WaitForSecondsRealtime(.6f);openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="接入核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("接入核对","小店",out _);firstDay.ObserveMovement(.6f,20);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 typeof(ArtistTutorialBridge).GetField("introPracticeRead",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 TutorialSkipConfirmed();
 var route=GetComponent<ShopEntranceBinding>().customerRoute;
 Teleport(Vector3.Lerp(route[0],route[1],.5f)+Vector3.up*.04f);TutorialRequire(TryOpenDoor(),"actual store opening starts customer collision check");
 TutorialRequire(customerArrival.Body && !customerArrival.Body.isTrigger && customerArrival.Body.enabled,"customer has one real body collider with no interaction-ray obstruction");
 TickCustomerArrival(.4f);Vector3 blocked=customerArrival.Actor.position;TickCustomerArrival(.6f);
 TutorialRequire(Vector3.Distance(blocked,customerArrival.Actor.position)<.001f && model.WaitingForCustomer,"customer stops before player rather than walking through or starting order");
 Teleport(world.SpawnPosition);TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);
 TutorialRequire(customerArrival.Arrived && !model.WaitingForCustomer,"customer resumes and starts order only after player clears route");
 Vector3 customer=customerArrival.Actor.position;Teleport(customer+Vector3.forward*1.2f+Vector3.up*.04f);Physics.SyncTransforms();
 controller.Move(Vector3.back*2.8f);Physics.SyncTransforms();
 TutorialRequire(FlatDistance(world.cat.position,customer)>.69f && world.cat.position.z>customer.z,"player CharacterController cannot pass through stationary customer");
 AimWithPlayerCamera(customer+Vector3.up*.7f);yield return CaptureOpening("01_玩家与顾客身体碰撞.png");
 Teleport(world.SpawnPosition);
 var page=coldStorageView.Page;TutorialRequire(page && !page.GetComponent<NiniUI.Freezer.FreezerPreviewHost>() && !page.handleEscapeInternally,"native freezer page installs without preview host or duplicate Esc handler");
 TutorialRequire(OpenColdStorage() && ColdStorageOpen && Paused,"artist freezer opens through actual scene gate and pauses play");yield return new WaitForSecondsRealtime(.3f);
 TutorialRequire(page.Cards.Count==0 && page.lockedCard.gameObject.activeInHierarchy,"locked recipes do not create usable freezer cards");
 CloseColdStorage();foreach(var ingredient in new[]{Ingredient.Ham,Ingredient.Cream,Ingredient.Chocolate})model.commerce.TryUnlock(ingredient,out _);
 OpenColdStorage();yield return new WaitForSecondsRealtime(.3f);
 TutorialRequire(page.Cards.Count==3 && page.FindCard("ING-STRAWBERRY")==null && !page.FindCard("ING-HAM").takeButton.interactable,"three actual unlocked cards appear without strawberry or zero-stock withdrawal");
 var hover=page.titleHover;var baseline=hover.transform.localScale;hover.OnPointerEnter(null);yield return new WaitForSecondsRealtime(.3f);TutorialRequire(hover.transform.localScale.x>baseline.x*1.04f,"artist title hover remains live in paused game");hover.OnPointerExit(null);yield return new WaitForSecondsRealtime(.3f);
 yield return CaptureOpening("02_妮妮冰柜界面_三种原料.png");CloseColdStorage();
 model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Cream,1),new CartLine(SupplySku.Chocolate,1)},out _);model.Press(Spot.SupplyWindow);int money=model.balance;
 OpenColdStorage();yield return new WaitForSecondsRealtime(.15f);page.RevealItem("ING-HAM");yield return new WaitForSecondsRealtime(.1f);
 var ham=page.FindCard("ING-HAM");ClickCookingHud(ham.takeButton);var request=page.Pending;ham.takeButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.4f);
 TutorialRequire(!ColdStorageOpen && model.held?.kind==Kind.Ham && model.ColdStockOf(Ingredient.Ham)==1 && model.balance==money,"actual take click after bounce performs one withdrawal and closes native page");
 page.onRequest.Invoke(request);TutorialRequire(model.ColdStockOf(Ingredient.Ham)==1,"late duplicate UI callback never withdraws twice");
 OpenColdStorage();yield return new WaitForSecondsRealtime(.1f);ham=page.FindCard("ING-HAM");string batch=page.State.hand.batchId;TutorialRequire(batch.Length>0,"raw hand snapshot carries a stable batch identity");
 ClickCookingHud(ham.putButton);yield return new WaitForSecondsRealtime(.4f);
 TutorialRequire(ColdStorageOpen && model.held==null && model.ColdStockOf(Ingredient.Ham)==2 && page.feedback.text.Length>0,"successful put returns one original raw portion and keeps native page open");
 // Change hand during the button bounce. Revision mismatch must reject the stale take.
 ham.takeButton.onClick.Invoke();model.held=model.At(Spot.ToolShelf);model.slots[Spot.ToolShelf]=null;yield return new WaitForSecondsRealtime(.35f);
 TutorialRequire(ColdStorageOpen && model.held.kind==Kind.Mixer && model.ColdStockOf(Ingredient.Ham)==2 && page.feedback.text.Length>0,"stale expected revision fails without changing current hand or stock");
 model.slots[Spot.ToolShelf]=model.held;model.held=null;CloseColdStorage();
 // Real cream transactions preserve the same existing white bowl.
 model.Press(Spot.BowlShelf);var originalBowl=model.held;OpenColdStorage();yield return new WaitForSecondsRealtime(.1f);page.RevealItem("ING-CREAM");yield return new WaitForSecondsRealtime(.1f);
 ClickCookingHud(page.FindCard("ING-CREAM").takeButton);yield return new WaitForSecondsRealtime(.4f);
 TutorialRequire(model.held==originalBowl && model.held.kind==Kind.CreamBottle && model.ColdStockOf(Ingredient.Cream)==1,"native cream take fills existing bowl without spawning another");
 OpenColdStorage();yield return new WaitForSecondsRealtime(.1f);page.RevealItem("ING-CREAM");yield return new WaitForSecondsRealtime(.1f);
 ClickCookingHud(page.FindCard("ING-CREAM").putButton);yield return new WaitForSecondsRealtime(.4f);
 TutorialRequire(model.held==originalBowl && model.held.kind==Kind.SmallBowl && model.ColdStockOf(Ingredient.Cream)==2 && ColdStorageOpen,"cream return leaves same empty bowl and restores one unit");
 CloseColdStorage();model.Press(Spot.BowlShelf);
 OpenColdStorage();yield return new WaitForSecondsRealtime(.1f);page.RevealItem("ING-CHOCO");yield return new WaitForSecondsRealtime(.1f);ClickCookingHud(page.FindCard("ING-CHOCO").takeButton);yield return new WaitForSecondsRealtime(.4f);
 TutorialRequire(model.held?.kind==Kind.Chocolate && !model.held.sharedBowl && !ColdStorageOpen,"native chocolate card now uses empty hands and returns whole chocolate");
 model.Press(Spot.Board);RefreshVisuals(true);var rawVisual=world.placedVisuals[Spot.Board];TutorialRequire(rawVisual.GetComponentsInChildren<Transform>().Any(t=>t.name=="RawChocolate"),"whole chocolate uses newly modeled segmented bar rather than ready pieces");
 FocusArt(Spot.Board);artistTutorial.Sync();yield return CaptureOpening("03_整块巧克力_放上菜板.png");
 model.Work(Spot.Board,1);TutorialRequire(model.At(Spot.Board).kind==Kind.Chocolate,"chocolate remains raw until chopping completes");model.Work(Spot.Board,1.1f);
 TutorialRequire(model.At(Spot.Board).kind==Kind.ChoppedChocolate,"two seconds chopping changes raw chocolate to existing chopped kind");
 RefreshVisuals(true);TutorialRequire(world.placedVisuals[Spot.Board].GetComponentsInChildren<Transform>().Any(t=>t.name=="ChocolatePieces"),"chopping swaps to existing artist chocolate-pieces asset");yield return CaptureOpening("04_切完换原有巧克力碎.png");
 model.Press(Spot.BowlShelf);model.Press(Spot.Board);TutorialRequire(model.held==originalBowl && model.held.kind==Kind.ChoppedChocolate && model.At(Spot.Board)==null,"existing bowl collects finished chocolate pieces from board");
 OpenColdStorage();yield return new WaitForSecondsRealtime(.15f);page.RevealItem("ING-CHOCO");yield return new WaitForSecondsRealtime(.1f);
 TutorialRequire(!page.FindCard("ING-CHOCO").putButton.interactable && !model.commerce.CanPutBackCold(model.held,out _),"processed chocolate cannot be returned as free raw stock");
 yield return CaptureOpening("05_原生冰柜_加工后禁止放回.png");CloseColdStorage();
 }
 }
}
