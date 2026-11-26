using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MeowKitchen;
public static class FridgeBindingAudit
{
 public static void Repair(){
  const string path="Assets/Resources/Art/KitchenScene.prefab";
  var root=PrefabUtility.LoadPrefabContents(path);
  try{
   var all=root.GetComponentsInChildren<Transform>(true);
   var fridge=all.Single(t=>t.name=="fridge_B");var freezer=all.Single(t=>t.name=="Warehouse blue freezer");
   // Shift only the penetrated fridge towards the kitchen; keep the authored wall and freezer.
   var divider=all.Single(t=>t.name=="wall (7)").GetComponent<Renderer>().bounds;
   var body=fridge.GetComponent<Renderer>().bounds;
   float shift=Mathf.Max(0,divider.max.x+.045f-body.min.x);fridge.position+=Vector3.right*shift;
   var markers=root.GetComponentsInChildren<KitchenStationBinding>(true);
   FixMarker(markers.Single(s=>s.spot==Spot.StrawberryShelf),fridge,true,"神奇的冰箱");
   var alias=markers.Single(s=>s.spot==Spot.CreamShelf);FixMarker(alias,fridge,true,"神奇的冰箱");alias.GetComponent<BoxCollider>().enabled=false;
   FixMarker(markers.Single(s=>s.spot==Spot.HamShelf),freezer,false,"仓库冷冻柜");
   foreach(var appliance in new[]{fridge,freezer}){
    var solid=appliance.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>!c.isTrigger);
    if(!solid){var go=new GameObject("Gameplay · Solid");go.transform.SetParent(appliance,false);solid=go.AddComponent<BoxCollider>();}
    var mesh=appliance.GetComponent<MeshFilter>().sharedMesh.bounds;
    if(solid.transform!=appliance){solid.transform.localPosition=Vector3.zero;solid.transform.localRotation=Quaternion.identity;solid.transform.localScale=Vector3.one;}
    solid.center=mesh.center;solid.size=mesh.size;solid.enabled=true;
   }
   PrefabUtility.SaveAsPrefabAsset(root,path);
  }finally{PrefabUtility.UnloadPrefabContents(root);}
  AssetDatabase.SaveAssets();Run();Debug.Log("FRIDGE_BINDINGS_REPAIRED");
 }
 static void FixMarker(KitchenStationBinding marker,Transform appliance,bool kitchen,string title){
  marker.transform.SetParent(appliance,false);marker.transform.localRotation=Quaternion.identity;marker.transform.localScale=Vector3.one;var bounds=appliance.GetComponent<Renderer>().bounds;
  float sign=kitchen?1:-1;float front=kitchen?bounds.max.x:bounds.min.x;
  marker.title=title;marker.transform.position=new Vector3(front+sign*.018f,bounds.center.y,bounds.center.z);
  Vector3 worldSize=new Vector3(.09f,Mathf.Max(.3f,bounds.size.y-.04f),Mathf.Max(.3f,bounds.size.z-.06f));
  Bounds local=new Bounds(Vector3.zero,Vector3.zero);
  for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)local.Encapsulate(marker.transform.InverseTransformVector(Vector3.Scale(worldSize*.5f,new Vector3(x,y,z))));
  var hit=marker.GetComponent<BoxCollider>();hit.center=local.center;hit.size=local.size;hit.isTrigger=true;hit.enabled=true;
  marker.placement.position=marker.transform.position;
  marker.approach.position=new Vector3(front+sign*.72f,.04f,bounds.center.z);marker.outlineSize=new Vector2(bounds.size.x,bounds.size.z);
 }
 public static void Run(){
  EditorSceneManager.OpenScene("Assets/Scenes/FirstOrder.unity");
  var room=UnityEngine.Object.FindObjectsOfType<Transform>(true).FirstOrDefault(t=>t.name=="Artist kitchen scene");
  if(!room)throw new Exception("No authored kitchen");
  var lines=new System.Collections.Generic.List<string>();
  lines.Add("ROOM "+room.position+" scale="+room.lossyScale);
  foreach(var t in room.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="fridge_B"||t.name=="Warehouse blue freezer"||t.name.Contains("Gameplay ·")||t.name.Contains("wall")||t.name.Contains("Wall"))){
   if(t.name.Contains("Gameplay")&&t.GetComponent<KitchenStationBinding>()==null)continue;
   lines.Add("OBJECT "+t.name+" world="+t.position.ToString("F3")+" local="+t.localPosition.ToString("F3")+" scale="+t.lossyScale.ToString("F3"));
   foreach(var r in t.GetComponents<Renderer>())lines.Add("RENDER "+r.bounds);
  }
  foreach(var s in room.GetComponentsInChildren<KitchenStationBinding>(true).Where(s=>s.spot==Spot.StrawberryShelf||s.spot==Spot.CreamShelf||s.spot==Spot.HamShelf)){
   lines.Add("STATION "+s.spot+" path="+s.transform.parent.name+" pos="+s.transform.position.ToString("F3")+" approach="+s.approach.position.ToString("F3")+" placement="+s.placement.position.ToString("F3"));
   foreach(var c in s.transform.parent.GetComponentsInChildren<Collider>(true))lines.Add("COLLIDER "+c.name+" type="+c.GetType().Name+" trigger="+c.isTrigger+" bounds="+c.bounds);
  }
  Directory.CreateDirectory("D:/用户文件/Desktop/三教杯/work/fridge-feedback-20261124");
  File.WriteAllLines("D:/用户文件/Desktop/三教杯/work/fridge-feedback-20261124/binding-audit.txt",lines);
 }
}
