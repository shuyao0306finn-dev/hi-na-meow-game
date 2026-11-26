using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.RankingsPullTabs
{
    public sealed class RankRowView:MonoBehaviour
    {
        public RankedShop Record {get;private set;}
        public BasicHoverDisplay hover;
        public CenteredRankGraphic number;
        public RankFlip flip;
        public RectTransform badge,nameRect;
        public Text nameLabel,valueLabel;
        Image frame,badgeArt;
        RankingsCatalog theme;
        bool fixedPlayer;
        public float Height {get;private set;}
        public static float Diameter(string value)=>Mathf.Clamp(64+Mathf.Max(0,(value??"N").Length-3)*10,64,332);
        public static float RowHeight(string rank)=>Mathf.Max(87,Diameter(rank)+22);
        public void Build(RankingsCatalog catalog,float width,bool fixedPlayer=false)
        {
            theme=catalog;this.fixedPlayer=fixedPlayer;var rect=(RectTransform)transform;
            var hit=gameObject.AddComponent<Image>();hit.color=Color.clear;
            var visual=RankUi.Node("Visual",transform,width/2,43.5f,width,87);visual.pivot=new Vector2(.5f,.5f);
            frame=RankUi.Pic("Frame",visual,null,0,0,width,87);frame.type=Image.Type.Sliced;
            hover=gameObject.AddComponent<BasicHoverDisplay>();hover.visualTarget=visual;hover.CaptureOriginalScale();
            badge=RankUi.Node("RankBadge",visual,56,43.5f,64,64);badge.pivot=new Vector2(.5f,.5f);
            badgeArt=RankUi.Pic("BadgeArt",badge,null,0,0,64,64);badgeArt.rectTransform.anchorMin=Vector2.zero;badgeArt.rectTransform.anchorMax=Vector2.one;badgeArt.rectTransform.offsetMin=badgeArt.rectTransform.offsetMax=Vector2.zero;
            var circle=RankUi.Node("CircularClip",badge,32,32,54,54);circle.pivot=new Vector2(.5f,.5f);circle.gameObject.AddComponent<CircleMaskGraphic>().raycastTarget=false;
            var mask=circle.gameObject.AddComponent<Mask>();mask.showMaskGraphic=false;
            var text=RankUi.Node("RankNumber",circle,27,27,54,54);text.pivot=new Vector2(.5f,.5f);
            number=text.gameObject.AddComponent<CenteredRankGraphic>();number.font=theme.font;number.color=RankUi.Ink;number.raycastTarget=false;
            flip=text.gameObject.AddComponent<RankFlip>();flip.graphic=number;
            nameLabel=RankUi.Label(theme,"ShopName",visual,"",102,0,width-445,87,25);nameRect=nameLabel.rectTransform;
            valueLabel=RankUi.Label(theme,"Value",visual,"",width-355,0,327,87,23,TextAnchor.MiddleRight);valueLabel.color=new Color(.49f,.4f,.32f);
        }
        public void Apply(RankedShop data,RankBoard board,bool animated,string previous,System.Action<string> onDone)
        {
            Record=data;float width=((RectTransform)transform).rect.width;
            string sizingRank=data.rank;
            if(animated&&previous!=null&&previous.Length>sizingRank.Length)sizingRank=previous;
            if(animated&&flip.Busy&&number.Value!=null&&number.Value.Length>sizingRank.Length)sizingRank=number.Value;
            float diameter=Diameter(sizingRank);Height=RowHeight(sizingRank);
            var visual=hover.visualTarget;visual.anchoredPosition=new Vector2(width/2,-Height/2);visual.sizeDelta=new Vector2(width,Height);frame.rectTransform.sizeDelta=new Vector2(width,Height);
            ((RectTransform)transform).sizeDelta=new Vector2(width,Height);
            int.TryParse(data.rank,out var rank);
            frame.sprite=data.player&&fixedPlayer?theme.playerRow:rank==1?theme.goldRow:rank==2?theme.silverRow:rank==3?theme.bronzeRow:data.player?theme.playerRow:theme.goldRow;
            if(!data.player&&rank>3)frame.color=new Color(.97f,.97f,.95f);else frame.color=Color.white;
            badgeArt.sprite=data.player&&fixedPlayer?theme.playerBadge:rank==1?theme.goldBadge:rank==2?theme.silverBadge:rank==3?theme.bronzeBadge:theme.playerBadge;
            badge.sizeDelta=new Vector2(diameter,diameter);badge.anchoredPosition=new Vector2(25+diameter/2,-Height/2);
            var circle=(RectTransform)number.transform.parent;circle.anchoredPosition=new Vector2(diameter/2,-diameter/2);circle.sizeDelta=Vector2.one*(diameter*.84f);
            number.rectTransform.anchoredPosition=new Vector2(circle.sizeDelta.x/2,-circle.sizeDelta.y/2);number.rectTransform.sizeDelta=circle.sizeDelta;
            float x=diameter+45;nameRect.anchoredPosition=new Vector2(x,0);nameRect.sizeDelta=new Vector2(Mathf.Max(120,width-x-355),Height);
            nameLabel.text=data.name;nameLabel.resizeTextForBestFit=true;nameLabel.resizeTextMinSize=18;nameLabel.resizeTextMaxSize=25;
            valueLabel.rectTransform.sizeDelta=new Vector2(327,Height);valueLabel.text=(board==RankBoard.Affection?"累计满意度 ":"累计小鱼干 ")+data.value;
            valueLabel.resizeTextForBestFit=true;valueLabel.resizeTextMinSize=14;valueLabel.resizeTextMaxSize=23;
            if(animated)flip.Show(previous,data.rank,onDone);else{flip.Cancel();number.SetValue(data.rank);}
        }
    }
}
