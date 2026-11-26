using System;
using System.Collections.Generic;
using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace NiniUI.Ordering
{
    public sealed class OrderingPage:MonoBehaviour
    {
        public OrderingCatalog catalog;
        public OrderingRow rowPrefab;
        public RectTransform listContent;
        public ScrollRect scroll;
        public Text balanceText,totalText,summaryText,hintText;
        public BasicButtonInteraction back,confirm,wallet;
        public UnityEvent onBackRequested=new UnityEvent(),onWalletRequested=new UnityEvent();
        public event Action<OrderingPurchaseRequest> PurchaseRequested;
        public OrderingCart Cart {get;}=new OrderingCart();
        public OrderingSnapshot Data {get;private set;}
        public bool AwaitingHost {get;private set;}
        public string PendingRequestId {get;private set;}
        public readonly List<OrderingRow> Rows=new List<OrderingRow>();
        bool wired;
        public bool hostHandlesEscape;
        long submittedRevision;
        void Awake()=>Wire();
        void Wire()
        {
            if(wired||!back||!confirm)return;wired=true;
            back.onActivated.AddListener(()=>{if(!AwaitingHost)onBackRequested.Invoke();});
            confirm.onActivated.AddListener(Submit);confirm.onUnavailable.AddListener(()=>ShowHint(Cart.SubmitReason(catalog,Data)));
            if(wallet)wallet.onActivated.AddListener(()=>{if(!AwaitingHost)ShowHint("这个功能暂未开放喵");});
        }
        public void Open(OrderingSnapshot data)
        {
            if(AwaitingHost)return;
            gameObject.SetActive(true);Wire();Cart.Clear();ApplySnapshot(data);Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=1;
        }
        public void ApplySnapshot(OrderingSnapshot data)
        {
            if(data==null)throw new ArgumentNullException(nameof(data));
            if(Data!=null&&data.revision<Data.revision)return;
            Data=data;EnsureRows();Cart.Reconcile(catalog,data);Render();
        }
        void EnsureRows()
        {
            var entries=new List<OrderingIngredient>();foreach(var ingredient in catalog.ingredients)if(ingredient.alwaysAvailable||Data.Find(ingredient.id)?.unlocked==true)entries.Add(ingredient);
            entries.Sort((a,b)=>a.order.CompareTo(b.order));
            if(Rows.Count==entries.Count&&Rows.TrueForAll(row=>entries.Exists(item=>item.id==row.IngredientId)))return;
            foreach(var row in Rows)if(row)Destroy(row.gameObject);Rows.Clear();
            for(int i=0;i<entries.Count;i++)
            {
                var row=Instantiate(rowPrefab,listContent);row.name="Ingredient-"+entries[i].id;var r=(RectTransform)row.transform;r.anchoredPosition=new Vector2(0,-i*144);row.Bind(this,entries[i]);Rows.Add(row);
            }
            listContent.sizeDelta=new Vector2(listContent.sizeDelta.x,Mathf.Max(419,entries.Count*144-10));
        }
        public void Change(string id,int delta)
        {
            if(AwaitingHost||Data==null)return;var item=catalog.ingredients.Find(x=>x.id==id);if(item==null)return;
            if(Cart.Change(item,Data.Find(id),delta)){ShowHint("");Render();}
        }
        public void ShowHint(string text){if(hintText)hintText.text=string.IsNullOrEmpty(text)?DefaultHint():text;}
        string DefaultHint()=>Data!=null&&Data.hasUnclaimedBox?"先去订货窗口收好上一箱喵":"下单后箱子会出现在订货窗口，记得去取货喵～";
        void Render()
        {
            if(Data==null)return;
            foreach(var row in Rows)row.Render();balanceText.text=Data.balance.ToString();
            summaryText.text="合计"+Cart.Kinds(catalog)+"种食材";
            bool ready=Cart.TryTotal(catalog,Data,out long total,out _);totalText.text=ready?total.ToString():"价格待配置";
            confirm.GetComponent<Button>().interactable=!AwaitingHost&&Cart.SubmitReason(catalog,Data)=="";
            confirm.visualTarget.GetComponent<Image>().color=confirm.GetComponent<Button>().interactable?Color.white:new Color(.8f,.8f,.8f,.7f);
            back.GetComponent<Button>().interactable=!AwaitingHost;if(wallet)wallet.GetComponent<Button>().interactable=!AwaitingHost;
            if(AwaitingHost)ShowHint("正在提交，请稍候喵……");else ShowHint("");
        }
        public void Submit()
        {
            if(AwaitingHost||Data==null)return;
            var request=Cart.Request(catalog,Data);if(request==null){ShowHint(Cart.SubmitReason(catalog,Data));return;}
            if(PurchaseRequested==null){ShowHint("订货服务尚未连接");return;}
            AwaitingHost=true;PendingRequestId=request.requestId;submittedRevision=request.snapshotRevision;CancelMotions();Render();
            PurchaseRequested.Invoke(request);
        }
        // Host must atomically handle payment/reservation/box creation before supplying a fresh snapshot.
        public bool ResolvePurchase(string requestId,bool success,OrderingSnapshot latest,string message)
        {
            if(!AwaitingHost||requestId!=PendingRequestId||latest==null||latest.revision<Data.revision||(success&&latest.revision<=submittedRevision))return false;
            AwaitingHost=false;PendingRequestId=null;if(success)Cart.Clear();ApplySnapshot(latest);ShowHint(message);return true;
        }
        public void Close(){CancelMotions();gameObject.SetActive(false);}
        void Update(){if(!hostHandlesEscape&&Input.GetKeyDown(KeyCode.Escape)&&!AwaitingHost&&back)back.PlayAndInvoke();}
        void CancelMotions(){foreach(var row in Rows)if(row)row.CancelMotion();if(back)back.CancelPending();if(confirm)confirm.CancelPending();if(wallet)wallet.CancelPending();}
        void OnDisable(){CancelMotions();}
    }
}
