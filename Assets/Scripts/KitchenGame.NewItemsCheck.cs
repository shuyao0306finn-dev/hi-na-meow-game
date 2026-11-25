using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using NiniUI.NewItems;
namespace MeowKitchen
{
 public partial class KitchenGame
 {
  int newItemsChecks;
  void NewsRequire(bool value,string detail){KitchenChecks.Require(value,detail);newItemsChecks++;Debug.Log("NEW_ITEMS_CHECK "+detail);}
  IEnumerator StartFeedbackFixture(string name){
   yield return new WaitForSecondsRealtime(.6f);
   openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
   fishOpening.Page.PlayerName.text="联调核对";fishOpening.Page.ShopName.text=name;fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);automated=true;
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   typeof(ArtistTutorialBridge).GetField("openingDone",flags).SetValue(artistTutorial,true);typeof(ArtistTutorialBridge).GetField("introPracticeRead",flags).SetValue(artistTutorial,true);
   firstDay.TryConfirmNames("联调核对",name,out _);firstDay.ObserveMovement(.6f,20);TutorialSkipConfirmed();
   model.TryOpenDay();model.WaitingForCustomer=false;artistTutorial.Sync();
  }
  IEnumerator OpenNews(){tablet.Open();yield return new WaitForSecondsRealtime(.12f);ClickTabletControl(2);yield return new WaitForSecondsRealtime(.4f);newItemsUi.Sync();NewsRequire(newItemsUi.IsVisible&&tablet.Current==TabletApp.Unlocks,"actual tablet new-items entry opens delivered page");}
  IEnumerator NewsCard(string key){
   var page=newItemsUi.Page;var card=page.Cards.Single(c=>c.Definition.key==key);var rect=(RectTransform)card.transform;
   page.scroll.StopMovement();page.content.anchoredPosition=new Vector2(0,Mathf.Clamp(-rect.anchoredPosition.y,0,Mathf.Max(0,page.content.rect.height-page.viewport.rect.height)));
   Canvas.ForceUpdateCanvases();yield return null;ClickCookingHud(card.button);yield return new WaitForSecondsRealtime(.32f);
  }
  IEnumerator CheckNewItemsIntegration(){
   yield return StartFeedbackFixture("上新核对");var page=newItemsUi.Page;yield return OpenNews();
   NewsRequire(page.Cards.Count==6&&page.Cards.Select(c=>c.Definition.key).SequenceEqual(new[]{"T","X","J","H","C","R"}),"single six-card list uses fixed catalog order");
   NewsRequire(page.Cards.Single(c=>c.Definition.key=="T").Revealed&&page.Cards.Count(c=>c.Revealed)==1,"new game knows only potato");
   NewsRequire(page.Cards.Where(c=>c.Definition.key!="T").All(c=>!c.title.gameObject.activeSelf&&!c.description.gameObject.activeSelf&&!c.check.gameObject.activeSelf&&c.iconGray.material.shader.name=="NiniUI/NewItems/LockedCardPalette"),"locked cards use supplied beige mask and reveal no names, descriptions or checks");
   NewsRequire(!tabletView.Frame.Find(TabletLayout.TabletUi.UnlocksPage)&&Paused&&!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"old up-new object removed; tablet pauses and hides tutorial layer");
   int balance=model.balance;var initialStocks=Enum.GetValues(typeof(SupplySku)).Cast<SupplySku>().Select(s=>model.commerce.StockOf(s)).ToArray();
   yield return NewsCard("X");NewsRequire(!model.commerce.Unlocked(Ingredient.Chocolate)&&model.balance==balance,"before second-customer teaching card click cannot unlock or charge");
   yield return CaptureNewsCanvas("01_初始土豆_其余米棕蒙版.png");
   tablet.Close();newItemsUi.Sync();model.book.index=1;model.WaitingForCustomer=false;artistTutorial.Sync();
   yield return OpenNews();tablet.Close();newItemsUi.Sync();artistTutorial.Sync();
   NewsRequire(artistTutorial.CurrentId=="TXT-SUP-03","second customer and actual page visit select retained learning instruction");yield return ReadTutorial("TXT-SUP-03");
   NewsRequire(!SupplyGuideState.AllFiveUnlocked(model),"reading teaching dialogue no longer grants five ingredients in bulk");
   yield return OpenNews();string request=null;page.LearnRequested+=r=>request=r.RequestId;
   NewsRequire(!TryLearnNewIngredient("wrong-source","X","unknown",out _)&&!TryLearnNewIngredient("unknown-key","FUTURE","TXT-SUP-03",out _),"host rejects wrong source and future unknown ingredient");
   yield return NewsCard("X");
   NewsRequire(model.commerce.Unlocked(Ingredient.Chocolate)&&page.Cards.Single(c=>c.Definition.key=="X").Revealed&&model.Business.data.learningReceipts.Count==1,"one clicked card commits one authoritative learning receipt then reveals");
   NewsRequire(TryLearnNewIngredient(request,"X","TXT-SUP-03",out _)&&!TryLearnNewIngredient(request,"H","TXT-SUP-03",out _)&&model.Business.data.learningReceipts.Count==1,"duplicate same request is idempotent and cannot unlock another key");
   var state=model.CaptureBusiness(ConfirmedPlayerId.Value,"Opening");var restored=KitchenModel.RestoreBusiness(state,settings);
   NewsRequire(restored.commerce.Unlocked(Ingredient.Chocolate)&&!restored.commerce.Unlocked(Ingredient.Ham)&&restored.Business.data.learningReceipts.Count==1,"normal gameplay snapshot retains partially learned keys and request receipts");
   yield return NewsCard("J");tablet.Close();newItemsUi.Sync();yield return OpenNews();
   NewsRequire(page.Cards.Single(c=>c.Definition.key=="X").Revealed&&page.Cards.Single(c=>c.Definition.key=="J").Revealed&&!page.Resolve(request,true)&&page.scroll.verticalNormalizedPosition>.99f,"reopen reads actual partial learning, resets scroll and ignores closed-page receipt");
   yield return NewsCard("H");yield return NewsCard("C");yield return NewsCard("R");
   NewsRequire(SupplyGuideState.AllFiveUnlocked(model)&&page.Cards.All(c=>c.Revealed)&&page.LastFeedback.Contains("学会新口味"),"five individual successes complete teaching and show the one-time handoff feedback");
   NewsRequire(model.balance==balance&&Enum.GetValues(typeof(SupplySku)).Cast<SupplySku>().Select(s=>model.commerce.StockOf(s)).SequenceEqual(initialStocks)&&!model.commerce.BoxWaiting,"free learning never changes cash, stocks or creates a supply box");
   NewsRequire(page.Cards.All(c=>c.title.gameObject.activeSelf&&c.description.gameObject.activeSelf&&c.check.gameObject.activeSelf),"learned cards reveal complete catalog name, text and check");
   yield return CaptureNewsCanvas("02_逐张学会五项_彩色卡.png");
   var back=page.GetComponentInChildren<NewItemsBackMotion>(true);ClickCookingHud(back.GetComponent<Button>());yield return new WaitForSecondsRealtime(.3f);
   artistTutorial.Sync();NewsRequire(tablet.Current==TabletApp.Desktop&&!newItemsUi.IsVisible&&tabletDesktop.page.gameObject.activeInHierarchy,"delivered animated back returns to actual tablet desktop");
   tablet.Close();artistTutorial.Sync();NewsRequire(artistTutorial.CurrentId=="TXT-SUP-04","all five learned progresses to ordering instruction rather than repeated cooking");
   NewsRequire(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Floss,1),new CartLine(SupplySku.Strawberry,1),new CartLine(SupplySku.Cream,1),new CartLine(SupplySku.Chocolate,1)},out _)&&model.balance==balance-100,"after free learning actual ordering still charges agreed prices");
   NewsRequire(model.commerce.StockOf(SupplySku.Ham)==0&&model.commerce.BoxWaiting,"paid order does not grant stock before receipt");model.held=null;NewsRequire(model.commerce.TryReceiveBox(out _)&&model.commerce.StockOf(SupplySku.Ham)>0,"actual F-receipt business command alone makes raw stock usable");
   File.WriteAllText(Path.Combine(EvidenceDirectory,"上新UI接入检查.txt"),"PASS "+newItemsChecks+" focused new-items and changed teaching/stock handoff checks.");
  }
  IEnumerator CaptureNewsCanvas(string file){
   yield return null;var canvas=newItemsUi.Page.GetComponentInParent<Canvas>();var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;float oldDistance=canvas.planeDistance;
   var go=new GameObject("上新检查相机");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.white;camera.nearClipPlane=.1f;camera.farClipPlane=10;camera.cullingMask=1<<5;
   var children=canvas.GetComponentsInChildren<Transform>(true);var layers=children.Select(t=>t.gameObject.layer).ToArray();var prior=RenderTexture.active;var target=RenderTexture.GetTemporary(1440,900,24);Texture2D image=null;
   try{foreach(var t in children)t.gameObject.layer=5;camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();newItemsUi.Sync();Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;image=new Texture2D(1440,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(EvidenceDirectory,file),image.EncodeToPNG());}
   finally{canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;canvas.planeDistance=oldDistance;for(int i=0;i<children.Length;i++)if(children[i])children[i].gameObject.layer=layers[i];RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);Destroy(go);Canvas.ForceUpdateCanvases();newItemsUi.Sync();}
  }
 }
}
