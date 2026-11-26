using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.NewItems
{
    public sealed class NewItemsPage : MonoBehaviour
    {
        public NewItemsCatalog catalog;
        public NewItemCard cardPrefab;
        public RectTransform content,viewport;
        public ScrollRect scroll;
        public Text feedback;
        public GameObject downHint;
        public UnityEvent onBack = new UnityEvent();
        public event Action<LearnRequest> LearnRequested;
        public bool IsOpen {get;private set;}
        public IReadOnlyList<NewItemCard> Cards => cards;
        public IReadOnlyCollection<string> Learned => learned;
        readonly List<NewItemCard> cards=new List<NewItemCard>();
        readonly HashSet<string> learned=new HashSet<string>(),eligible=new HashSet<string>();
        readonly Dictionary<string,NewItemCard> pending=new Dictionary<string,NewItemCard>();
        public string LastFeedback => feedback ? feedback.text : "";
        void Awake() {scroll.onValueChanged.AddListener(_=>UpdateHint());}
        public void Open(IEnumerable<string> learnedKeys,IEnumerable<string> eligibleKeys)
        {
            catalog.Validate();gameObject.SetActive(true);IsOpen=true;
            pending.Clear();Replace(learned,learnedKeys);Replace(eligible,eligibleKeys);
            BuildCards();scroll.StopMovement();scroll.verticalNormalizedPosition=1;ShowFeedback("");UpdateHint();
        }
        static void Replace(HashSet<string> destination,IEnumerable<string> values)
        {destination.Clear();if(values!=null)foreach(var key in values)destination.Add(key);}
        public void SetEligible(IEnumerable<string> values) {Replace(eligible,values);}
        public void RequestLearn(NewItemCard card)
        {
            if(!IsOpen || !cards.Contains(card) || learned.Contains(card.Definition.key) || card.Pending) return;
            if(string.IsNullOrWhiteSpace(card.Definition.unlockSource) || !eligible.Contains(card.Definition.key))
            {ShowFeedback("还没到学习的时候喵，跟着大锤的引导来吧！");return;}
            if(LearnRequested==null) {ShowFeedback("暂时无法学习，请稍后再试喵。");return;}
            var request=new LearnRequest(card.Definition.key,card.Definition.unlockSource);
            pending.Add(request.RequestId,card);card.SetPending(true);ShowFeedback("");
            try {LearnRequested.Invoke(request);}
            catch(Exception exception) {Resolve(request.RequestId,false,"暂时无法学习，请稍后再试喵。");Debug.LogException(exception);}
        }
        // Call only after the main program has atomically saved the learned key.
        // Closing the page cancels requests; late or duplicate responses have no effect.
        public bool Resolve(string requestId,bool success,string reason="")
        {
            if(!IsOpen || requestId==null || !pending.TryGetValue(requestId,out var card)) return false;
            pending.Remove(requestId);card.SetPending(false);
            if(success) {learned.Add(card.Definition.key);eligible.Remove(card.Definition.key);card.SetKnown(true,true);}
            else ShowFeedback(string.IsNullOrWhiteSpace(reason)?"这次没有学会，请再试一次喵。":reason);
            return true;
        }
        public void RefreshLearned(IEnumerable<string> keys)
        {
            pending.Clear();Replace(learned,keys);
            foreach(var card in cards)card.SetKnown(learned.Contains(card.Definition.key),false);
        }
        public void Back() {Close();onBack.Invoke();}
        public void Close() {IsOpen=false;pending.Clear();gameObject.SetActive(false);}
        void OnDisable() {IsOpen=false;pending.Clear();}
        public void ShowFeedback(string value) {if(feedback)feedback.text=value;}
        void BuildCards()
        {
            foreach(var card in cards) {card.gameObject.SetActive(false);Destroy(card.gameObject);}cards.Clear();
            var definitions=catalog.items.OrderBy(item=>item.sortOrder).ThenBy(item=>item.key,StringComparer.Ordinal).ToList();
            float width=(viewport.rect.width-44)/2, y=12;
            for(int i=0;i<definitions.Count;i+=2)
            {
                float height=170;
                for(int j=i;j<Mathf.Min(i+2,definitions.Count);j++)
                {
                    var sample=cardPrefab.description;
                    var settings=sample.GetGenerationSettings(new Vector2(width-164,0));
                    float textHeight=new TextGenerator().GetPreferredHeight(definitions[j].description,settings)/sample.pixelsPerUnit;
                    height=Mathf.Max(height,textHeight+112);
                }
                for(int j=i;j<Mathf.Min(i+2,definitions.Count);j++)
                {
                    var card=Instantiate(cardPrefab,content);card.name="Item_"+definitions[j].key;
                    var rect=(RectTransform)card.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
                    rect.sizeDelta=new Vector2(width,height);rect.anchoredPosition=new Vector2(12+(j-i)*(width+20),-y);
                    card.Bind(this,definitions[j],learned.Contains(definitions[j].key));cards.Add(card);
                }
                y+=height+22;
            }
            content.sizeDelta=new Vector2(0,Mathf.Max(viewport.rect.height,y));Canvas.ForceUpdateCanvases();
        }
        void UpdateHint()
        {if(downHint)downHint.SetActive(IsOpen&&content.rect.height>viewport.rect.height+1&&scroll.verticalNormalizedPosition>.015f);}
    }
}
