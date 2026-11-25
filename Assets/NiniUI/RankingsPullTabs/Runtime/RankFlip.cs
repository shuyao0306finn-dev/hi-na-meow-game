using System;
using UnityEngine;

namespace NiniUI.RankingsPullTabs
{
    public sealed class RankFlip:MonoBehaviour
    {
        public CenteredRankGraphic graphic;
        public float duration=.6f;
        public bool Busy {get;private set;}
        public string Target {get;private set;}
        public int CompletedAnimations {get;private set;}
        string from;
        float elapsed;
        Action<string> completed;
        public void Show(string previous,string target,Action<string> onComplete)
        {
            if(Busy&&Target==target)return;
            if(!Busy&&graphic.Value==target&&previous==target)return;
            from=Busy?graphic.Value:previous;Target=target;completed=onComplete;elapsed=0;
            Busy=from!=target;
            graphic.SetValue(Busy?from:target);graphic.rectTransform.localScale=Vector3.one;
        }
        void Update()
        {
            if(!Busy)return;elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/Mathf.Max(.01f,duration));
            graphic.SetValue(t<.5f?from:Target);
            // The whole mesh compresses around its centered ink box, never around its first digit.
            graphic.rectTransform.localScale=new Vector3(1,Mathf.Abs(Mathf.Cos(t*Mathf.PI)),1);
            if(t>=1)
            {
                Busy=false;graphic.rectTransform.localScale=Vector3.one;graphic.SetValue(Target);CompletedAnimations++;
                var action=completed;completed=null;action?.Invoke(Target);
            }
        }
        public void Cancel(){Busy=false;completed=null;if(graphic)graphic.rectTransform.localScale=Vector3.one;}
        void OnDisable(){Cancel();}
    }
}
