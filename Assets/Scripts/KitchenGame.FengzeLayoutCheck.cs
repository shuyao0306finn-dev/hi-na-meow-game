using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MeowKitchen
{
 public partial class KitchenGame
 {
  IEnumerator CheckFengzeLayout()
  {
   yield return StartFeedbackFixture("新场景核对");automated=false;
   var results=new List<string>();
   Action<bool,string> check=(ok,label)=>{KitchenChecks.Require(ok,label);results.Add("PASS "+label);Debug.Log("FENGZE_SCENE_CHECK "+label);};
   check(GameObject.Find("Buildings")&&GameObject.Find("Road and Ground"),"artist exterior buildings and roads included");
   check(Camera.allCameras.Count(c=>c.enabled&&c.gameObject.activeInHierarchy)==1&&Camera.main==world.cameraView,"only the gameplay camera renders and owns MainCamera");
   check(FindObjectsOfType<AudioListener>().Count(l=>l.enabled)==1,"only one active audio listener");
   foreach(var spot in Enum.GetValues(typeof(Spot)).Cast<Spot>())
   {
    var station=world.stations[spot];var bind=station.binding;
    check(bind&&bind.placement&&bind.approach&&bind.GetComponent<BoxCollider>().isTrigger&&bind.transform.IsChildOf(world.kitchenArtRoot),"bound authored station "+spot);
   }
   foreach(var spot in new[]{Spot.StrawberryShelf,Spot.HamShelf,Spot.Board,Spot.Water,Spot.DishSink,Spot.Pan,Spot.Pan2,Spot.Stove,Spot.Stove2})
   {
    var station=world.stations[spot];Teleport(station.ApproachPosition);Physics.SyncTransforms();
    AimWithPlayerCamera(station.AimPosition);FindFocus();
    check(StationInteraction==station,"camera aim reaches moved station "+spot+" actual="+focus?.spot);
   }
   var entry=GetComponent<ShopEntranceBinding>();
   check(entry&&entry.leftDoor&&entry.rightDoor&&world.door.name=="实际店门 · F 开店","actual doors remain bound");
   var obstructions=new HashSet<string>();Physics.SyncTransforms();
   for(int i=1;i<entry.customerRoute.Length;i++)for(float t=0;t<=1;t+=.04f)
   {
    var point=Vector3.Lerp(entry.customerRoute[i-1],entry.customerRoute[i],t);
    foreach(var hit in Physics.OverlapCapsule(point+Vector3.up*.55f,point+Vector3.up*1.1f,.45f,~(1<<2),QueryTriggerInteraction.Ignore))
     if(hit.bounds.max.y>point.y+.1f)obstructions.Add(hit.name);
   }
   check(obstructions.Count==0,"customer route clears new scene collision: "+string.Join(",",obstructions));
   Teleport(world.SpawnPosition);BeginCustomerArrival();
   check(model.WaitingForCustomer&&model.waitingTime==0,"customer starts at bound entrance without early order timer");
   for(int i=0;i<250&&!customerArrival.Arrived;i++)TickCustomerArrival(.1f);
   check(customerArrival.Arrived&&!model.WaitingForCustomer,"customer reaches bound ordering counter in new layout");
   Teleport(world.SpawnPosition);AimWithPlayerCamera(world.stations[Spot.Board].AimPosition);yield return null;
   yield return CaptureBakingTimers("01_新布局厨房.png");
   world.cameraView.transform.SetPositionAndRotation(new Vector3(4,5,10),Quaternion.Euler(20,180,0));
   yield return CaptureBakingTimers("02_新街道外景.png");
   File.WriteAllLines(Path.Combine(EvidenceDirectory,"新场景接入检查.txt"),results);
  }
 }
}
