using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    [RequireComponent(typeof(Button))]
    public sealed class FreezerButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public float hoverScale=1.06f, clickAmplitude=.06f, clickSeconds=.22f;
        public bool Hovered {get;private set;}
        public bool Playing {get;private set;}
        public UnityEngine.Events.UnityEvent onBlockedClick=new UnityEngine.Events.UnityEvent();
        Button button;
        void Awake(){button=GetComponent<Button>();}
        public void OnPointerEnter(PointerEventData e){Hovered=true;}
        public void OnPointerExit(PointerEventData e){Hovered=false;}
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left&&!button.interactable&&!Playing)
                Press(()=>onBlockedClick.Invoke());
        }
        void Update()
        {
            if(Playing)return;
            float target=Hovered?hoverScale:1;
            transform.localScale=Vector3.one*Mathf.Lerp(transform.localScale.x,target,1-Mathf.Exp(-Time.unscaledDeltaTime*22));
        }
        public void Press(Action completed)
        {
            if(!isActiveAndEnabled||Playing)return;
            StartCoroutine(Bounce(completed));
        }
        IEnumerator Bounce(Action completed)
        {
            Playing=true; float elapsed=0,start=Hovered?hoverScale:1;
            while(elapsed<clickSeconds){elapsed+=Time.unscaledDeltaTime;transform.localScale=Vector3.one*(start+clickAmplitude*Mathf.Sin(Mathf.Clamp01(elapsed/clickSeconds)*Mathf.PI));yield return null;}
            Playing=false;transform.localScale=Vector3.one;completed?.Invoke();
        }
        void OnDisable(){StopAllCoroutines();Playing=false;Hovered=false;transform.localScale=Vector3.one;}
    }
}
