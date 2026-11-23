using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    // A standalone demonstration authority. Do not put this host in the production scene.
    public sealed class FreezerPreviewHost : MonoBehaviour
    {
        public FreezerPage page;
        public FreezerCatalog catalog;
        public GameObject tools;
        public Text handText;
        public Image handIcon;
        public Button openButton,emptyHandsButton,bowlButton,otherButton,restockButton,unlockButton;
        public float responseDelay=.08f;
        public bool holdResponses;
        public int Requests {get;private set;}
        public int Transactions {get;private set;}
        public int ToolActions {get;private set;}
        public FreezerSnapshot State {get;private set;}
        readonly HashSet<string> committed=new HashSet<string>();
        public readonly List<FreezerRequest> recorded=new List<FreezerRequest>();
        void Start()
        {
            State=new FreezerSnapshot {revision=1,stocks=catalog.foods.Select((f,i)=>new FreezerStock {itemId=f.id,amount=i==0?3:i==1?10:4,unlocked=true}).ToArray()};
            Bind(openButton,Open);
            Bind(emptyHandsButton,()=>SetHand(new FreezerHand()));
            Bind(bowlButton,()=>SetHand(new FreezerHand {kind=FreezerHandKind.EmptyBowl}));
            Bind(otherButton,()=>SetHand(new FreezerHand {kind=FreezerHandKind.OtherObject}));
            Bind(restockButton,()=>{foreach(var s in State.stocks)s.amount=catalog.Find(s.itemId).capacity-s.reservedSlots;State.revision++;Refresh();});
            Bind(unlockButton,AddPreviewFood);
            page.onRequest.AddListener(request=>{Requests++;recorded.Add(request);if(!holdResponses)StartCoroutine(Respond(request));});
            page.onOpenChanged.AddListener(_=>{Cursor.visible=true;Cursor.lockState=CursorLockMode.None;RefreshHand();});
            Open();
        }
        void Update(){if(Input.GetKeyDown(KeyCode.F1))tools.SetActive(!tools.activeSelf);}
        void Bind(Button button,Action action){button.onClick.AddListener(()=>button.GetComponent<FreezerButtonMotion>().Press(()=>{ToolActions++;action();}));}
        public void Open(){page.Open(State);RefreshHand();}
        public void SetHand(FreezerHand hand){State.hand=hand;State.revision++;Refresh();}
        public void Refresh(){if(page.IsOpen)page.Apply(State);RefreshHand();}
        void RefreshHand()
        {
            var hand=State.hand;var food=catalog.Find(hand.itemId);
            handText.text="冰柜 UI 独立预览\n手上："+(hand.kind==FreezerHandKind.EmptyHands?"空手":hand.kind==FreezerHandKind.EmptyBowl?"空小碗":food!=null?food.displayName+" ×1":"其他物品")+"\nF1 隐藏 / 显示预览工具";
            handIcon.sprite=food?.icon;handIcon.gameObject.SetActive(!page.IsOpen&&food!=null);
        }
        IEnumerator Respond(FreezerRequest request){yield return new WaitForSecondsRealtime(responseDelay);Complete(request);}
        public bool Complete(FreezerRequest request)
        {
            if(committed.Contains(request.RequestId))return false;
            var food=catalog.Find(request.ItemId);var stock=State.Find(request.ItemId);
            string error=request.ExpectedRevision!=State.revision?"库存或手持物已变化，请再试一次喵。":request.Action==FreezerAction.Take?FreezerPolicy.TakeError(food,stock,State.hand):FreezerPolicy.PutError(food,stock,State.hand);
            if(error.Length>0){page.Resolve(request.RequestId,false,State,error);return false;}
            committed.Add(request.RequestId);
            if(request.Action==FreezerAction.Take)
            {
                stock.amount--;
                State.hand=new FreezerHand {kind=FreezerHandKind.Ingredient,itemId=food.id,inBowl=food.requiresEmptyBowl,units=1,batchId=Guid.NewGuid().ToString("N")};
            }
            else {stock.amount++;State.hand=new FreezerHand {kind=food.requiresEmptyBowl?FreezerHandKind.EmptyBowl:FreezerHandKind.EmptyHands};}
            State.revision++;Transactions++;page.Resolve(request.RequestId,true,State);RefreshHand();return true;
        }
        public void SetSnapshot(FreezerSnapshot snapshot){long revision=State?.revision??0;State=snapshot.Clone();State.revision=Math.Max(revision+1,State.revision);Refresh();}
        public void AddPreviewFood()
        {
            // Clone catalog at runtime: preview never edits the serialized catalog asset.
            if(catalog.Find("ING-PREVIEW-NEW")!=null)return;
            catalog=Instantiate(catalog);page.catalog=catalog;
            catalog.foods.Add(new FreezerFood {id="ING-PREVIEW-NEW",displayName="新食材示例",description="【生鲜】新增食材只需增加一条配置并绑定图标。这个示例不属于正式配方。",icon=catalog.foods[0].icon,capacity=10,sortOrder=5});
            State.stocks=State.stocks.Concat(new[]{new FreezerStock {itemId="ING-PREVIEW-NEW",amount=2,unlocked=true}}).ToArray();State.revision++;Refresh();
        }
    }
}
