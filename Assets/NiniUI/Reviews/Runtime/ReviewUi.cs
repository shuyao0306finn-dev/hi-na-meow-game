using System;
using NiniUI.BasicMotion;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Reviews
{
    public static class ReviewUi
    {
        public static readonly Color Ink=new Color(.27f,.20f,.15f);
        public static RectTransform Node(string name,Transform parent,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        public static Image Pic(string name,Transform parent,Sprite sprite,float x,float y,float w,float h,bool hit=false)
        {var image=Node(name,parent,x,y,w,h).gameObject.AddComponent<Image>();image.sprite=sprite;image.raycastTarget=hit;return image;}
        public static Text Text(ReviewCatalog theme,string name,Transform parent,string value,float x,float y,float w,float h,int size,TextAnchor anchor=TextAnchor.UpperLeft)
        {
            var t=Node(name,parent,x,y,w,h).gameObject.AddComponent<Text>();t.font=theme.font;t.fontSize=size;t.text=value;t.alignment=anchor;
            t.color=Ink;t.raycastTarget=false;t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
        }
        public static BasicButtonInteraction Button(ReviewCatalog theme,Transform parent,string name,string caption,Sprite frame,float x,float y,float w,float h,Action action)
        {
            var hit=Pic(name,parent,null,x,y,w,h,true);hit.color=Color.clear;
            var visual=Pic("Visual",hit.transform,frame,w/2,h/2,w,h);visual.rectTransform.pivot=new Vector2(.5f,.5f);
            if(frame==theme.button||frame==theme.reviewCard){visual.type=Image.Type.Sliced;}
            if(!string.IsNullOrEmpty(caption))
            {
                var label=Text(theme,"Caption",visual.transform,caption,0,0,w,h,22,TextAnchor.MiddleCenter);
                if(frame==theme.waiting||frame==theme.replied)label.color=Color.white;
            }
            var button=hit.gameObject.AddComponent<Button>();button.transition=Selectable.Transition.None;button.targetGraphic=visual;
            var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            var motion=hit.gameObject.AddComponent<BasicButtonInteraction>();motion.visualTarget=visual.rectTransform;motion.CaptureOriginalScale();motion.disabledFeedback=false;
            button.onClick.AddListener(motion.PlayAndInvoke);
            motion.onActivated.AddListener(()=>{action?.Invoke();KitchenAudioUi.PlayAccepted(button,"reviews."+name);});
            return motion;
        }
        public static float Height(ReviewCatalog theme,string text,float width,int size)
        {
            var settings=new TextGenerationSettings{font=theme.font,fontSize=size,lineSpacing=1,scaleFactor=1,resizeTextForBestFit=false,fontStyle=FontStyle.Normal,textAnchor=TextAnchor.UpperLeft,generationExtents=new Vector2(width,0),horizontalOverflow=HorizontalWrapMode.Wrap,verticalOverflow=VerticalWrapMode.Overflow,richText=false};
            return Mathf.Ceil(new TextGenerator().GetPreferredHeight(text??"",settings));
        }
        public static InputField Input(ReviewCatalog theme,Transform parent,float x,float y,float w,float h,string value,Action<string> changed)
        {
            var image=Pic("ReplyInput",parent,null,x,y,w,h,true);image.color=new Color(1,.98f,.93f);
            var input=image.gameObject.AddComponent<InputField>();input.lineType=InputField.LineType.MultiLineNewline;input.characterLimit=0;
            input.textComponent=Text(theme,"Text",image.transform,"",12,10,w-24,h-20,22);input.textComponent.verticalOverflow=VerticalWrapMode.Truncate;
            input.placeholder=Text(theme,"Placeholder",image.transform,"写点想对客人说的话吧喵。",12,10,w-24,h-20,22);input.placeholder.color=new Color(.55f,.5f,.43f);
            input.text=value??"";input.onValueChanged.AddListener(v=>changed(v));return input;
        }
        public static void Clear(Transform parent){foreach(Transform child in parent){child.gameObject.SetActive(false);UnityEngine.Object.Destroy(child.gameObject);}}
    }
}
