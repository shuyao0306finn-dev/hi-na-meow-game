using System;
using System.IO;
using MeowKitchen;
using NiniUI.Cookbook;
using UnityEditor;
using UnityEngine;
public static class CookbookUiIntegration
{
 public static void Prepare()
 {
  const string source="Assets/NiniUI/Cookbook/Prefabs/CookbookPage.prefab",target="Assets/Resources/UI/CookbookPage.prefab";
  string backup="D:/用户文件/Desktop/三教杯/work/cookbook-ui-v13-20261126/legacy-placeholder.prefab";
  if(!File.Exists(backup))File.Copy(target,backup);
  var root=PrefabUtility.LoadPrefabContents(source);
  try{
   var page=root.GetComponent<CookbookPage>();
   if(!page||!page.catalog||!page.catalog.source)throw new InvalidOperationException("Cookbook v1.3 page/catalog references are incomplete.");
   if(!root.GetComponent<CookbookView>())root.AddComponent<CookbookView>();
   PrefabUtility.SaveAsPrefabAsset(root,target);
  }finally{PrefabUtility.UnloadPrefabContents(root);}
  AssetDatabase.SaveAssets();Debug.Log("COOKBOOK_V13_BOUND_TO_CURRENT_HOST");
 }
}
