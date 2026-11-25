using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.BakingTimer
{
    public enum BakingStage { Spreading, Bubbling, Cooked, Burnt, Fire }
    [Serializable] public struct BakingTimerSnapshot
    {
        public string panId;
        public bool visible,paused;
        public float elapsedSeconds,displayDuration;
        public BakingStage stage;
    }
    public sealed class BakingTimerView : MonoBehaviour
    {
        public Text title,timeText,stateText;
        public HandDrawnGauge gauge,statePill;
        public HandDrawnGauge[] stagePills;
        public Text[] stageLabels;
        public Image[] stageIcons;
        public RectTransform paw;
        public RectTransform[] thresholdTicks;
        public CanvasGroup content;
        [Min(0)] public float visualCatchupSeconds=.09f;
        public bool reducedMotion;
        public BakingTimerSnapshot Current {get;private set;}
        public float DisplayedProgress {get;private set;}
        public float TargetProgress {get;private set;}
        public bool IsVisible => content && content.alpha>0;
        public bool WantsVisible => initialized&&Current.visible&&Current.elapsedSeconds<BakingTiming.FireSeconds;
        readonly Color ink=new Color32(77,52,31,255);
        static readonly Color[] StateColors={new Color32(128,181,155,255),new Color32(230,168,75,255),new Color32(167,121,85,255),new Color32(217,110,86,255)};
        static readonly string[] Names={"摊匀","冒泡","熟了","焦了","燃火"};
        string previousId;bool initialized;float stageAge;
        void Awake(){if(content){content.blocksRaycasts=false;content.interactable=false;} }
        public void Apply(BakingTimerSnapshot value,bool immediate=false)
        {
            value.elapsedSeconds=BakingTiming.Clean(value.elapsedSeconds);
            // Legacy snapshot fields remain source-compatible; the confirmed timing supersedes them.
            value.displayDuration=BakingTiming.FireSeconds;value.stage=BakingTiming.StageAt(value.elapsedSeconds);
            bool reset=!initialized||value.panId!=previousId||!Current.visible||value.elapsedSeconds<Current.elapsedSeconds;
            bool changed=!initialized||value.stage!=Current.stage;
            Current=value;previousId=value.panId;initialized=true;
            TargetProgress=value.displayDuration>0?Mathf.Clamp01(value.elapsedSeconds/value.displayDuration):0;
            if(immediate||reset||reducedMotion||value.paused||value.stage==BakingStage.Fire)DisplayedProgress=TargetProgress;
            if(changed)stageAge=0;
            content.alpha=WantsVisible?1:0;content.blocksRaycasts=false;content.interactable=false;
            title.text="烙饼中";stateText.text=Names[(int)value.stage];
            timeText.text=value.elapsedSeconds.ToString("0.0",CultureInfo.InvariantCulture)+" / "+value.displayDuration.ToString("0.#",CultureInfo.InvariantCulture)+" 秒";
            Render();
        }
        void Update()
        {
            if(!WantsVisible||Current.paused)return;
            stageAge+=Time.unscaledDeltaTime;
            if(reducedMotion||visualCatchupSeconds<=0)DisplayedProgress=TargetProgress;
            else DisplayedProgress=Mathf.MoveTowards(DisplayedProgress,TargetProgress,Time.unscaledDeltaTime/visualCatchupSeconds);
            Render();
        }
        void Render()
        {
            int active=(int)Current.stage-1;Color currentColor=StateColors[Mathf.Max(0,active)];
            gauge.progress=DisplayedProgress;gauge.fill=currentColor;gauge.Refresh();
            statePill.ink=currentColor;statePill.Refresh();
            // Paw follows the same displayed ratio as the fill; never leaves the fixed outline.
            float w=gauge.rectTransform.rect.width;
            paw.anchoredPosition=new Vector2(gauge.rectTransform.anchoredPosition.x+Mathf.Clamp(w*DisplayedProgress,12,w-12),gauge.rectTransform.anchoredPosition.y-gauge.rectTransform.rect.height/2);
            for(int i=0;i<stageLabels.Length;i++)
            {
                bool selected=i==active;
                stageLabels[i].color=selected?ink:new Color(ink.r,ink.g,ink.b,.8f);
                stagePills[i].color=selected?Color.white:Color.clear;
                stagePills[i].ink=StateColors[i];stagePills[i].Refresh();
                stageIcons[i].color=selected?Color.white:new Color(1,1,1,.8f);
                float pop=selected&&!reducedMotion&&!Current.paused&&stageAge<.24f?1+.075f*Mathf.Sin(stageAge/.24f*Mathf.PI):1;
                stageIcons[i].rectTransform.localScale=Vector3.one*pop;
            }
        }
        void OnDisable(){if(stageIcons!=null)foreach(var image in stageIcons)if(image)image.rectTransform.localScale=Vector3.one;}
    }
}
