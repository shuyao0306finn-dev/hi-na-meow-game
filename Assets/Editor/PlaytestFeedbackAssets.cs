using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using MeowKitchen;
using NiniUI.FoodIcons;
public static class PlaytestFeedbackAssets
{
 const string Folder="Assets/NiniUI/FoodIcons/Art/Feedback20261126/";
 public static void Prepare()
 {
  AssetDatabase.Refresh();
  foreach(var guid in AssetDatabase.FindAssets("t:Texture2D",new[]{Folder.TrimEnd('/')}))
  {
   var path=AssetDatabase.GUIDToAssetPath(guid);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
   importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;
   importer.mipmapEnabled=false;importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;
   importer.isReadable=true;importer.SaveAndReimport();
   // Sprite rect trims the delivered transparent canvas without altering any painted pixels.
   var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=texture.GetPixels32();int x0=texture.width,y0=texture.height,x1=0,y1=0;
   for(int y=0;y<texture.height;y++)for(int x=0;x<texture.width;x++)if(pixels[y*texture.width+x].a>12){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
   if(x0<texture.width){importer.spriteImportMode=SpriteImportMode.Multiple;importer.spritesheet=new[]{new SpriteMetaData{name=System.IO.Path.GetFileNameWithoutExtension(path),rect=new Rect(Mathf.Max(0,x0-2),Mathf.Max(0,y0-2),Mathf.Min(texture.width-x0+2,x1-x0+5),Mathf.Min(texture.height-y0+2,y1-y0+5)),pivot=Vector2.one*.5f,alignment=9}};}
   importer.isReadable=false;importer.SaveAndReimport();
  }
  var catalog=AssetDatabase.LoadAssetAtPath<FoodIconCatalog>("Assets/Resources/UI/FoodIconCatalog.asset");
  var keys=new[]{"T","H","R","J","C","X"};var names=new[]{"ReadyPotato","ReadyHam","ReadyFloss","ReadyJam","ReadyCream","ReadyChocolate"};
  var sprites=new Sprite[6];
  for(int i=0;i<6;i++){sprites[i]=AssetDatabase.LoadAllAssetsAtPath(Folder+names[i]+".png").OfType<Sprite>().Single();var entry=catalog.Find(keys[i]);entry.ready=sprites[i];entry.missingReadyReason="";}
  EditorUtility.SetDirty(catalog);
  foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/NiniUI/CookingHud"}))
  {
   var path=AssetDatabase.GUIDToAssetPath(guid);var root=PrefabUtility.LoadPrefabContents(path);
   var page=root.GetComponentInChildren<NiniUI.CookingHud.CookingHudPage>(true);
   if(page){page.ingredientSprites=sprites;PrefabUtility.SaveAsPrefabAsset(root,path);}
   PrefabUtility.UnloadPrefabContents(root);
  }
  AssetDatabase.SaveAssets();
  var entryImporter=(TextureImporter)AssetImporter.GetAtPath("Assets/Resources/UI/CookbookEntryArt.png");
  if(entryImporter){entryImporter.textureType=TextureImporterType.Sprite;entryImporter.spriteImportMode=SpriteImportMode.Multiple;entryImporter.spritesheet=new[]{new SpriteMetaData{name="CookbookEntry",rect=new Rect(0,44,96,100),alignment=9,pivot=Vector2.one*.5f}};entryImporter.alphaIsTransparency=true;entryImporter.mipmapEnabled=false;entryImporter.SaveAndReimport();}
  PrepareFire();
  var fire=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/PanFinal/PanFire.fbx");
  if(fire){Debug.Log("PAN_FIRE_SOURCE meshes="+fire.GetComponentsInChildren<MeshFilter>(true).Length+" skins="+fire.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
   foreach(var renderer in fire.GetComponentsInChildren<Renderer>(true).Take(12))Debug.Log("PAN_FIRE_RENDERER "+renderer.name+" bounds="+renderer.bounds);
   foreach(var clip in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(fire)).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")))Debug.Log("PAN_FIRE_CLIP "+clip.name+" length="+clip.length+" curves="+AnimationUtility.GetCurveBindings(clip).Length);
  }
  Debug.Log("PLAYTEST_FEEDBACK_ASSETS_READY");
 }
 public static void FireOnly(){AssetDatabase.Refresh();PrepareFire();}
 static void PrepareFire()
 {
  const string path="Assets/Art/PanFinal/PanFire.fbx";
  var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.animationType=ModelImporterAnimationType.Legacy;importer.importCameras=false;importer.importLights=false;
  importer.importAnimation=true;importer.animationWrapMode=WrapMode.Loop;
  var clips=importer.defaultClipAnimations;
  foreach(var c in clips){c.name="PanFireLoop";c.firstFrame=0;c.lastFrame=Math.Min(c.lastFrame,44);c.wrapMode=WrapMode.Loop;c.loopTime=true;}
  importer.clipAnimations=clips;importer.SaveAndReimport();
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__"));
  var root=new GameObject("Pan · animated kitchen fire");var normalizer=new GameObject("Normalized authored animation");normalizer.transform.SetParent(root.transform,false);var body=(GameObject)PrefabUtility.InstantiatePrefab(source);body.transform.SetParent(normalizer.transform,false);
  foreach(var animator in body.GetComponentsInChildren<Animator>(true))UnityEngine.Object.DestroyImmediate(animator);
  var animation=body.GetComponent<Animation>()??body.AddComponent<Animation>();animation.AddClip(clip,"Fire");animation.clip=clip;animation.wrapMode=WrapMode.Loop;animation.playAutomatically=false;
  var fireMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/PanFire.mat");
  if(!fireMat){fireMat=new Material(Shader.Find("Unlit/Color"));AssetDatabase.CreateAsset(fireMat,"Assets/Resources/Art/PanFire.mat");}fireMat.color=new Color(1,.35f,.035f);EditorUtility.SetDirty(fireMat);
  var renderers=body.GetComponentsInChildren<Renderer>(true);bool any=false;Bounds bounds=new Bounds();
  foreach(float t in new[]{.1f,.35f,.65f,.95f,1.3f}){clip.SampleAnimation(body,t);foreach(var r in renderers){r.sharedMaterial=fireMat;if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}}
  float scale=.85f/Mathf.Max(.1f,bounds.size.x,bounds.size.z);
  normalizer.transform.localScale=Vector3.one*scale;normalizer.transform.localPosition=-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
  clip.SampleAnimation(body,0);
  var node=new GameObject("Exaggerated flame glow");node.transform.SetParent(root.transform,false);var particles=node.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
  var main=particles.main;main.playOnAwake=false;main.loop=true;main.duration=2;main.startLifetime=new ParticleSystem.MinMaxCurve(.45f,.85f);main.startSpeed=new ParticleSystem.MinMaxCurve(.8f,1.6f);main.startSize=new ParticleSystem.MinMaxCurve(.28f,.52f);main.maxParticles=180;main.simulationSpace=ParticleSystemSimulationSpace.World;
  main.startSize3D=true;main.startSizeX=new ParticleSystem.MinMaxCurve(.25f,.42f);main.startSizeY=new ParticleSystem.MinMaxCurve(.40f,.70f);main.startSizeZ=main.startSizeX;
  var emission=particles.emission;emission.rateOverTime=60;
  var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.28f;shape.angle=8;
  particles.transform.localRotation=Quaternion.Euler(-90,0,0);
  var colors=particles.colorOverLifetime;colors.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(new Color(1,.92f,.25f),0),new GradientColorKey(new Color(1,.4f,.035f),.45f),new GradientColorKey(new Color(.7f,.1f,.01f),1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.55f,.1f),new GradientAlphaKey(.35f,.65f),new GradientAlphaKey(0,1)});colors.color=gradient;
  var size=particles.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,.12f));
  var glow=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/PanFireGlow.mat");
  if(!glow){glow=new Material(Shader.Find("Particles/Standard Unlit"));AssetDatabase.CreateAsset(glow,"Assets/Resources/Art/PanFireGlow.mat");}
  var smoke=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/PanCuttingcloud.mat");glow.mainTexture=smoke.mainTexture;glow.SetFloat("_Mode",2);glow.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);glow.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);glow.SetInt("_ZWrite",0);glow.EnableKeyword("_ALPHABLEND_ON");glow.renderQueue=3000;EditorUtility.SetDirty(glow);
  var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=glow;renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Resources/Art/PanFoamParticle.asset");
  var view=root.AddComponent<PanFireVisual>();view.authoredMotion=animation;view.flame=particles;
  PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Art/PanFireEffect.prefab");UnityEngine.Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
 }
}
