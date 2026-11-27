using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class StrawberryChocolateCakeImport
{
 public static void Import()
 {
  ImportOne("StrawberryChocolateCream","FoldedStrawberryChocolateCreamCake");
  ImportOne("StrawberryChocolateCreamBurnt","FoldedStrawberryChocolateCreamCakeBurnt");
  AssetDatabase.SaveAssets();
  Debug.Log("STRAWBERRY_CHOCOLATE_CAKE_IMPORTED normal=second-delivery burnt=first-delivery");
 }
 static void ImportOne(string source,string target)
 {
  string path="Assets/Art/FengzeFood/Cakes/"+source+".fbx";
  var importer=(ModelImporter)AssetImporter.GetAtPath(path);
  importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;importer.addCollider=false;
  importer.SaveAndReimport();
  var root=new GameObject(target);
  try
  {
   var art=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),root.transform,false);
   art.name="Authored cake";
   var renderers=art.GetComponentsInChildren<MeshRenderer>(true);
   if(renderers.Length==0)throw new InvalidOperationException("Cake model contains no visible meshes: "+path);
   Bounds bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
   float width=Mathf.Max(bounds.size.x,bounds.size.z);
   if(width<.00001f)throw new InvalidOperationException("Invalid cake bounds: "+path);
   float scale=1f/width;
   art.transform.localScale*=scale;
   art.transform.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
   var atlas=AssetDatabase.LoadAssetAtPath<Material>("Assets/KayKit/Packs/Bits/KayKit - Restaurant Bits (For Unity)/Materials/restaurant.mat");
   foreach(var renderer in renderers)
   {
    renderer.sharedMaterials=renderer.sharedMaterials.Select(material=>material&&material.name.StartsWith("restaurant",StringComparison.OrdinalIgnoreCase)&&!material.mainTexture?atlas:material).ToArray();
    foreach(var material in renderer.sharedMaterials)
    {
     if(!material)throw new InvalidOperationException("Unbound cake material: "+renderer.name);
     Debug.Log("CAKE_MATERIAL "+target+" "+material.name+" texture="+(material.mainTexture?material.mainTexture.name:"none")+" color="+(material.HasProperty("_Color")?material.color.ToString():"n/a"));
    }
   }
   foreach(var collider in art.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(collider);
   PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Food/"+target+".prefab");
   Debug.Log("CAKE_NORMALIZED "+target+" sourceBounds="+bounds+" scale="+scale+" meshes="+renderers.Length);
  }
  finally{Object.DestroyImmediate(root);}
 }
}
