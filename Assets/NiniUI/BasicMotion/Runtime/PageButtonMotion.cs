using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.BasicMotion
{
    // Explicit page-owned binding; never scans other pages or removes listeners.
    public static class PageButtonMotion
    {
        public static BasicButtonInteraction Bind(Button button,UnityAction activate)
        {
            var rect=(RectTransform)button.transform;
            var visual=new GameObject("MotionVisual",typeof(RectTransform),typeof(Image));
            var target=(RectTransform)visual.transform;target.SetParent(rect,false);
            target.anchorMin=target.anchorMax=target.pivot=Vector2.one*.5f;
            target.sizeDelta=rect.rect.size;target.anchoredPosition=rect.rect.center;
            var source=button.GetComponent<Image>();var image=visual.GetComponent<Image>();
            image.raycastTarget=false;
            if(source){image.sprite=source.sprite;image.color=source.color;image.material=source.material;image.type=source.type;image.preserveAspect=source.preserveAspect;image.fillCenter=source.fillCenter;image.fillMethod=source.fillMethod;image.fillAmount=source.fillAmount;image.fillOrigin=source.fillOrigin;image.fillClockwise=source.fillClockwise;source.color=Color.clear;}
            var children=new System.Collections.Generic.List<Transform>();for(int i=0;i<rect.childCount;i++)if(rect.GetChild(i)!=target)children.Add(rect.GetChild(i));
            foreach(var child in children)child.SetParent(target,false);
            button.targetGraphic=image;
            var effect=button.gameObject.AddComponent<BasicButtonInteraction>();
            effect.visualTarget=target;effect.CaptureOriginalScale();
            effect.onActivated.AddListener(activate);button.onClick.AddListener(effect.PlayAndInvoke);
            return effect;
        }
        public static BasicHoverDisplay Display(RectTransform target)
        {
            var graphic=target.GetComponent<Graphic>();if(graphic)graphic.raycastTarget=true;
            var effect=target.gameObject.AddComponent<BasicHoverDisplay>();effect.visualTarget=target;effect.CaptureOriginalScale();return effect;
        }
    }
}
