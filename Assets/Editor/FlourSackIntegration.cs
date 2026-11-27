using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using NiniUI.Cookbook;
using Object=UnityEngine.Object;

public static class FlourSackIntegration
{
 const string Folder="D:/用户文件/Desktop/三教杯/work/flour-sack-20261126";
 static string PathOf(Transform t)=>t.parent?PathOf(t.parent)+"/"+t.name:t.name;
 public static void Inspect()
 {
  Directory.CreateDirectory(Folder);
  EditorSceneManager.OpenScene("Assets/Scenes/FirstOrder.unity");
  var station=Object.FindObjectsOfType<KitchenStationBinding>(true).Single(x=>x.spot==Spot.Flour);
  var lines=new List<string>{"STATION "+PathOf(station.transform)+" at="+station.transform.position+" placement="+station.placement.position+" approach="+station.approach.position};
  foreach(var r in Object.FindObjectsOfType<MeshRenderer>(true))
   if(Vector2.Distance(new Vector2(r.bounds.center.x,r.bounds.center.z),new Vector2(station.transform.position.x,station.transform.position.z))<1.2f&&r.bounds.size.magnitude<3)
    lines.Add(PathOf(r.transform)+" active="+r.gameObject.activeInHierarchy+" bounds="+r.bounds+" colliders="+r.GetComponents<Collider>().Length);
  File.WriteAllLines(Folder+"/nearby.txt",lines);
  Debug.Log("FLOUR_NEARBY "+string.Join("\n",lines));
 }
 public static void RemoveSackText()
 {
  const string path="Assets/Resources/Food/LargeFlourSack.prefab";
  var root=PrefabUtility.LoadPrefabContents(path);
  try{
   foreach(var text in root.GetComponentsInChildren<TextMesh>(true))Object.DestroyImmediate(text.gameObject);
   PrefabUtility.SaveAsPrefabAsset(root,path);
  }finally{PrefabUtility.UnloadPrefabContents(root);}
  AssetDatabase.SaveAssets();Debug.Log("FLOUR_SACK_TEXT_REMOVED");
 }
 public static void Prepare()
 {
  Directory.CreateDirectory(Folder);
  const string scenePath="Assets/Scenes/FirstOrder.unity";
  if(!File.Exists(Folder+"/before-flour-replacement.unity"))File.Copy(scenePath,Folder+"/before-flour-replacement.unity");
  MakeSack();
  EditorSceneManager.OpenScene(scenePath);
  var kitchen=GameObject.Find("Artist kitchen scene").transform;
  var station=kitchen.GetComponentsInChildren<KitchenStationBinding>(true).Single(x=>x.spot==Spot.Flour);
  var old=station.transform.parent;Vector3 approach=station.approach.position;
  Vector3 position=new Vector3(old.position.x,.025f,old.position.z);
  var holder=new GameObject("Gameplay · Large flour sack").transform;
  holder.SetParent(kitchen,false);holder.SetPositionAndRotation(position,Quaternion.Euler(0,90,0));
  var sack=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Food/LargeFlourSack.prefab"),holder);
  sack.name="Flour stock";
  // Clone the complete marker hierarchy so source prefab children are not reparented.
  station=Object.Instantiate(station.gameObject,holder,false).GetComponent<KitchenStationBinding>();station.name="Gameplay · Flour";station.title="面粉袋";
  station.transform.localScale=Vector3.one;station.transform.localRotation=Quaternion.identity;
  station.transform.position=position+Vector3.up*.6f;
  station.placement.position=position+Vector3.up*.89f;
  station.approach.position=new Vector3(approach.x,.04f,approach.z);
  station.outlineSize=new Vector2(.76f,.64f);
  var trigger=station.GetComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=Vector3.zero;
  trigger.size=new Vector3(.84f,1.12f,.75f);
  Object.DestroyImmediate(old.gameObject);
  string[] removed={"icecream_bowl","pot_B (3)","crate_lid (11)","crate_lid (12)","table (30)","table (31)","table (33)","table (60)","table (61)","table (62)","table (63)","table (64)"};
  foreach(string name in removed){var item=kitchen.Find(name);if(item)Object.DestroyImmediate(item.gameObject);}
  EditorSceneManager.MarkSceneDirty(kitchen.gameObject.scene);EditorSceneManager.SaveScene(kitchen.gameObject.scene);
  foreach(string path in new[]{"Assets/NiniUI/Cookbook/Prefabs/CookbookPage.prefab","Assets/Resources/UI/CookbookPage.prefab"})
  {
   var root=PrefabUtility.LoadPrefabContents(path);
   try{
    var backdrop=root.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="TableBackdrop");
    backdrop.SetParent(root.transform,false);backdrop.SetAsFirstSibling();
    backdrop.anchorMin=Vector2.zero;backdrop.anchorMax=Vector2.one;backdrop.pivot=Vector2.one*.5f;
    backdrop.anchoredPosition=Vector2.zero;backdrop.sizeDelta=Vector2.zero;backdrop.localScale=Vector3.one;
    var image=backdrop.GetComponent<Image>();image.preserveAspect=false;image.raycastTarget=false;image.color=Color.white;
    PrefabUtility.SaveAsPrefabAsset(root,path);
   }finally{PrefabUtility.UnloadPrefabContents(root);}
  }
  AssetDatabase.SaveAssets();
  File.WriteAllText(Folder+"/changes.txt","Replaced flour container, decorative pot and two stools with a large open cloth flour sack at "+position+". Preserved existing Flour marker and approach. Added fitted solid collision. Cookbook TableBackdrop now stretches across full host canvas independently of book fit scale. No runtime tests executed.");
  Debug.Log("FLOUR_SACK_AND_FULLSCREEN_COOKBOOK_SAVED");
 }
 static Material Material(string name,Color color)
 {
  string path="Assets/Resources/Food/LargeFlourSackParts/"+name+".mat";
  var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
  if(!mat){mat=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(mat,path);}
  mat.color=color;mat.SetFloat("_Glossiness",.05f);EditorUtility.SetDirty(mat);return mat;
 }
 static void MakeSack()
 {
  if(!AssetDatabase.IsValidFolder("Assets/Resources/Food/LargeFlourSackParts"))AssetDatabase.CreateFolder("Assets/Resources/Food","LargeFlourSackParts");
  var cloth=Material("Warm linen",new Color(.74f,.59f,.36f));
  var rim=Material("Folded linen",new Color(.88f,.75f,.51f));
  var white=Material("Fresh flour",new Color(.96f,.93f,.83f));
  var ink=Material("Wheat ink",new Color(.39f,.27f,.12f));
  var paper=Material("Cloth label",new Color(.95f,.86f,.64f));
  var root=new GameObject("LargeFlourSack");
  float[] y={.015f,.045f,.15f,.32f,.54f,.73f,.86f,.91f,.94f,.92f,.86f};
  float[] x={.25f,.32f,.36f,.38f,.37f,.33f,.305f,.33f,.33f,.295f,.285f};
  float[] z={.20f,.25f,.28f,.295f,.285f,.26f,.245f,.265f,.265f,.23f,.22f};
  var vertices=new List<Vector3>();var triangles=new List<int>();var uv=new List<Vector2>();
  const int n=64;
  for(int ring=0;ring<y.Length;ring++)for(int j=0;j<=n;j++){
   float a=j*Mathf.PI*2/n;
   float wrinkle=.008f*Mathf.Sin(a*9+ring*.22f)+.004f*Mathf.Sin(a*15-ring*.5f);
   float wave=Mathf.Pow(y[ring],4)*(.017f*Mathf.Sin(a*3+.6f)+.008f*Mathf.Cos(a*7));
   vertices.Add(new Vector3((x[ring]+wrinkle)*Mathf.Cos(a),y[ring]+wave,(z[ring]+wrinkle)*Mathf.Sin(a)));
   uv.Add(new Vector2((float)j/n,y[ring]));
   if(ring<y.Length-1&&j<n){int a0=ring*(n+1)+j,b=a0+n+1;triangles.AddRange(new[]{a0,b,a0+1,a0+1,b,b+1});}
  }
  var mesh=new Mesh{name="Soft folded cloth sack"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();
  string meshPath="Assets/Resources/Food/LargeFlourSackParts/Cloth.asset";
  var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
  if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);mesh=saved;EditorUtility.SetDirty(mesh);}else AssetDatabase.CreateAsset(mesh,meshPath);
  var body=new GameObject("Soft cloth body");body.transform.SetParent(root.transform,false);body.AddComponent<MeshFilter>().sharedMesh=mesh;body.AddComponent<MeshRenderer>().sharedMaterial=cloth;
  // The folded mouth follows the bag profile; the powder sits below its lip.
  Sphere(root.transform,"Open flour surface",new Vector3(0,.855f,0),new Vector3(.57f,.13f,.445f),white);
  Sphere(root.transform,"Front linen label",new Vector3(0,.5f,.285f),new Vector3(.38f,.36f,.025f),paper);
  for(int i=0;i<17;i++){
   float a=(i+.5f)*Mathf.PI/17;
   Sphere(root.transform,"Hem stitch",new Vector3(.345f*Mathf.Cos(a),.08f,.265f*Mathf.Sin(a)),new Vector3(.018f,.009f,.012f),rim);
  }
  var stalk=Sphere(root.transform,"Wheat stalk",new Vector3(0,.58f,.305f),new Vector3(.009f,.12f,.009f),ink);
  for(int i=0;i<4;i++)for(int side=-1;side<=1;side+=2){
   var grain=Sphere(root.transform,"Wheat grain",new Vector3(side*.022f,.55f+i*.022f,.308f),new Vector3(.023f,.038f,.009f),ink);
   grain.transform.localRotation=Quaternion.Euler(0,0,side*-40);
  }
  var hit=root.AddComponent<BoxCollider>();hit.center=new Vector3(0,.45f,0);hit.size=new Vector3(.72f,.9f,.55f);
  PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Food/LargeFlourSack.prefab");Object.DestroyImmediate(root);
 }
 static GameObject Sphere(Transform parent,string name,Vector3 at,Vector3 scale,Material mat){var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;Object.DestroyImmediate(go.GetComponent<Collider>());return go;}
}
