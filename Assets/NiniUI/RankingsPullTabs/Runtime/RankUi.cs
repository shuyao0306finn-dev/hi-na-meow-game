using System;
using NiniUI.BasicMotion;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.RankingsPullTabs
{
    public static class RankUi
    {
        public static Color Ink=new Color(.27f,.20f,.15f);
        public static RectTransform Node(string name,Transform parent,float x,float y,float w,float h)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);return rect;
        }
        public static Image Pic(string name,Transform parent,Sprite art,float x,float y,float w,float h,bool hit=false)
        {var image=Node(name,parent,x,y,w,h).gameObject.AddComponent<Image>();image.sprite=art;image.raycastTarget=hit;return image;}
        public static Text Label(RankingsCatalog art,string name,Transform parent,string value,float x,float y,float w,float h,int size,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var text=Node(name,parent,x,y,w,h).gameObject.AddComponent<Text>();text.font=art.font;text.fontSize=size;text.text=value;text.color=Ink;text.raycastTarget=false;text.alignment=align;
            text.supportRichText=false;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;return text;
        }
        public static BasicButtonInteraction Button(RankingsCatalog art,Transform parent,string name,Sprite sprite,float x,float y,float w,float h,Action action)
        {
            var hit=Pic(name,parent,null,x,y,w,h,true);hit.color=Color.clear;
            var visual=Pic("Visual",hit.transform,sprite,w/2,h/2,w,h);visual.rectTransform.pivot=new Vector2(.5f,.5f);
            var button=hit.gameObject.AddComponent<Button>();button.targetGraphic=visual;button.transition=Selectable.Transition.None;var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            var motion=hit.gameObject.AddComponent<BasicButtonInteraction>();motion.visualTarget=visual.rectTransform;motion.CaptureOriginalScale();motion.disabledFeedback=false;
            button.onClick.AddListener(motion.PlayAndInvoke);
            motion.onActivated.AddListener(()=>{action?.Invoke();KitchenAudioUi.PlayAccepted(button,"ranking."+name);});
            return motion;
        }
        public static void Clear(Transform parent){foreach(Transform t in parent){t.gameObject.SetActive(false);UnityEngine.Object.Destroy(t.gameObject);}}
    }
}
