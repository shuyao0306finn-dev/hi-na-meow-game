using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MeowKitchen;
public static class EarthBowlIntegration
{
 public static void Prepare()
 {
  const string fbx="Assets/Resources/Art/earth_bowl.fbx";
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
  if(!model)throw new InvalidOperationException("earth_bowl.fbx not imported");
  var root=new GameObject("TerracottaBowl");var art=UnityEngine.Object.Instantiate(model,root.transform);
  var renderers=art.GetComponentsInChildren<MeshRenderer>();
  if(renderers.Length==0)throw new InvalidOperationException("Bowl has no visible mesh");
  Bounds b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
  float diameter=Mathf.Max(b.size.x,b.size.z);art.transform.localScale/=diameter;
  art.transform.localPosition=-new Vector3(b.center.x,b.min.y,b.center.z)/diameter;
  const string matPath="Assets/Resources/Art/TerracottaBowl.mat";
  var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
  if(!material){material=new Material(Shader.Find("Standard"));material.color=new Color(.56f,.27f,.14f);material.SetFloat("_Glossiness",.12f);AssetDatabase.CreateAsset(material,matPath);}
  foreach(var r in renderers)r.sharedMaterials=r.sharedMaterials.Select(_=>material).ToArray();
  PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Food/TerracottaBowl.prefab");UnityEngine.Object.DestroyImmediate(root);
  EditorSceneManager.OpenScene("Assets/Scenes/FirstOrder.unity");
  var kitchen=GameObject.Find("Artist kitchen scene").transform;
  var white=kitchen.GetComponentsInChildren<KitchenStationBinding>().Single(m=>m.spot==Spot.BowlShelf);
  if(!kitchen.GetComponentsInChildren<KitchenStationBinding>().Any(m=>m.spot==Spot.BatterShelf))
  {
   var point=UnityEngine.Object.Instantiate(white.gameObject,white.transform.parent,false);
   point.name="Gameplay · Terracotta batter bowl";
   var marker=point.GetComponent<KitchenStationBinding>();marker.spot=Spot.BatterShelf;marker.title="陶土面糊碗";
   point.transform.position+=Vector3.left*.4f;
  }
  var report="importedBounds="+b+" tableBounds="+white.transform.parent.GetComponent<Renderer>().bounds+" white="+white.placement.position;
  File.WriteAllText("D:/用户文件/Desktop/三教杯/work/earth-bowl-20261126/model-inspection.txt",report);
  EditorSceneManager.MarkSceneDirty(kitchen.gameObject.scene);EditorSceneManager.SaveScene(kitchen.gameObject.scene);
  AssetDatabase.SaveAssets();Debug.Log("EARTH_BOWL_PREPARED "+report);
 }
}
