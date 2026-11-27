using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MeowKitchen;

public static class ExteriorAreaIntegration
{
 const string Scene="Assets/Scenes/FirstOrder.unity";
 const string Evidence="D:/用户文件/Desktop/三教杯/work/playtest-feedback-20261126";
 public static void Audit()
 {
  EditorSceneManager.OpenScene(Scene);
  var rows=new List<string>();
  foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()){
   var renderers=root.GetComponentsInChildren<Renderer>(true);if(renderers.Length==0)continue;
   var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
   rows.Add("ROOT "+root.name+" bounds="+bounds);
   foreach(Transform child in root.transform){var rs=child.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);rows.Add("GROUP "+root.name+"/"+child.name+" bounds="+b);}
  }
  foreach(var r in UnityEngine.Object.FindObjectsOfType<Renderer>())rows.Add("MESH "+PathOf(r.transform)+" center="+r.bounds.center.ToString("F3")+" size="+r.bounds.size.ToString("F3")+" collider="+r.GetComponents<Collider>().Length);
  foreach(var c in UnityEngine.Object.FindObjectsOfType<Collider>())rows.Add("COLLIDER "+PathOf(c.transform)+" type="+c.GetType().Name+" trigger="+c.isTrigger+" bounds="+c.bounds);
  File.WriteAllLines(Evidence+"/exterior-audit.txt",rows);Debug.Log("EXTERIOR_AUDIT_COMPLETE");
 }
 static string PathOf(Transform t)=>t.parent?PathOf(t.parent)+"/"+t.name:t.name;
 public static void Prepare()
 {
  EditorSceneManager.OpenScene(Scene);
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
  var original=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
  var saved=original.Select(t=>(t.localPosition,t.localRotation,t.localScale)).ToArray();
  if(UnityEngine.Object.FindObjectOfType<OutdoorWalkArea>())throw new InvalidOperationException("Outdoor area already authored; do not duplicate collision.");
  var root=new GameObject("室外开放范围 · 店前街道（不含公园）");var area=root.AddComponent<OutdoorWalkArea>();
  area.footprint=new Rect(-9,4.25f,23,12.2f);
  var ground=new List<Collider>();var meshes=new List<string>();int physicalObjects=0,added=0;
  foreach(var renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>()){
   var b=renderer.bounds;if(!Touches(area.footprint,b,.3f)||b.min.y>2f)continue;
   var mesh=renderer.GetComponent<MeshFilter>();if(!mesh||!mesh.sharedMesh)continue;
   string path=PathOf(renderer.transform);
   if(path.StartsWith("Artist kitchen scene/")&&renderer.name.StartsWith("floor",StringComparison.OrdinalIgnoreCase))continue;
   bool streetGround=path.StartsWith("Road and Ground/")&&(renderer.name.StartsWith("Road_")||renderer.name.StartsWith("Tile_")||renderer.name.StartsWith("BG_"));
   bool manhole=renderer.name.StartsWith("Luke_")&&b.max.y<.2f;
   bool doormat=path.StartsWith("Artist kitchen scene/")&&renderer.name.StartsWith("carpet")&&b.max.y<.15f;
   bool flatGround=b.max.y<=.15f&&b.min.y>=-1f;
   bool physical=renderer.GetComponents<Collider>().Any(c=>c.enabled&&!c.isTrigger);
   if(!physical){
    // Mesh collision follows the actual asset, including rotated street furniture; no oversized footprint boxes.
    var hit=renderer.gameObject.AddComponent<MeshCollider>();hit.sharedMesh=mesh.sharedMesh;added++;
   }
   var colliders=renderer.GetComponents<Collider>().Where(c=>c.enabled&&!c.isTrigger).ToArray();
   if(streetGround||manhole||doormat||flatGround)ground.AddRange(colliders);
   else{physicalObjects++;meshes.Add(path);}
  }
  // A thin support under existing street art bridges tile seams without changing visible geometry.
  var floor=Box(root.transform,"室外行走支撑",new Vector3(area.footprint.center.x,-.27f,area.footprint.center.y),new Vector3(area.footprint.width,.3f,area.footprint.height));ground.Add(floor);
  float minX=area.footprint.xMin,maxX=area.footprint.xMax,minZ=-3.6f,maxZ=area.footprint.yMax;
  area.perimeter=new[]{
   Box(root.transform,"西侧边界",new Vector3(minX-.15f,3,(minZ+maxZ)*.5f),new Vector3(.3f,8,maxZ-minZ+.6f)),
   Box(root.transform,"东侧边界",new Vector3(maxX+.15f,3,(minZ+maxZ)*.5f),new Vector3(.3f,8,maxZ-minZ+.6f)),
   Box(root.transform,"店铺后侧边界",new Vector3((minX+maxX)*.5f,3,minZ-.15f),new Vector3(maxX-minX+.6f,8,.3f)),
   Box(root.transform,"公园入口前边界 · 不开放",new Vector3((minX+maxX)*.5f,3,maxZ+.15f),new Vector3(maxX-minX+.6f,8,.3f))};
  area.groundSurfaces=ground.Distinct().ToArray();
  for(int i=0;i<original.Length;i++)if(original[i].localPosition!=saved[i].localPosition||original[i].localRotation!=saved[i].localRotation||original[i].localScale!=saved[i].localScale)throw new InvalidOperationException("Original asset transform changed: "+PathOf(original[i]));
  EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  File.WriteAllLines(Evidence+"/exterior-prepared.txt",new[]{"Original saved transforms preserved: "+original.Length,"Ground collision surfaces: "+area.groundSurfaces.Length,"Solid object renderers checked: "+physicalObjects,"Missing mesh colliders added: "+added,"Exterior X [-9,14], Z [4.25,16.45]; park closed."}.Concat(meshes));
  Debug.Log("EXTERIOR_PREPARED originalTransforms="+original.Length+" objects="+physicalObjects+" added="+added);
 }
 static bool Touches(Rect rect,Bounds b,float padding)=>b.max.x>=rect.xMin-padding&&b.min.x<=rect.xMax+padding&&b.max.z>=rect.yMin-padding&&b.min.z<=rect.yMax+padding;
 static BoxCollider Box(Transform parent,string name,Vector3 center,Vector3 size){var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.position=center;var hit=go.AddComponent<BoxCollider>();hit.size=size;return hit;}
 public static void OpenForReview()
 {
  EditorSceneManager.OpenScene(Scene);
  EditorApplication.delayCall+=()=>{
   var area=UnityEngine.Object.FindObjectOfType<OutdoorWalkArea>();Selection.activeGameObject=area.gameObject;
   var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();view.LookAt(new Vector3(2.5f,0,7),Quaternion.Euler(90,180,0),19,true);view.Show();view.Focus();SceneView.RepaintAll();
  };
 }
 public static void UpdateThresholdSupport()
 {
  EditorSceneManager.OpenScene(Scene);var area=UnityEngine.Object.FindObjectOfType<OutdoorWalkArea>();
  var ground=area.groundSurfaces.ToList();
  foreach(var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>()){
   if(!Touches(area.footprint,r.bounds,.3f))continue;
   bool background=PathOf(r.transform).StartsWith("Road and Ground/")&&r.name.StartsWith("BG_");
   bool doormat=PathOf(r.transform).StartsWith("Artist kitchen scene/")&&r.name.StartsWith("carpet")&&r.bounds.max.y<.15f;
   bool flatGround=r.bounds.max.y<=.15f&&r.bounds.min.y>=-1f;
   if(background||doormat||flatGround)ground.AddRange(r.GetComponents<Collider>().Where(c=>c.enabled&&!c.isTrigger));
  }
  area.groundSurfaces=ground.Distinct().ToArray();area.entranceCorridor=new Rect(4.2f,3.1f,3,1.2f);
  EditorUtility.SetDirty(area);EditorSceneManager.MarkSceneDirty(area.gameObject.scene);EditorSceneManager.SaveScene(area.gameObject.scene);
  Debug.Log("EXTERIOR_THRESHOLD_SUPPORT_UPDATED "+area.groundSurfaces.Length);
 }
}
