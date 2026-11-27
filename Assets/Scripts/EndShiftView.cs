using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>Closing controls reuse the delivered tutorial art. All closing
    /// messages and the ledger are presented by Wang Dachui, never the old A2 panels.</summary>
    [DefaultExecutionOrder(2400)]
    public class EndShiftView : MonoBehaviour
    {
        public const string RootName="收工入口";
        public const string FormalPageNodeName="Retired A2 end page";
        public KitchenGame Owner {get;private set;}
        public bool PresentationReady=>Owner&&Owner.artistTutorial;
        public IReadOnlyList<string> DeliveryIssues=>System.Array.Empty<string>();
        public bool FormalPageInstalled=>false;
        public bool IsVisible {get;private set;}
        public DayPhase VisiblePhase {get;private set;}
        public RectTransform Frame=>action?(RectTransform)action.transform:null;
        public Canvas Canvas {get;private set;}
        public CanvasScaler Scaler {get;private set;}
        internal Button ActionButton=>action;
        internal Button LedgerButton=>ledger;
        internal Button ExploreButton=>explore;
        internal Button ReturnButton=>returnToOptions;
        Button action,ledger,explore,returnToOptions;
        Text label;

        public void Bind(KitchenGame owner,Canvas canvas,CanvasScaler scaler,GameObject retiredPrefab=null)
        {
            if(Owner&&Owner!=owner)return;
            Owner=owner;Canvas=canvas;Scaler=scaler;
            if(!owner.artistTutorial)return;
            var root=(RectTransform)transform;root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            // Reuse the hand-drawn confirmation button, including its transparent edges.
            action=Instantiate(owner.artistTutorial.Adapter.page.skipConfirmButton,transform,false);
            action.name="收工操作 · 王大锤原生素材";action.gameObject.SetActive(false);
            action.onClick=new Button.ButtonClickedEvent();action.onClick.AddListener(Act);
            label=action.GetComponentInChildren<Text>(true);
            ledger=Instantiate(action,transform,false);ledger.name="今日账本 · 王大锤原生素材";
            ledger.GetComponentInChildren<Text>(true).text="今日账本";
            ledger.onClick=new Button.ButtonClickedEvent();ledger.onClick.AddListener(()=>KitchenAudioUi.Run(ledger,"end.ledger",()=>{Owner.ReopenDayLedger();Owner.artistTutorial.Sync();Refresh();}));
            explore=Instantiate(action,transform,false);explore.name="留店逛逛 · 王大锤原生素材";explore.GetComponentInChildren<Text>(true).text="留店逛逛";
            explore.onClick=new Button.ButtonClickedEvent();explore.onClick.AddListener(()=>{if(Owner.ExploreAfterClosing())Refresh();});
            returnToOptions=Instantiate(action,transform,false);returnToOptions.name="返回收工选项";returnToOptions.GetComponentInChildren<Text>(true).text="收工选项 [Esc]";
            returnToOptions.onClick=new Button.ButtonClickedEvent();returnToOptions.onClick.AddListener(()=>{if(Owner.ReturnToClosingOptions())Refresh();});
            Refresh();
        }
        void Act()
        {
            if(!KitchenAudioUi.CanAccept(action))return;
            if(Owner.CurrentDayPhase==DayPhase.EndOptions)Owner.CloseDayLedger();
            else if(Owner.CurrentDayPhase==DayPhase.Closing)Owner.TryStartNextDay();
            KitchenAudioUi.PlayAccepted(action,"end.action");
            Owner.artistTutorial.Sync();Refresh();
        }
        void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(!Owner||!action)return;
            VisiblePhase=Owner.CurrentDayPhase;
            bool summary=VisiblePhase==DayPhase.EndOptions,closing=VisiblePhase==DayPhase.Closing;
            bool clear=Owner.started&&!Owner.tablet.IsOpen&&!Owner.menuOpen&&!Owner.ColdStorageOpen&&!Owner.CookbookOpen;
            IsVisible=(summary&&Owner.PendingBusinessNotice==null||closing)&&clear&&!Owner.ClosingExploring;
            action.gameObject.SetActive(IsVisible);ledger.gameObject.SetActive(IsVisible&&closing);explore.gameObject.SetActive(IsVisible&&closing);
            returnToOptions.gameObject.SetActive(clear&&Owner.ClosingExploring);
            float scale=Mathf.Min(((RectTransform)Canvas.transform).rect.width/1920f,((RectTransform)Canvas.transform).rect.height/1080f);
            var returnRect=(RectTransform)returnToOptions.transform;returnRect.anchorMin=returnRect.anchorMax=returnRect.pivot=new Vector2(.5f,1);returnRect.sizeDelta=new Vector2(270,64);returnRect.localScale=Vector3.one*scale;returnRect.anchoredPosition=new Vector2(0,-20)*scale;
            if(!IsVisible)return;
            label.text=summary?"关闭日结":"开始下一天";
            action.interactable=summary?!Owner.BusinessSaveBlocked:Owner.CanStartNextBusinessDay;
            var rect=(RectTransform)action.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,0);
            rect.localScale=Vector3.one*scale;rect.sizeDelta=new Vector2(240,64);
            var panel=Owner.artistTutorial.DialogueFrame;
            var corners=new Vector3[4];panel.GetWorldCorners(corners);var top=transform.InverseTransformPoint((corners[1]+corners[2])*.5f);
            rect.localPosition=top+new Vector3(closing?264*scale:0,16*scale,0);
            var ledgerRect=(RectTransform)ledger.transform;ledgerRect.anchorMin=ledgerRect.anchorMax=ledgerRect.pivot=new Vector2(.5f,0);
            ledgerRect.localScale=rect.localScale;ledgerRect.sizeDelta=rect.sizeDelta;ledgerRect.localPosition=top+new Vector3(-264*scale,16*scale,0);
            var exploreRect=(RectTransform)explore.transform;exploreRect.anchorMin=exploreRect.anchorMax=exploreRect.pivot=new Vector2(.5f,0);exploreRect.sizeDelta=rect.sizeDelta;exploreRect.localScale=rect.localScale;exploreRect.localPosition=top+new Vector3(0,16*scale,0);
            transform.SetAsLastSibling();
        }
    }
}
