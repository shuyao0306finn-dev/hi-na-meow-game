using System;
using System.Collections.Generic;
using NiniUI.BasicMotion;
using MeowKitchen;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.RankingsPullTabs
{
    public sealed class RankingsPage:MonoBehaviour
    {
        public RankingsCatalog catalog;
        public RankBoard Board {get;private set;}=RankBoard.Affection;
        public bool IsOpen {get;private set;}
        public event Action<RankBoard,string> DisplayCompleted;
        public UnityEvent onBack=new UnityEvent();
        public BasicButtonInteraction affectionTab,moneyTab,back;
        public BasicHoverDisplay lockedTab;
        public RankRowView Mine {get;private set;}
        public IReadOnlyList<RankRowView> Rows=>rows;
        public ScrollRect scroll;
        public IRankingsData Model {get;private set;}
        public int RenderCount {get;private set;}
        readonly List<RankRowView> rows=new List<RankRowView>();
        RectTransform viewport,content;
        Text affectionCaption,moneyCaption;
        bool built;
        public void Open(IRankingsData model)
        {
            // The host keeps unused pages inactive; activate before creating child
            // controls so their Awake bindings exist when tabs are configured.
            gameObject.SetActive(true);
            EnsureBuilt();Mine.flip.Cancel();Unbind();Model=model;Model.Changed+=Refresh;Board=RankBoard.Affection;
            IsOpen=true;gameObject.SetActive(true);Refresh();scroll.verticalNormalizedPosition=1;
        }
        public void Switch(RankBoard board)
        {
            if(!IsOpen||Board==board)return;Mine.flip.Cancel();Board=board;Refresh();scroll.StopMovement();scroll.verticalNormalizedPosition=1;
        }
        public void Close(){IsOpen=false;Mine?.flip.Cancel();Unbind();gameObject.SetActive(false);}
        public void Back(){Close();onBack.Invoke();}
        void Unbind(){if(Model!=null)Model.Changed-=Refresh;}
        void OnDisable(){IsOpen=false;Mine?.flip.Cancel();Unbind();}
        void OnDestroy(){Unbind();}
        void Refresh()
        {
            if(!IsOpen)return;RenderCount++;var board=Board;float offset=content.anchoredPosition.y;
            var mine=Model.PlayerRow(board);
            Mine.Apply(mine,board,true,Model.LastDisplayed(board),rank=>
            {
                if(IsOpen&&Board==board){if(Model.RememberDisplayed(board,rank))DisplayCompleted?.Invoke(board,rank);Refresh();}
            });
            // Accommodate both old and new strings during the flip, then shrink only on completion.
            float mineY=Mathf.Min(757,910-Mine.Height);((RectTransform)Mine.transform).anchoredPosition=new Vector2(425,-mineY);
            viewport.sizeDelta=new Vector2(1100,Mathf.Max(68,mineY-479));
            RankUi.Clear(content);rows.Clear();float y=6;
            foreach(var item in Model.TopTen(board))
            {
                var node=RankUi.Node("Shop_"+item.id,content,32,y,1036,87);var row=node.gameObject.AddComponent<RankRowView>();row.Build(catalog,1036);row.Apply(item,board,false,null,null);rows.Add(row);y+=row.Height+4;
            }
            content.sizeDelta=new Vector2(1100,y+6);Canvas.ForceUpdateCanvases();content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,Mathf.Max(0,content.rect.height-viewport.rect.height)));
            PullFrame(affectionTab,Board==RankBoard.Affection);
            PullFrame(moneyTab,Board==RankBoard.Money);
        }
        void EnsureBuilt()
        {
            if(built)return;built=true;var root=(RectTransform)transform;
            var blocker=RankUi.Pic("InputBlocker",root,null,0,0,1920,1080,true);blocker.color=Color.clear;
            RankUi.Pic("Shell",root,catalog.shell,370,81,1185,941);RankUi.Pic("Title",root,catalog.title,510,137,208,67);RankUi.Pic("Cat",root,catalog.cat,1129,8,380,234);
            back=RankUi.Button(catalog,root,"Back",catalog.back,429,134,65,70,Back);
            affectionTab=RankUi.Button(catalog,root,"AffectionTab",catalog.affectionTab,429,247,352,130,()=>Switch(RankBoard.Affection));
            RankUi.Pic("Icon",affectionTab.visualTarget,catalog.affectionIcon,22,24,100,101);affectionCaption=RankUi.Label(catalog,"Caption",affectionTab.visualTarget,"满意度大赛",125,22,220,92,34);
            CenterCaption(affectionCaption);
            ConfigureTab(affectionTab,RankBoard.Affection);
            moneyTab=RankUi.Button(catalog,root,"MoneyTab",catalog.moneyTab,793,247,355,130,()=>Switch(RankBoard.Money));
            RankUi.Pic("Icon",moneyTab.visualTarget,catalog.moneyIcon,14,24,111,101);moneyCaption=RankUi.Label(catalog,"Caption",moneyTab.visualTarget,"大富豪大赛",140,22,207,92,34);
            CenterCaption(moneyCaption);
            ConfigureTab(moneyTab,RankBoard.Money);
            var locked=RankUi.Pic("LockedTab",root,catalog.lockedTab,1166,247,325,130,true);
            var visual=RankUi.Node("Visual",locked.transform,162.5f,65,325,130);visual.pivot=new Vector2(.5f,.5f);
            // Keep a fixed hit region and scale the visual child only.
            locked.color=Color.clear;RankUi.Pic("Frame",visual,catalog.lockedTab,0,0,325,130);
            RankUi.Label(catalog,"Caption",visual,"尚未解锁～",0,0,325,130,33,TextAnchor.MiddleCenter).color=new Color(.3f,.61f,.56f);
            lockedTab=locked.gameObject.AddComponent<BasicHoverDisplay>();lockedTab.visualTarget=visual;lockedTab.hoverMultiplier=1;lockedTab.CaptureOriginalScale();
            RankUi.Label(catalog,"Section",root,"大赛排行榜",440,408,500,52,36);
            viewport=RankUi.Node("Viewport",root,408,461,1100,278);viewport.gameObject.AddComponent<RectMask2D>();var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            content=RankUi.Node("Content",viewport,0,0,1100,1000);scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=35;
            var player=RankUi.Node("PlayerFixed",root,425,757,1062,91);Mine=player.gameObject.AddComponent<RankRowView>();Mine.Build(catalog,1062,true);
            RankUi.Label(catalog,"Footer",root,"榜单每日更新～快去接单提升排名吧喵",600,945,720,44,20,TextAnchor.MiddleCenter);
        }
        static void CenterCaption(Text text)
        {
            var rect=text.rectTransform;rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition+=new Vector2(rect.sizeDelta.x/2,-rect.sizeDelta.y/2);text.alignment=TextAnchor.MiddleCenter;
        }
        void ConfigureTab(BasicButtonInteraction tab,RankBoard board)
        {
            tab.enabled=false;tab.Button.onClick.RemoveAllListeners();
            tab.Button.onClick.AddListener(()=>KitchenAudioUi.Run(tab.Button,"ranking.tab."+board,()=>Switch(board)));
            tab.visualTarget.GetComponent<Image>().type=Image.Type.Sliced;
        }
        static void PullFrame(BasicButtonInteraction tab,bool selected)
        {
            var rect=tab.visualTarget;float extra=selected?40:0;
            rect.sizeDelta=new Vector2(rect.sizeDelta.x,130+extra);
            rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-65+extra/2);
            rect.localScale=Vector3.one;rect.GetComponent<Image>().color=Color.white;
        }
    }
}
