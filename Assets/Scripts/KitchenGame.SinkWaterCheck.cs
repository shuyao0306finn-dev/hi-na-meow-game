using System;
using System.Collections;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
 IEnumerator CheckSinkWaterFeedback(){
 yield return new WaitForSecondsRealtime(.6f);openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
 fishOpening.Page.PlayerName.text="水槽核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
 firstDay.TryConfirmNames("水槽核对","小店",out _);firstDay.ObserveMovement(.6f,20);
 typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
 typeof(ArtistTutorialBridge).GetField("introPracticeRead",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);artistTutorial.Sync();automated=true;
 var station=world.stations[Spot.DishSink];var fixture=station.binding.transform.parent.GetComponent<MeshRenderer>().bounds;var trigger=station.GetComponent<BoxCollider>().bounds;
 TutorialRequire(trigger.min.x<=fixture.min.x && trigger.max.x>=fixture.max.x && trigger.min.z<=fixture.min.z && trigger.max.z>=fixture.max.z,"washing trigger covers full sink and draining-board footprint");
 for(int side=-1;side<=1;side+=2){
  Vector3 target=new Vector3(fixture.center.x+fixture.size.x*.28f*side,station.binding.transform.parent.Find("Pan basin floor").position.y+.055f,fixture.center.z);
  Teleport(station.ApproachPosition);AimWithPlayerCamera(target);Physics.SyncTransforms();FindFocus();
  TutorialRequire(focus==station && StationInteraction==station,"reticle selects dish sink from visible half "+side);
  model.held=null;blockHeldKey=false;ApplyInteraction(true,true,false,0);TutorialRequire(model.wash.Running,"F starts washing from visible half "+side);
  model.Tick(2.1f,false);TutorialRequire(model.held?.kind==Kind.Plate,"both visible sink regions finish the real washing action "+side);
 }
 model.held=null;RefreshVisuals(true);yield return CaptureOpening("01_水槽和沥水板均可交互.png");
 model.Press(Spot.BowlShelf);var original=model.held;model.Press(Spot.Flour);RefreshVisuals(true);FocusArt(Spot.Water);blockHeldKey=false;
 ApplyInteraction(true,false,false,.4f);PresentWorkEffects();RefreshVisuals(true);
 TutorialRequire(model.held==original && model.held.kind==Kind.FlourBowl && !world.heldAnchor.gameObject.activeSelf,"receiving water hides held bowl visual but retains same physical item");
 TutorialRequire(panWorkEffects.WorkCoverWidth>1.6f && panWorkEffects.FoodCovered && panWorkEffects.LiveFoodCount==0,"water smoke is enlarged without radial fragments");
 yield return CaptureOpening("02_接水中大烟雾_碗暂时隐藏.png");
 ApplyInteraction(false,false,false,0);PresentWorkEffects();
 TutorialRequire(world.heldAnchor.gameObject.activeSelf && original.progress>.39f,"release restores bowl immediately without losing water progress");
 blockHeldKey=false;ApplyInteraction(true,false,false,.4f);PresentWorkEffects();TutorialRequire(!world.heldAnchor.gameObject.activeSelf,"resumed water interaction hides same bowl again");
 menuOpen=true;UpdateWaterBowlVisibility();TutorialRequire(world.heldAnchor.gameObject.activeSelf,"opening pause menu cannot leave held bowl hidden");menuOpen=false;
 ApplyInteraction(true,false,false,1.3f);PresentWorkEffects();RefreshVisuals(true);
 TutorialRequire(model.held==original && model.held.kind==Kind.WetBowl && world.heldAnchor.gameObject.activeSelf && !processingLocked,"finishing two-second water action restores original water-filled bowl immediately");
 yield return CaptureOpening("03_接水完成_原碗恢复.png");
 }
 }
}
