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
  IEnumerator CheckNewItemsIntegration(){yield return CheckPerCardLearning();}
 }
}