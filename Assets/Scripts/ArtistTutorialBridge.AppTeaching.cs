using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using NiniUI.BasicMotion;
namespace MeowKitchen
{
 internal sealed partial class ArtistTutorialBridge
 {
  GameObject appTeachingRoot;
  Text appTeachingBody,appArrow;
  internal Button AppContinue {get;private set;}
  internal string AppTeachingId {get;private set;}
  readonly Dictionary<string,int> appBubbles=new Dictionary<string,int>();
  int appContinueFrame=-1;
  RectTransform appPage;
  Vector3 appPageHome;
  float appPageScale;
  Transform previousSupplyTarget;
  void ResetApplicationTeaching()
  {
   appBubbles.Clear();AppTeachingId=null;
   if(appTeachingRoot)appTeachingRoot.SetActive(false);if(appArrow)appArrow.gameObject.SetActive(false);
   if(appPage){appPage.localPosition=appPageHome;appPage.localScale=Vector3.one*appPageScale;appPage=null;}
  }
  bool PresentApplicationTeaching()
  {
   if(appArrow)appArrow.gameObject.SetActive(false);
   if(appPage){appPage.localPosition=appPageHome;appPage.localScale=Vector3.one*appPageScale;appPage=null;}
   AppTeachingId=null;
   if(game.IsBankrupt||game.BusinessSaveBlocked||game.menuOpen||game.ColdStorageOpen||game.tabletPhotos&&game.tabletPhotos.IsOpen||game.settingsUi&&game.settingsUi.page.gameObject.activeInHierarchy||!game.tablet.IsOpen)return HideApplicationTeaching();
   if(!game.CanLearnNewIngredients&&!(game.BusinessOpen&&game.model.BusinessDay==1&&game.model.book.index==1&&!game.model.Business.data.allTeachingSkipped))return HideApplicationTeaching();
   string id=null;RectTransform page=null;Transform arrowTarget=null;
   if(game.tablet.Current==TabletApp.Unlocks&&game.newItemsUi.IsVisible&&!SupplyGuideState.AllFiveUnlocked(game.model)){id="TXT-SUP-03";page=(RectTransform)game.newItemsUi.Page.transform;}
   else if(game.tablet.Current==TabletApp.Supply&&game.orderingUi.IsVisible&&SupplyGuideState.AllFiveUnlocked(game.model)&&!game.model.commerce.BoxWaiting&&SupplyGuideState.NeedsSupply(game.model))
   {id="TXT-SUP-04";page=(RectTransform)game.orderingUi.Page.transform;arrowTarget=SupplyTeachingTarget();}
   if(id==null)return HideApplicationTeaching();
   AppTeachingId=id;appPage=page;appPageHome=page.localPosition;appPageScale=page.localScale.x;
   page.localScale*=.82f;page.localPosition=new Vector3(0,100*appPageScale,0);
   if(!appTeachingRoot)BuildAppTeaching();
   float scale=Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
   var rect=(RectTransform)appTeachingRoot.transform;rect.localScale=Vector3.one*scale;rect.anchoredPosition=new Vector2(0,-440)*scale;
   appTeachingRoot.SetActive(true);appTeachingRoot.transform.SetAsLastSibling();
   int index;appBubbles.TryGetValue(id,out index);var lines=AppLines(id);
   appTeachingBody.text=lines[Mathf.Min(index,lines.Length-1)];
   LayoutApplicationTeaching();
   if(arrowTarget){var corners=new Vector3[4];((RectTransform)arrowTarget).GetWorldCorners(corners);var screen=canvas.InverseTransformPoint((corners[1]+corners[2])*.5f);appArrow.rectTransform.position=canvas.TransformPoint(screen+Vector3.up*24*scale);appArrow.gameObject.SetActive(true);appArrow.transform.SetAsLastSibling();}else appArrow.gameObject.SetActive(false);
   if(Input.GetKeyDown(KeyCode.Space)&&Input.compositionString.Length==0&&!(EventSystem.current?.currentSelectedGameObject?.GetComponent<InputField>()?.isFocused??false))ContinueApplicationTeaching();
   return true;
  }
  bool HideApplicationTeaching()
  {
   AppTeachingId=null;previousSupplyTarget=null;if(appTeachingRoot)appTeachingRoot.SetActive(false);if(appArrow)appArrow.gameObject.SetActive(false);
   if(appPage){appPage.localPosition=appPageHome;appPage.localScale=Vector3.one*appPageScale;appPage=null;}
   return false;
  }
  Transform SupplyTeachingTarget()
  {
   var page=game.orderingUi.Page;
   var needs=game.model.Order.cakes.SelectMany(c=>c).GroupBy(i=>i);
   foreach(var need in needs)
   {
    int required=Mathf.Max(0,need.Count()-game.model.commerce.StockOfIngredient(need.Key));
    var row=page.Rows.FirstOrDefault(r=>KitchenGame.OrderingKeys.TryGetValue(r.IngredientId,out var sku)&&CommerceState.TryIngredientOf(sku,out var ingredient)&&ingredient==need.Key);
    if(row==null||page.Cart.Quantity(row.IngredientId)>=required)continue;
    var target=row.plus.transform;
    if(previousSupplyTarget!=target)
    {
     Canvas.ForceUpdateCanvases();
     float overflow=page.listContent.rect.height-page.scroll.viewport.rect.height;
     if(overflow>0)page.scroll.verticalNormalizedPosition=1-Mathf.Clamp01(-((RectTransform)row.transform).anchoredPosition.y/overflow);
     previousSupplyTarget=target;Canvas.ForceUpdateCanvases();
    }
    var local=page.scroll.viewport.InverseTransformPoint(target.position);
    return page.scroll.viewport.rect.Contains(local)?target:null;
   }
   previousSupplyTarget=page.confirm.transform;return previousSupplyTarget;
  }
  string[] AppLines(string id)=>id=="TXT-SUP-03"?new[]{"灰色卡片是还没学会的原料。请逐张点击巧克力、草莓、火腿、稀奶油和肉松，免费学会喵！","请点击上方还没打勾的卡片。学会不赠送库存，五样都学会后，再去订货并收货喵！"}:new[]{"点加号或减号选择要买的份数。买一份就能用一次，不用多买整组。","核对总价后点左边的确认下单。付款成功只是货箱到了，还要关平板，去补货处按F收货喵！"};
  internal void ContinueApplicationTeaching()
  {
   if(appContinueFrame==Time.frameCount||AppTeachingId==null||!appTeachingRoot.activeInHierarchy)return;
   appContinueFrame=Time.frameCount;string id=AppTeachingId;int index;appBubbles.TryGetValue(id,out index);
   if(index<AppLines(id).Length-1){appBubbles[id]=index+1;return;}
   // Dialogue continuation never learns cards, submits purchases or marks receipt done.
  }
  void BuildAppTeaching()
  {
   appTeachingRoot=new GameObject("王大锤 · 应用内教学",typeof(RectTransform),typeof(Image));var rect=(RectTransform)appTeachingRoot.transform;
   rect.SetParent(canvas,false);rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.sizeDelta=new Vector2(1720,160);
   var image=appTeachingRoot.GetComponent<Image>();image.color=new Color(.94f,.90f,.80f,1);
   var native=Adapter.page.GetComponentsInChildren<Image>(true).FirstOrDefault(i=>i.sprite&&i.name=="Panel");if(native){image.sprite=native.sprite;image.type=Image.Type.Sliced;}
   appTeachingBody=AddText("",rect,new Vector2(-50,0),new Vector2(1120,126),27);appTeachingBody.alignment=TextAnchor.MiddleLeft;
   var button=new GameObject("应用内教学继续",typeof(RectTransform),typeof(Image),typeof(Button));var b=(RectTransform)button.transform;b.SetParent(rect,false);b.anchoredPosition=new Vector2(720,0);b.sizeDelta=new Vector2(240,75);
   button.GetComponent<Image>().color=Color.clear;AppContinue=button.GetComponent<Button>();AppContinue.transition=Selectable.Transition.None;
   AddText("继续 [空格]",b,Vector2.zero,new Vector2(230,65),26);
   PageButtonMotion.Bind(AppContinue,()=>KitchenAudioUi.Run(AppContinue,"tutorial.app.continue",ContinueApplicationTeaching));
   appArrow=AddText("↓",canvas,Vector2.zero,new Vector2(60,60),46);appArrow.color=new Color(1,.65f,.15f);
   foreach(var child in appTeachingRoot.GetComponentsInChildren<Transform>(true))child.gameObject.layer=5;
   appArrow.gameObject.layer=5;
  }
  void LayoutApplicationTeaching()
  {
   const float padding=30,gap=22,buttonWidth=210;
   float bodyWidth=Mathf.Clamp(appTeachingBody.preferredWidth,220,1220);
   appTeachingBody.rectTransform.sizeDelta=new Vector2(bodyWidth,100);
   float height=Mathf.Max(78,appTeachingBody.preferredHeight+28);
   float width=bodyWidth+buttonWidth+gap+padding*2;
   var root=(RectTransform)appTeachingRoot.transform;root.sizeDelta=new Vector2(width,height);
   appTeachingBody.rectTransform.sizeDelta=new Vector2(bodyWidth,height-20);
   appTeachingBody.rectTransform.anchoredPosition=new Vector2(-(buttonWidth+gap)*.5f,0);
   var button=(RectTransform)AppContinue.transform;button.sizeDelta=new Vector2(buttonWidth,60);button.anchoredPosition=new Vector2(width*.5f-padding-buttonWidth*.5f,0);
  }
  Text AddText(string value,Transform parent,Vector2 position,Vector2 size,int fontSize)
  {
   var node=new GameObject("教学文字",typeof(RectTransform),typeof(Text));var rect=(RectTransform)node.transform;rect.SetParent(parent,false);rect.sizeDelta=size;rect.anchoredPosition=position;
   var text=node.GetComponent<Text>();text.font=Adapter.page.body.font;text.fontSize=fontSize;text.text=value;text.color=new Color(.27f,.20f,.15f);text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;return text;
  }
 }
}
