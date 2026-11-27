using System;
using System.IO;
using System.Linq;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ShopFeedbackIntegration
{
 const string Scene="Assets/Scenes/FirstOrder.unity";
 public static void Prepare()
 {
  EditorSceneManager.OpenScene(Scene);
  var entry=UnityEngine.Object.FindObjectOfType<ShopEntranceBinding>();
  if(!entry||entry.customerRoute==null||entry.customerRoute.Length<4)throw new InvalidOperationException("Authored entrance route required.");
  if(entry.customerRoute.Length==4||entry.customerRoute.Length==6){
   var old=entry.customerRoute.Length==6?entry.customerRoute.Skip(2).ToArray():entry.customerRoute;var outward=(old[0]-old[1]).normalized;outward.y=0;outward.Normalize();
   var corner=old[0]+outward*3.2f;var alongStreet=Vector3.Cross(Vector3.up,outward);
   entry.customerRoute=new[]{corner+alongStreet*6f,corner}.Concat(old).ToArray();
   EditorUtility.SetDirty(entry);EditorSceneManager.MarkSceneDirty(entry.gameObject.scene);EditorSceneManager.SaveScene(entry.gameObject.scene);
  }
  Debug.Log("SHOP_CUSTOMER_ROUTE "+string.Join(";",entry.customerRoute.Select(p=>p.ToString("F2"))));
  foreach(var r in UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r=>r.name.StartsWith("Pot_02")))Debug.Log("SHOP_EXTERIOR_POT "+r.name+" "+r.bounds);
 }
 public static void OpenForRangeReview()
 {
  EditorSceneManager.OpenScene(Scene);
  EditorApplication.delayCall+=()=>{
   var entry=UnityEngine.Object.FindObjectOfType<ShopEntranceBinding>();
   Selection.activeGameObject=entry.gameObject;
   var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();
   view.LookAt(entry.customerRoute[2],Quaternion.Euler(52,205,0),12,false);view.Show();view.Focus();SceneView.RepaintAll();
  };
 }
}

[CustomEditor(typeof(ShopEntranceBinding))]
public class ShopEntranceBindingEditor:Editor
{
 void OnSceneGUI()
 {
  var binding=(ShopEntranceBinding)target;if(binding.customerRoute==null)return;
  for(int i=0;i<binding.customerRoute.Length;i++){
   Handles.Label(binding.customerRoute[i]+Vector3.up*.4f,i==0?"顾客出现 / 走远后隐藏":i==1?"街边转弯":i==2?"门外":i==binding.customerRoute.Length-1?"点单台":"进店路径 "+i);
   EditorGUI.BeginChangeCheck();var point=Handles.PositionHandle(binding.customerRoute[i],Quaternion.identity);
   if(EditorGUI.EndChangeCheck()){Undo.RecordObject(binding,"调整顾客行走路径");binding.customerRoute[i]=point;EditorUtility.SetDirty(binding);}
  }
 }
}
