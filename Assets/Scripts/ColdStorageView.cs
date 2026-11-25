using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.Freezer;
using UnityEngine;
using UnityEngine.UI;
namespace MeowKitchen
{
    // The delivered UI only requests transactions. CommerceState remains the stock/hand authority.
    public sealed class ColdStorageView : MonoBehaviour
    {
        public const string RootName="ColdStorage";
        public FreezerPage Page {get;private set;}
        public bool IsOpen=>Page && Page.IsOpen;
        KitchenGame game;
        RectTransform canvas,rect,background;
        long revision;
        string fingerprint;
        readonly HashSet<string> accepted=new HashSet<string>();
        readonly Dictionary<Item,string> batches=new Dictionary<Item,string>();
        static readonly Ingredient[] Foods={Ingredient.Ham,Ingredient.Cream,Ingredient.Chocolate};
        static string Id(Ingredient id)=>id==Ingredient.Ham?"ING-HAM":id==Ingredient.Cream?"ING-CREAM":"ING-CHOCO";
        static bool IngredientOf(string id,out Ingredient ingredient) {
            ingredient=id=="ING-HAM"?Ingredient.Ham:id=="ING-CREAM"?Ingredient.Cream:Ingredient.Chocolate;
            return id=="ING-HAM"||id=="ING-CREAM"||id=="ING-CHOCO";
        }
        public void Bind(KitchenGame owner,Canvas host,CanvasScaler scaler) {
            game=owner;canvas=(RectTransform)host.transform;
            if(!game.openingUiAssets.freezer)throw new InvalidOperationException("Missing hand drawn freezer prefab.");
            Page=Instantiate(game.openingUiAssets.freezer,transform,false).GetComponent<FreezerPage>();
            Page.name="妮妮 · 冷冻柜";Page.handleEscapeInternally=false;
            background=(RectTransform)Page.transform.Find("Background");
            background.anchorMin=background.anchorMax=background.pivot=Vector2.one*.5f;
            background.anchoredPosition=Vector2.zero;
            var gradient=background.GetComponent<Image>();gradient.preserveAspect=false;gradient.color=Color.white;
            rect=(RectTransform)Page.transform;rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(1920,1080);
            Page.onRequest.AddListener(Transact);
            Page.onOpenChanged.AddListener(open=>{if(open)game.NotifyColdStorageOpened();else game.NotifyColdStorageClosed();KitchenAudioUi.ObserveOpen();});
            Page.gameObject.SetActive(false);
        }
        public void Open(){gameObject.SetActive(true);Fit();Page.Open(Snapshot());}
        public void Close(){if(IsOpen)Page.Close();}
        void LateUpdate(){if(IsOpen){Fit();RefreshCards();}}
        void Fit(){
            float scale=Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
            rect.localScale=Vector3.one*scale;
            // Only the background stretches. Keep the artist's panel and controls at their design size.
            background.sizeDelta=new Vector2(canvas.rect.width/scale+2,canvas.rect.height/scale+2);
        }
        public void RefreshCards(){if(IsOpen)Page.Apply(Snapshot());}
        internal FreezerSnapshot Snapshot() {
            var m=game.model;
            var rows=Foods.Select(food=>new FreezerStock{itemId=Id(food),amount=m.ColdStockOf(food),reservedSlots=m.ColdReservedOf(food),unlocked=m.commerce.Unlocked(food)}).ToArray();
            var hand=new FreezerHand();var item=m.held;
            if(item==null)hand.kind=FreezerHandKind.EmptyHands;
            else if(item.sharedBowl&&item.kind==Kind.SmallBowl){hand.kind=FreezerHandKind.EmptyBowl;batches.Remove(item);}
            else {
                Ingredient ingredient;
                if(Ingredients.TryFromKind(item.kind,out ingredient)&&IntroduceAndFridgeContract.IsCold(ingredient)) {
                    if(!batches.TryGetValue(item,out var batch)){batch=Guid.NewGuid().ToString("N");batches[item]=batch;}
                    hand.kind=FreezerHandKind.Ingredient;hand.itemId=Id(ingredient);hand.batchId=batch;hand.inBowl=item.sharedBowl;
                    hand.processed=item.kind!=Ingredients.Of(ingredient).rawKind || item.progress>0;
                    hand.used=!item.coldRaw || item.contents.Count>0 || item.cakes.Count>0;
                } else hand.kind=FreezerHandKind.OtherObject;
            }
            string key=string.Join("|",rows.Select(r=>r.itemId+":"+r.amount+":"+r.reservedSlots+":"+r.unlocked))+"|"+hand.kind+":"+hand.itemId+":"+hand.batchId+":"+hand.inBowl+":"+hand.processed+":"+hand.used;
            if(key!=fingerprint){fingerprint=key;revision++;}
            return new FreezerSnapshot{revision=revision,stocks=rows,hand=hand};
        }
        void Transact(FreezerRequest request) {
            if(!IsOpen || !ReferenceEquals(Page.Pending,request) || accepted.Contains(request.RequestId))return;
            var snapshot=Snapshot();Ingredient ingredient;string error="库存或手持物已变化，请重新选择喵。";bool success=false;
            if(request.Quantity==1 && request.ExpectedRevision==snapshot.revision && IngredientOf(request.ItemId,out ingredient)) {
                accepted.Add(request.RequestId);
                if(request.Action==FreezerAction.Take)success=game.model.commerce.TryTakeCold(ingredient,out error);
                else if(snapshot.hand.itemId==request.ItemId)success=game.model.commerce.TryPutBackCold(game.model.held,out error);
            }
            var actual=Snapshot();Page.Resolve(request.RequestId,success,actual,error);
            if(success){game.ObserveAudioNow();game.RefreshVisuals(true);}
            else KitchenAudioUi.Play("cold.transaction.failure");
        }
    }
}
