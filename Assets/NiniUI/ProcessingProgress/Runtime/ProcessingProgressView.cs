using System;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.ProcessingProgress
{
    [Serializable] public struct ProcessingProgressSnapshot
    {
        public string operationId;
        public float elapsedSeconds;
        public bool visible,paused;
    }
    // Read-only presentation. Processing and its completion remain owned by gameplay.
    public sealed class ProcessingProgressView:MonoBehaviour
    {
        public const float DurationSeconds=2;
        public ProcessingTrackGraphic track;
        public Image catHead;
        public CanvasGroup content;
        public ProcessingProgressSnapshot Current {get;private set;}
        public float Progress {get;private set;}
        public bool IsComplete=>Current.elapsedSeconds>=DurationSeconds;
        public bool IsVisible=>content&&content.alpha>0;
        void Awake(){if(content){content.alpha=0;content.blocksRaycasts=false;content.interactable=false;}}
        public void Apply(ProcessingProgressSnapshot data)
        {
            data.elapsedSeconds=Clean(data.elapsedSeconds);
            Current=data;Progress=Mathf.Clamp01(data.elapsedSeconds/DurationSeconds);
            track.SetProgress(Progress);
            content.alpha=data.visible&&!IsComplete?1:0;
            content.blocksRaycasts=false;content.interactable=false;
        }
        public void ApplySeconds(string operationId,float elapsedSeconds,bool visible=true,bool paused=false)
        {Apply(new ProcessingProgressSnapshot{operationId=operationId,elapsedSeconds=elapsedSeconds,visible=visible,paused=paused});}
        public void ApplyNormalized(string operationId,float normalizedProgress,bool visible=true,bool paused=false)
        {ApplySeconds(operationId,Clean(normalizedProgress)*DurationSeconds,visible,paused);}
        public void Hide(){var data=Current;data.visible=false;Apply(data);}
        static float Clean(float value)=>float.IsNaN(value)||float.IsInfinity(value)||value<0?0:value;
        void OnDisable(){if(content)content.alpha=0;}
    }
}
