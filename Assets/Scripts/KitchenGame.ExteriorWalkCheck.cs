using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MeowKitchen
{
 public partial class KitchenGame
 {
  IEnumerator CheckExteriorWalking()
  {
   Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.5f);ShopFeedbackFixture();
   int balanceBeforeWalking=model.balance;
   var area=FindObjectOfType<OutdoorWalkArea>();
   world.door.SetOpened(true);yaw=0;processingLocked=false;
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"-exterior-obstacles-only")<0){
   VCheck(area&&area.footprint.yMax<16.5f&&area.Contains(new Vector3(3.5f,0,15.4f))&&!area.Contains(new Vector3(3.5f,0,28.5f)),"latest smaller screenshot includes the opposite sidewalk and excludes the park");
   VCheck(area.perimeter.Length==4&&area.perimeter.All(c=>c&&c.enabled&&!c.isTrigger&&c.bounds.size.y>=7),"four solid high perimeter walls enclose the approved area");
   VCheck(area.groundSurfaces.Length>20&&area.groundSurfaces.All(c=>c&&c.enabled&&!c.isTrigger),"street, sidewalk and tile seam support have physical walkable ground");
   Teleport(new Vector3(5.66f,.03f,2.8f));
   VCheck(world.TryArtFloor(new Vector3(5.66f,0,3.79f),out _),"flat entrance doormat counts as walkable threshold rather than an invisible wall");
   var walk=new[]{new Vector3(5.66f,0,5.45f),new Vector3(5.66f,0,8.65f),new Vector3(5.66f,0,12),new Vector3(3.5f,0,13.5f),new Vector3(3.5f,0,15.4f)};
   foreach(var destination in walk){
    for(int i=0;i<400;i++){var direction=destination-world.cat.position;direction.y=0;if(direction.magnitude<.12f)break;DrivePlayer(direction.normalized,false,false,.025f);Physics.SyncTransforms();}
    var distance=destination-world.cat.position;distance.y=0;
    if(distance.magnitude>.18f){var p=world.cat.position;foreach(var hit in Physics.CapsuleCastAll(p+Vector3.up*.35f,p+Vector3.up*1.25f,.28f,distance.normalized,1,~(1<<2),QueryTriggerInteraction.Ignore))Debug.Log("EXTERIOR_BLOCKER "+hit.collider.name+" parent="+hit.collider.transform.parent?.name+" bounds="+hit.collider.bounds);foreach(var hit in Physics.RaycastAll(p+distance.normalized*.08f+Vector3.up*.55f,Vector3.down,1.5f,~(1<<2),QueryTriggerInteraction.Ignore))Debug.Log("EXTERIOR_GROUND "+hit.collider.name+" y="+hit.point.y+" normal="+hit.normal);}
    VCheck(distance.magnitude<.18f,"real controller walks through entrance and street to "+destination+" actual="+world.cat.position);
    VCheck(world.cat.position.y>-.4f&&world.cat.position.y<.3f,"player remains on visible ground instead of falling at tile seams");
   }
   AimWithPlayerCamera(new Vector3(3.5f,0,11));yield return CaptureBakingTimers("01_走到对面人行道.png");
   VCheck(!world.TryArtFloor(new Vector3(3.5f,0,20),out _),"park ground remains forbidden despite its visible terrain meshes");
   }
   yaw=0;
   var car=GameObject.Find("Car_08 (6)").GetComponent<MeshCollider>();
   var pot=GameObject.Find("Pot_02 (6)").GetComponent<MeshCollider>();
   VCheck(car&&car.enabled&&!car.isTrigger&&pot&&pot.enabled&&!pot.isTrigger,"vehicle and flowerpot keep real solid mesh collision");
   foreach(var obstacle in new[]{car,pot}){
    var b=obstacle.bounds;var start=new Vector3(b.center.x,.02f,b.max.z+controller.radius+.8f);Teleport(start);
    for(int n=0;n<30;n++){DrivePlayer(Vector3.back,false,false,.025f);Physics.SyncTransforms();}
    float moved=start.z-world.cat.position.z;
    VCheck(moved>.1f&&world.cat.position.z>b.center.z+.1f,"actual movement approaches but cannot pass through "+obstacle.name+" actual="+world.cat.position);
   }
   var starts=new[]{new Vector3(-8.3f,0,11.3f),new Vector3(13.3f,0,11.3f),new Vector3(3.5f,0,15.75f)};
   var directions=new[]{Vector3.left,Vector3.right,Vector3.forward};
   for(int i=0;i<starts.Length;i++){
    Teleport(starts[i]);controller.Move(Vector3.down*.3f);Physics.SyncTransforms();controller.Move(directions[i]*2);Physics.SyncTransforms();
    VCheck(area.Contains(world.cat.position),"physical boundary blocks leaving at edge "+i+" actual="+world.cat.position);
   }
   Teleport(new Vector3(5.66f,0,8.65f));
   foreach(var destination in new[]{new Vector3(5.66f,0,5.45f),new Vector3(5.66f,0,2.8f)}){
    for(int i=0;i<400;i++){var direction=destination-world.cat.position;direction.y=0;if(direction.magnitude<.12f)break;DrivePlayer(direction.normalized,false,false,.025f);Physics.SyncTransforms();}
    var distance=destination-world.cat.position;distance.y=0;VCheck(distance.magnitude<.18f,"controller can return through the same actual shop door to "+destination);
   }
   VCheck(world.TryArtFloor(world.SpawnPosition,out _),"original indoor floor remains valid after the exterior-only addition");
   var path=GetComponent<ShopEntranceBinding>().customerRoute;var blockers=new System.Collections.Generic.HashSet<string>();
   for(int i=1;i<path.Length;i++)for(float t=0;t<=1;t+=.05f){var p=Vector3.Lerp(path[i-1],path[i],t);foreach(var hit in Physics.OverlapCapsule(p+Vector3.up*.55f,p+Vector3.up*1.1f,.44f,~(1<<2),QueryTriggerInteraction.Ignore))if(hit.bounds.max.y>p.y+.1f)blockers.Add(hit.name);}
   VCheck(blockers.Count==0,"new static collision and perimeter keep the existing customer approach clear: "+string.Join(",",blockers));
   VCheck(model.balance==balanceBeforeWalking&&model.book.index==0,"walking and boundaries do not advance orders or alter balance");
   File.WriteAllText(Path.Combine(EvidenceDirectory,"室外行走局部检查.txt"),"PASS "+visualFeedbackChecks+" focused exterior walking/collision assertions; park closed.");
  }
 }
}
