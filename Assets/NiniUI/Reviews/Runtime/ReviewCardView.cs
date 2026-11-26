using System;
using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Reviews
{
    public sealed class ReviewCardView:MonoBehaviour
    {
        public ReviewRecord Record {get;private set;}
        public InputField input;
        public BasicButtonInteraction replyButton,send,cancel;
        public float Height {get;private set;}
        public void Build(ReviewsPage page,ReviewRecord record,bool expanded,string draft,bool pending)
        {
            Record=record;var t=page.catalog;const float width=1050,bodyWidth=852;
            float bodyHeight=ReviewUi.Height(t,record.text,bodyWidth,22);float y=72;
            var bg=ReviewUi.Pic("Frame",transform,t.reviewCard,0,0,width,150);bg.type=Image.Type.Sliced;
            var avatar=ReviewUi.Pic("Avatar",transform,record.avatar,24,24,92,96);avatar.preserveAspect=true;avatar.rectTransform.pivot=new Vector2(.5f,.5f);avatar.rectTransform.anchoredPosition+=new Vector2(46,-48);
            ReviewUi.Text(t,"Customer",transform,record.customerName,140,23,150,35,25);
            ReviewUi.Text(t,"Score",transform,record.score+(record.score<0?" 负星":" 星"),299,23,115,35,24).color=record.score<0?new Color(.8f,.25f,.16f):new Color(.82f,.43f,.18f);
            for(int i=0;i<5;i++)
            {
                var star=ReviewUi.Pic("Star"+i,transform,t.star,416+i*25,26,22,24);
                star.color=i<Math.Abs(record.score)?(record.score<0?new Color(.83f,.27f,.18f):Color.white):new Color(.50f,.43f,.34f,.23f);
            }
            ReviewUi.Text(t,"GameTime",transform,"第"+record.day+"天 "+(record.minuteOfDay/60).ToString("00")+":"+(record.minuteOfDay%60).ToString("00"),569,28,240,30,19);
            ReviewUi.Text(t,"Body",transform,record.text,140,y,bodyWidth,bodyHeight+12,22);y+=bodyHeight+20;
            if(record.photo)
            {var photo=ReviewUi.Pic("ActualResultPhoto",transform,record.photo,140,y,250,156);photo.preserveAspect=true;y+=168;}
            replyButton=ReviewUi.Button(t,transform,"ReplyState",string.IsNullOrEmpty(record.reply)?"等待回复":"已回复",string.IsNullOrEmpty(record.reply)?t.waiting:t.replied,894,29,134,40,()=>page.ToggleReply(record.id));
            if(expanded)
            {
                if(!string.IsNullOrEmpty(record.reply))
                {
                    string response="老板回复："+record.reply;float h=ReviewUi.Height(t,response,bodyWidth,22);
                    ReviewUi.Text(t,"SavedReply",transform,response,140,y,bodyWidth,h+8,22).color=new Color(.31f,.48f,.4f);y+=h+24;
                    cancel=ReviewUi.Button(t,transform,"Collapse","收起",t.button,870,y,142,43,()=>page.ToggleReply(record.id));y+=58;
                }
                else
                {
                    input=ReviewUi.Input(t,transform,140,y,852,110,draft,v=>page.SetDraft(record.id,v));input.interactable=!pending;y+=120;
                    var count=ReviewUi.Text(t,"CharacterCount",transform,ReviewRules.VisibleCount(draft??"")+" / 100",140,y,225,38,19,TextAnchor.MiddleLeft);
                    input.onValueChanged.AddListener(v=>count.text=ReviewRules.VisibleCount(v.Trim())+" / 100");
                    send=ReviewUi.Button(t,transform,"Send",pending?"保存中…":"确认回复",t.button,656,y,176,44,()=>page.SendReply(record.id));
                    cancel=ReviewUi.Button(t,transform,"Cancel","取消",t.button,850,y,142,44,()=>page.ToggleReply(record.id));
                    send.Button.interactable=!pending;cancel.Button.interactable=!pending;y+=60;
                }
            }
            Height=Mathf.Max(152,y+20);bg.rectTransform.sizeDelta=new Vector2(width,Height);((RectTransform)transform).sizeDelta=new Vector2(width,Height);
        }
    }
}
