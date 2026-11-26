using System;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Reviews
{
    public sealed class ReviewChannelSwitch:MonoBehaviour
    {
        public RectTransform selection;
        public Button takeaway,dineIn;
        public float TargetX {get;private set;}
        Action<ReviewChannel> select;
        public void Bind(Action<ReviewChannel> onSelect)
        {
            select=onSelect;
            takeaway.onClick.AddListener(()=>KitchenAudioUi.Run(takeaway,"reviews.channel.takeaway",()=>select(ReviewChannel.Takeaway)));
            dineIn.onClick.AddListener(()=>KitchenAudioUi.Run(dineIn,"reviews.channel.dine-in",()=>select(ReviewChannel.DineIn)));
        }
        public void Show(ReviewChannel channel,bool immediate=false)
        {TargetX=channel==ReviewChannel.Takeaway?0:129;if(immediate)selection.anchoredPosition=new Vector2(TargetX,0);}
        void Update()
        {
            var target=new Vector2(TargetX,0);selection.anchoredPosition=Vector2.Lerp(selection.anchoredPosition,target,1-Mathf.Exp(-18*Time.unscaledDeltaTime));
            if((selection.anchoredPosition-target).sqrMagnitude<.0001f)selection.anchoredPosition=target;
        }
    }
}
