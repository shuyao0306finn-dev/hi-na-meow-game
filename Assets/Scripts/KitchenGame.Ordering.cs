using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.Ordering;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    [Serializable] public sealed class OrderingReceipt {public string requestId,fingerprint,reason;public bool success;}
    public partial class KitchenGame
    {
        internal OrderingKitchenBridge orderingUi;
        internal static readonly Dictionary<string,SupplySku> OrderingKeys=new Dictionary<string,SupplySku>{
            {"FLOUR",SupplySku.Flour},{"POTATO",SupplySku.Potato},{"STRAWBERRY",SupplySku.Strawberry},{"CHOCOLATE",SupplySku.Chocolate},{"HAM",SupplySku.Ham},{"CREAM",SupplySku.Cream},{"FLOSS",SupplySku.Floss}};
        internal bool SubmitOrdering(OrderingPurchaseRequest request,out string reason)
        {
            reason="订货请求无效，请重新选择喵。";
            if(request==null||string.IsNullOrEmpty(request.requestId)||request.lines==null||request.lines.Length==0||model?.Business==null)return false;
            if(model.Business.data.orderingReceipts==null)model.Business.data.orderingReceipts=new List<OrderingReceipt>();
            string fingerprint=request.total+"|"+string.Join(";",request.lines.Select(l=>l==null?"null":l.ingredientId+":"+l.quantity+":"+l.unitPrice));
            var previous=model.Business.data.orderingReceipts.FirstOrDefault(r=>r.requestId==request.requestId);
            if(previous!=null){if(previous.fingerprint!=fingerprint){reason="这笔请求编号已经使用。";return false;}reason=previous.reason;return previous.success;}
            if(IsBankrupt||BusinessSaveBlocked){reason="当前不能订货。";return false;}
            var lines=new List<CartLine>();long quoted=0;var keys=new HashSet<string>();
            foreach(var line in request.lines){
                if(line==null||!OrderingKeys.TryGetValue(line.ingredientId??"",out var sku)||!keys.Add(line.ingredientId)||line.quantity<=0||line.quantity>CommerceState.CapacityOf(sku)||line.unitPrice!=CommerceState.PackPriceOf(sku))return false;
                quoted+=(long)line.quantity*CommerceState.PackPriceOf(sku);lines.Add(new CartLine(sku,line.quantity));
            }
            if(quoted!=request.total)return false;
            bool success=model.commerce.TrySubmitOrder(lines,out reason);
            if(success&&!IsBankrupt)reason="下单成功！箱子到订货窗口啦，按F收货喵。";
            model.Business.data.orderingReceipts.Add(new OrderingReceipt{requestId=request.requestId,fingerprint=fingerprint,success=success,reason=reason});
            if(!IsBankrupt)model.Business.CompleteMutation();
            return success;
        }
        internal void InstallOrderingUi(Canvas canvas,TabletView programs)
        {
            var prefab=Resources.Load<GameObject>("UI/OrderingPage");if(!prefab)throw new InvalidOperationException("Ordering page missing.");
            var controller=new GameObject("订货界面接入");controller.transform.SetParent(transform,false);controller.SetActive(false);
            var screen=new GameObject("订货整页",typeof(RectTransform),typeof(Image));var full=(RectTransform)screen.transform;full.SetParent(canvas.transform,false);
            full.anchorMin=Vector2.zero;full.anchorMax=Vector2.one;full.offsetMin=full.offsetMax=Vector2.zero;screen.GetComponent<Image>().color=Color.clear;
            var page=Instantiate(prefab,full,false).GetComponent<OrderingPage>();page.hostHandlesEscape=true;
            var blocker=page.transform.Find("ModalPointerBlocker");if(blocker)blocker.GetComponent<Image>().color=Color.clear;
            page.Close();screen.SetActive(false);
            orderingUi=controller.AddComponent<OrderingKitchenBridge>();orderingUi.Bind(this,programs,canvas,full,page);
            var old=programs.Frame.Find(TabletLayout.TabletUi.PageOf(TabletApp.Supply));if(old){old.gameObject.SetActive(false);Destroy(old.gameObject);}
            controller.SetActive(true);
        }
    }
    [DefaultExecutionOrder(2150)] internal sealed class OrderingKitchenBridge:MonoBehaviour
    {
        KitchenGame game;TabletView programs;Canvas canvas;RectTransform screen;string signature;long revision;
        readonly System.Collections.Generic.HashSet<NiniUI.BasicMotion.BasicButtonInteraction> audioBound=new System.Collections.Generic.HashSet<NiniUI.BasicMotion.BasicButtonInteraction>();
        internal OrderingPage Page {get;private set;}
        internal bool IsVisible=>Page&&Page.gameObject.activeInHierarchy&&screen.gameObject.activeInHierarchy;
        internal void Bind(KitchenGame owner,TabletView existing,Canvas host,RectTransform full,OrderingPage page)
        {
            game=owner;programs=existing;canvas=host;screen=full;Page=page;
            Page.onBackRequested.AddListener(()=>{game.tablet.Back();game.RefreshCursor();programs.Refresh(true);game.tabletDesktop?.Sync();Sync();});
            Page.PurchaseRequested+=Purchase;
            BindAudio();
        }
        void BindAudio()
        {
            audioBound.RemoveWhere(effect=>!effect);
            BindClick(Page.back,"back");BindClick(Page.confirm,"submit");BindClick(Page.wallet,"wallet");
            foreach(var row in Page.Rows){BindClick(row.minus,"minus."+row.IngredientId);BindClick(row.plus,"plus."+row.IngredientId);}
        }
        void BindClick(NiniUI.BasicMotion.BasicButtonInteraction effect,string source)
        {
            if(!effect||!audioBound.Add(effect))return;
            var button=effect.GetComponent<UnityEngine.UI.Button>();
            effect.onActivated.AddListener(()=>KitchenAudioUi.PlayAccepted(button,"tablet.supply."+source));
        }
        internal OrderingSnapshot Snapshot()
        {
            var commerce=game.model.commerce;
            string current=game.model.Business.data.runId+"|"+game.model.balance+"|"+(commerce.Box?.boxId??"")+"|"+game.IsBankrupt+"|"+game.BusinessSaveBlocked+"|"+
                string.Join(";",KitchenGame.OrderingKeys.Select(p=>p.Key+":"+commerce.StockOf(p.Value)+":"+commerce.ReservedOf(p.Value)+":"+(p.Value==SupplySku.Flour||CommerceState.TryIngredientOf(p.Value,out var ingredient)&&commerce.Unlocked(ingredient))));
            if(signature!=current){signature=current;revision++;}
            var data=new OrderingSnapshot{revision=revision,balance=game.model.balance,hasUnclaimedBox=commerce.BoxWaiting,
                purchaseBlockReason=game.IsBankrupt||game.BusinessSaveBlocked?"当前不能订货。":commerce.BoxWaiting?"上一箱原料还在窗口等您，先按F收货喵！":""};
            foreach(var pair in KitchenGame.OrderingKeys)data.stock.Add(new OrderingStock{id=pair.Key,units=commerce.StockOf(pair.Value),capacity=CommerceState.CapacityOf(pair.Value),reservedUnits=commerce.ReservedOf(pair.Value),unitPrice=CommerceState.PackPriceOf(pair.Value),priceConfigured=true,
                unlocked=pair.Value==SupplySku.Flour||CommerceState.TryIngredientOf(pair.Value,out var ingredient)&&commerce.Unlocked(ingredient),available=!game.IsBankrupt&&!game.BusinessSaveBlocked});
            return data;
        }
        void Purchase(OrderingPurchaseRequest request)
        {
            bool success=false;string message;
            try{success=game.SubmitOrdering(request,out message);}catch(Exception error){Debug.LogException(error);message="订货暂时没成功，请稍后再试喵。";}
            var latest=Snapshot();Page.ResolvePurchase(request.requestId,success,latest,message);
            game.RefreshVisuals(true);Sync();game.artistTutorial?.Sync();
        }
        internal void CloseForReset(){Page.Close();screen.gameObject.SetActive(false);signature=null;}
        void LateUpdate()=>Sync();
        internal void Sync()
        {
            bool show=game.started&&game.model.Business!=null&&!game.IsBankrupt&&!game.BusinessSaveBlocked&&!game.menuOpen&&game.tablet.IsOpen&&game.tablet.Current==TabletApp.Supply;
            if(!show){if(Page.gameObject.activeSelf)Page.Close();screen.gameObject.SetActive(false);return;}
            var data=Snapshot();if(!screen.gameObject.activeSelf){screen.gameObject.SetActive(true);Page.Open(data);}else if(Page.Data==null||Page.Data.revision!=data.revision)Page.ApplySnapshot(data);
            BindAudio();
            var size=((RectTransform)canvas.transform).rect.size;Page.transform.localScale=Vector3.one*Mathf.Min(size.x/1920f,size.y/1080f);
            screen.SetAsLastSibling();programs.Frame.gameObject.SetActive(false);var scrim=programs.transform.Find(TabletLayout.TabletUi.Scrim);if(scrim)scrim.gameObject.SetActive(false);
        }
    }
}
