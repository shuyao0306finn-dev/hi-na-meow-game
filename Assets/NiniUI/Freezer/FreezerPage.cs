using System;
using System.Collections.Generic;
using System.Linq;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    public sealed class FreezerPage : MonoBehaviour
    {
        public FreezerCatalog catalog;
        public FreezerCard cardPrefab;
        public ScrollRect scroll;
        public RectTransform content,lockedCard;
        public FreezerThermometer thermometer;
        public FreezerHoverScale titleHover;
        public Button backButton;
        public Text feedback;
        public FreezerRequestEvent onRequest=new FreezerRequestEvent();
        public FreezerBoolEvent onOpenChanged=new FreezerBoolEvent();
        public bool IsOpen {get;private set;}
        public bool handleEscapeInternally = true;
        public bool Busy {get;private set;}
        public FreezerRequest Pending {get;private set;}
        public FreezerSnapshot State {get;private set;}
        public IReadOnlyList<FreezerCard> Cards=>cards;
        readonly List<FreezerCard> cards=new List<FreezerCard>();
        string session;
        bool closePending;
        void Awake()
        {
            catalog.Validate();
            backButton.onClick.AddListener(()=>{
                if(closePending||!KitchenAudioUi.CanAccept(backButton))return;
                KitchenAudioUi.PlayAccepted(backButton,"freezer.back");
                closePending=true;backButton.GetComponent<FreezerButtonMotion>().Press(Close);
            });
            scroll.onValueChanged.AddListener(_=>thermometer.SetProgress(1-scroll.verticalNormalizedPosition));
            thermometer.scroll=scroll;
        }
        void Update(){if(handleEscapeInternally&&IsOpen&&Input.GetKeyDown(KeyCode.Escape))Close();}
        public void Open(FreezerSnapshot snapshot)
        {
            gameObject.SetActive(true);session=Guid.NewGuid().ToString("N");Pending=null;Busy=false;closePending=false;IsOpen=true;
            State=null;Apply(snapshot);scroll.StopMovement();scroll.verticalNormalizedPosition=1;thermometer.SetProgress(0);
            feedback.text="";onOpenChanged.Invoke(true);
        }
        public bool Apply(FreezerSnapshot snapshot)
        {
            if(snapshot==null||snapshot.hand==null)throw new ArgumentNullException(nameof(snapshot));
            if(State!=null&&snapshot.revision<State.revision)return false;
            var ids=new HashSet<string>();
            foreach(var stock in snapshot.stocks)
            {
                var food=catalog.Find(stock.itemId);
                if(!ids.Add(stock.itemId)||stock.amount<0||stock.reservedSlots<0||food!=null&&stock.amount+stock.reservedSlots>food.capacity)
                    throw new ArgumentException("Invalid freezer stock "+stock.itemId);
            }
            float position=content.anchoredPosition.y;
            State=snapshot.Clone();
            var visible=catalog.foods.Where(f=>State.Find(f.id)?.unlocked==true).OrderBy(f=>f.sortOrder).ThenBy(f=>f.id,StringComparer.Ordinal).ToArray();
            bool rebuild=visible.Length!=cards.Count||visible.Where((food,index)=>index<cards.Count&&cards[index].ItemId!=food.id).Any();
            if(rebuild)
            {
                foreach(var card in cards){card.gameObject.SetActive(false);Destroy(card.gameObject);}cards.Clear();
                float top=0;
                foreach(var food in visible)
                {
                    var card=Instantiate(cardPrefab,content);card.gameObject.SetActive(true);card.name="Food_"+food.id;card.Bind(food,Request,ExplainBlocked);
                    ((RectTransform)card.transform).anchoredPosition=new Vector2(0,-top);top+=card.Height+14;cards.Add(card);
                }
                lockedCard.SetAsLastSibling();lockedCard.anchoredPosition=new Vector2(0,-top);
                content.sizeDelta=new Vector2(677,top+225);
            }
            Refresh();Canvas.ForceUpdateCanvases();
            content.anchoredPosition=new Vector2(0,Mathf.Clamp(position,0,Mathf.Max(0,content.rect.height-scroll.viewport.rect.height)));
            thermometer.SetProgress(1-scroll.verticalNormalizedPosition);return true;
        }
        void Refresh()
        {
            foreach(var card in cards)card.Apply(catalog.Find(card.ItemId),State.Find(card.ItemId),State.hand,Busy||closePending);
        }
        void Request(FreezerCard card,FreezerAction action)
        {
            if(!IsOpen||Busy||closePending)return;
            var food=catalog.Find(card.ItemId);var stock=State.Find(card.ItemId);
            string error=action==FreezerAction.Take?FreezerPolicy.TakeError(food,stock,State.hand):FreezerPolicy.PutError(food,stock,State.hand);
            if(error.Length>0){feedback.text=error;return;}
            Pending=new FreezerRequest(session,food.id,State.revision,action);var request=Pending;
            Busy=true;feedback.text="";Refresh();
            var button=action==FreezerAction.Take?card.takeButton:card.putButton;
            button.GetComponent<FreezerButtonMotion>().Press(()=>{if(IsOpen&&Pending==request&&session==request.SessionId)onRequest.Invoke(request);});
        }
        void ExplainBlocked(FreezerCard card,FreezerAction action)
        {
            if(!IsOpen||Busy||closePending)return;
            var food=catalog.Find(card.ItemId);var stock=State.Find(card.ItemId);
            feedback.text=action==FreezerAction.Take?FreezerPolicy.TakeError(food,stock,State.hand):FreezerPolicy.PutError(food,stock,State.hand);
        }
        public bool Resolve(string requestId,bool success,FreezerSnapshot actualState,string error=null)
        {
            if(!IsOpen||Pending==null||Pending.RequestId!=requestId||Pending.SessionId!=session)return false;
            var action=Pending.Action;
            if(success&&(actualState==null||actualState.revision<=Pending.ExpectedRevision))
            {feedback.text="库存状态尚未确认，请稍候喵。";return false;}
            Pending=null;Busy=false;
            if(actualState!=null)Apply(actualState);else Refresh();
            if(!success){feedback.text=error??"这次操作没有成功，请再试一次喵。";return true;}
            if(action==FreezerAction.Take)Close();
            else feedback.text="已放回 1 份原料喵！";
            return true;
        }
        public FreezerCard FindCard(string id)=>cards.Find(c=>c.ItemId==id);
        public bool RevealItem(string id)
        {
            var card=FindCard(id);if(!card)return false;
            float top=-((RectTransform)card.transform).anchoredPosition.y;
            float position=content.anchoredPosition.y;
            if(top<position)position=top;
            else if(top+card.Height>position+scroll.viewport.rect.height)position=top+card.Height-scroll.viewport.rect.height;
            scroll.StopMovement();content.anchoredPosition=new Vector2(0,Mathf.Clamp(position,0,Mathf.Max(0,content.rect.height-scroll.viewport.rect.height)));
            thermometer.SetProgress(1-scroll.verticalNormalizedPosition);return true;
        }
        public void Close()
        {
            if(!IsOpen)return;
            IsOpen=false;Busy=false;Pending=null;session=null;closePending=false;
            scroll.StopMovement();onOpenChanged.Invoke(false);gameObject.SetActive(false);
        }
        void OnDisable()
        {
            if(IsOpen){IsOpen=false;Busy=false;Pending=null;session=null;closePending=false;onOpenChanged.Invoke(false);}
        }
    }
}
