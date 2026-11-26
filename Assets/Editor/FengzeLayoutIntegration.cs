using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MeowKitchen;
public static class FengzeLayoutIntegration
{
 const string Evidence="D:/用户文件/Desktop/三教杯/work/fengze-scene-20261126";
 public static void Audit()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/FirstOrder.unity");
  var lines=new List<string>();
  foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
   lines.Add("ROOT "+root.name+" pos="+root.transform.position+" rot="+root.transform.eulerAngles);
  var kitchen=GameObject.Find("Artist kitchen scene");
  foreach(var t in kitchen.GetComponentsInChildren<Transform>(true))
  {
   if(t.GetComponent<KitchenStationBinding>()||t.name.Contains("Gameplay")||t.name.Contains("fridge")||t.name.Contains("door")||t.name.Contains("cuttingboard")||t.name.Contains("sink")||t.name.Contains("stove")||t.name.Contains("crate")||t.name.Contains("table"))
   {var r=t.GetComponent<Renderer>();lines.Add("KITCHEN "+t.name+" active="+t.gameObject.activeInHierarchy+" pos="+t.position+" local="+t.localPosition+" bounds="+(r?r.bounds.ToString():""));}
  }
  foreach(var marker in kitchen.GetComponentsInChildren<KitchenStationBinding>(true))
   lines.Add("STATION "+marker.spot+" parent="+marker.transform.parent.name+" at="+marker.transform.position+" place="+marker.placement.position+" approach="+marker.approach.position);
  foreach(var camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))lines.Add("CAMERA "+camera.name+" enabled="+camera.enabled+" active="+camera.gameObject.activeInHierarchy);
  File.WriteAllLines(Evidence+"/audit.txt",lines);
  Debug.Log("FENGZE_LAYOUT_AUDIT_PASS");
 }
 public static void Prepare()
 {
  EditorSceneManager.OpenScene("Assets/Scenes/FirstOrder.unity");
  var game=UnityEngine.Object.FindObjectOfType<KitchenGame>();
  var root=GameObject.Find("Artist kitchen scene");
  if(!game||!root)throw new InvalidOperationException("Gameplay and authored kitchen required");
  var stations=root.GetComponentsInChildren<KitchenStationBinding>(true);
  foreach(Spot spot in Enum.GetValues(typeof(Spot)))
  {
   var marker=stations.Single(s=>s.spot==spot);
   if(!marker.placement||!marker.approach||!marker.GetComponent<BoxCollider>().isTrigger)
    throw new InvalidOperationException("Missing binding "+spot);
  }
  // Artist cameras remain in the scene as editable viewpoints, but only the
  // gameplay camera may render or listen when this scene is played.
  foreach(var camera in UnityEngine.Object.FindObjectsOfType<Camera>(true)){camera.enabled=false;EditorUtility.SetDirty(camera);}
  foreach(var listener in UnityEngine.Object.FindObjectsOfType<AudioListener>(true)){listener.enabled=false;EditorUtility.SetDirty(listener);}
  var entry=game.GetComponent<ShopEntranceBinding>();
  if(!entry||!entry.leftDoor||!entry.rightDoor)throw new InvalidOperationException("Missing actual entrance doors");
  var left=entry.leftDoor.GetComponentInChildren<Renderer>().bounds;
  var right=entry.rightDoor.GetComponentInChildren<Renderer>().bounds;
  File.WriteAllText(Evidence+"/entrance.txt","left="+left+" right="+right+"\nroute="+string.Join(";",entry.customerRoute.Select(p=>p.ToString()).ToArray()));
  EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
  EditorSceneManager.SaveScene(game.gameObject.scene);
  Debug.Log("FENGZE_LAYOUT_PREPARED stations="+stations.Length);
 }
}
