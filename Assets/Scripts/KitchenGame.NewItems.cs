using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.NewItems;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    [Serializable] public sealed class IngredientLearningReceipt {public string requestId,key,source;}
    public partial class KitchenGame
    {
        internal NewItemsKitchenBridge newItemsUi;
        internal static readonly Dictionary<string,Ingredient> NewIngredientKeys=new Dictionary<string,Ingredient>{
            {"T",Ingredient.Potato},{"X",Ingredient.Chocolate},{"J",Ingredient.Strawberry},{"H",Ingredient.Ham},{"C",Ingredient.Cream},{"R",Ingredient.Floss}};
        public bool CanLearnNewIngredients=>started&&model?.Business!=null&&!IsBankrupt&&!BusinessSaveBlocked&&!model.Business.data.allTeachingSkipped&&model.BusinessDay==1&&BusinessOpen&&model.book.index==1&&!model.WaitingForCustomer&&!model.served;
        public bool TryLearnNewIngredient(string requestId,string key,string source,out string reason)
        {
            reason="还没到学习的时候喵，跟着大锤的引导来吧！";
            if(string.IsNullOrWhiteSpace(requestId)||model?.Business==null)return false;
            var receipts=model.Business.data.learningReceipts;
            var prior=receipts.FirstOrDefault(r=>r.requestId==requestId);
            if(prior!=null){bool same=prior.key==key&&prior.source==source;if(!same)reason="学习请求编号已经使用。";else reason="";return same;}
            if(!CanLearnNewIngredients||source!="TXT-SUP-03"||!NewIngredientKeys.TryGetValue(key??"",out var ingredient)||ingredient==Ingredient.Potato)return false;
            if(model.commerce.Unlocked(ingredient)){reason="这一项已经学会啦。";return false;}
            var receipt=new IngredientLearningReceipt{requestId=requestId,key=key,source=source};receipts.Add(receipt);
            if(!model.commerce.TryUnlock(ingredient,out reason)){receipts.Remove(receipt);return false;}
            if(SupplyGuideState.AllFiveUnlocked(model))artistTutorial?.CompleteIngredientLearning();
            return true;
        }
        internal void InstallNewItemsUi(Canvas canvas,TabletView programs)
        {
            var prefab=Resources.Load<GameObject>("UI/NewItemsPage");if(!prefab)throw new InvalidOperationException("New items page missing.");
            var controller=new GameObject("上新界面接入");controller.transform.SetParent(transform,false);controller.SetActive(false);
            var screen=new GameObject("上新整页",typeof(RectTransform),typeof(Image));var full=(RectTransform)screen.transform;
            full.SetParent(canvas.transform,false);full.anchorMin=Vector2.zero;full.anchorMax=Vector2.one;full.offsetMin=full.offsetMax=Vector2.zero;screen.GetComponent<Image>().color=Color.clear;
            var page=Instantiate(prefab,full,false).GetComponent<NewItemsPage>();page.Close();screen.SetActive(false);
            newItemsUi=controller.AddComponent<NewItemsKitchenBridge>();newItemsUi.Bind(this,programs,canvas,full,page);
            var old=programs.Frame.Find(TabletLayout.TabletUi.UnlocksPage);if(old){old.gameObject.SetActive(false);Destroy(old.gameObject);}
            controller.SetActive(true);
        }
    }
    [DefaultExecutionOrder(2150)] internal sealed class NewItemsKitchenBridge:MonoBehaviour
    {
        KitchenGame game;TabletView programs;Canvas canvas;RectTransform screen;string signature;bool eligible;
        internal NewItemsPage Page {get;private set;}
        internal bool IsVisible=>Page&&Page.IsOpen&&screen.gameObject.activeInHierarchy;
        IEnumerable<string> Learned()=>KitchenGame.NewIngredientKeys.Where(p=>game.model.commerce.Unlocked(p.Value)).Select(p=>p.Key);
        IEnumerable<string> Eligible()=>game.CanLearnNewIngredients?KitchenGame.NewIngredientKeys.Where(p=>p.Key!="T"&&!game.model.commerce.Unlocked(p.Value)).Select(p=>p.Key):Array.Empty<string>();
        string Signature()=>string.Join(",",Learned().OrderBy(k=>k));
        internal void Bind(KitchenGame owner,TabletView existing,Canvas host,RectTransform full,NewItemsPage page)
        {game=owner;programs=existing;canvas=host;screen=full;Page=page;Page.LearnRequested+=Learn;Page.onBack.AddListener(()=>{game.tablet.Back();game.RefreshCursor();programs.Refresh(true);game.tabletDesktop?.Sync();Sync();});}
        void Learn(LearnRequest request)
        {
            bool wasComplete=SupplyGuideState.AllFiveUnlocked(game.model);
            bool success=game.TryLearnNewIngredient(request.RequestId,request.Key,request.Source,out var reason);
            Page.Resolve(request.RequestId,success,reason);signature=Signature();Page.SetEligible(Eligible());
            if(success&&!wasComplete&&SupplyGuideState.AllFiveUnlocked(game.model))Page.ShowFeedback("学会新口味啦！接下来去订货，把原料请回家喵。");
        }
        void LateUpdate()=>Sync();
        internal void CloseForReset(){Page.Close();screen.gameObject.SetActive(false);signature=null;}
        internal void Sync()
        {
            bool show=game.started&&game.model.Business!=null&&!game.IsBankrupt&&!game.BusinessSaveBlocked&&!game.menuOpen&&game.tablet.IsOpen&&game.tablet.Current==TabletApp.Unlocks;
            if(!show){if(Page.IsOpen)Page.Close();screen.gameObject.SetActive(false);return;}
            string current=Signature();
            if(!Page.IsOpen){screen.gameObject.SetActive(true);Page.Open(Learned(),Eligible());signature=current;eligible=game.CanLearnNewIngredients;}
            else {if(signature!=current){Page.RefreshLearned(Learned());signature=current;}if(eligible!=game.CanLearnNewIngredients){Page.SetEligible(Eligible());eligible=game.CanLearnNewIngredients;}}
            var size=((RectTransform)canvas.transform).rect.size;Page.transform.localScale=Vector3.one*Mathf.Min(size.x/1920f,size.y/1080f);
            screen.SetAsLastSibling();programs.Frame.gameObject.SetActive(false);var scrim=programs.transform.Find(TabletLayout.TabletUi.Scrim);if(scrim)scrim.gameObject.SetActive(false);
        }
    }
}
