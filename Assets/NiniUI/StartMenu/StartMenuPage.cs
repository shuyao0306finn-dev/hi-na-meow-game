using System.Linq;
using NiniUI.BasicMotion;
using MeowKitchen;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.StartMenu
{
    public sealed class StartMenuPage:MonoBehaviour
    {
        public Button openBusinessButton,settingsButton;
        public Image backgroundImage;
        public Font font;
        public UnityEvent onOpenBusinessRequested=new UnityEvent(),onSettingsRequested=new UnityEvent();
        public UnityEvent onRecipeRequested=new UnityEvent(),onQuitRequested=new UnityEvent();
        public Button RecipeButton {get;private set;}
        public Button QuitButton {get;private set;}
        public Text RecipeStatus {get;private set;}
        public Text RecipeCaption {get;private set;}
        public BasicButtonInteraction[] Effects {get;private set;}
        public bool IsAnimating=>Effects!=null&&Effects.Any(e=>e.Busy);
        public float LastPeak {get;private set;}=1;
        public int CompletedClicks {get;private set;}
        void Awake()
        {
            SeparateFooterArtwork();
            RecipeButton=Extra("RecipeButton","Recipe",new Vector2(-660,-468),new Vector2(200,80));
            QuitButton=Extra("QuitButton",null,new Vector2(-460,-468),new Vector2(200,80));
            var art=transform.Find("OriginalArt").GetComponent<Image>();
            QuitButton.GetComponent<Image>().sprite=Sprite.Create(art.sprite.texture,new Rect(400,32,200,80),Vector2.one*.5f,100);
            RecipeCaption=Label("菜谱",RecipeButton.transform,new Vector2(0,0),new Vector2(160,60),34);
            // Match the native footer lettering: light interior, thin brown edge
            // and the same visible letter height, while retaining the ZCOOL face.
            RecipeCaption.color=new Color32(235,232,223,255);
            var outline=RecipeCaption.gameObject.AddComponent<Outline>();
            outline.effectColor=new Color32(69,50,38,255);
            outline.effectDistance=new Vector2(.8f,-.8f);
            RecipeStatus=Label("",transform,new Vector2(0,-370),new Vector2(900,50),24);
            onRecipeRequested.AddListener(()=>RecipeStatus.text="菜谱入口已准备好，页面稍后接入喵。");
            Effects=new[]{Bind(openBusinessButton,onOpenBusinessRequested),Bind(settingsButton,onSettingsRequested),Bind(RecipeButton,onRecipeRequested),Bind(QuitButton,onQuitRequested)};
            var clock=transform.Find("Real local clock");if(clock)PageButtonMotion.Display((RectTransform)clock);
        }
        Text Label(string text,Transform parent,Vector2 position,Vector2 size,int fontSize)
        {
            var node=new GameObject("RecipeLabel",typeof(RectTransform),typeof(Text));var rect=(RectTransform)node.transform;rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=position;rect.sizeDelta=size;
            var label=node.GetComponent<Text>();label.font=font;label.text=text;label.fontSize=fontSize;label.alignment=TextAnchor.MiddleCenter;label.color=new Color(.25f,.18f,.12f);label.raycastTarget=false;return label;
        }
        void SeparateFooterArtwork()
        {
            var original=transform.Find("OriginalArt").GetComponent<Image>();var source=original.sprite;original.enabled=false;
            // Render the original transparent texture around the two footer slots.
            // No pixels are repainted, matted, or changed in the original asset.
            var sections=new[]{new Rect(0,120,1920,960),new Rect(0,0,1920,25),new Rect(0,25,200,95),new Rect(600,25,1320,95)};
            foreach(var section in sections){var node=new GameObject("OriginalArtSlice",typeof(RectTransform),typeof(RawImage));var rect=(RectTransform)node.transform;rect.SetParent(original.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;rect.anchoredPosition=section.position;rect.sizeDelta=section.size;
                var image=node.GetComponent<RawImage>();image.texture=source.texture;image.uvRect=new Rect(section.x/1920,section.y/1080,section.width/1920,section.height/1080);image.raycastTarget=false;}
        }
        Button Extra(string name,string sprite,Vector2 position,Vector2 size)
        {
            var node=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button));var rect=(RectTransform)node.transform;rect.SetParent(transform,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=position;rect.sizeDelta=size;
            if(sprite!=null)node.GetComponent<Image>().sprite=Resources.Load<Sprite>("UI/StartButtons/"+sprite);
            return node.GetComponent<Button>();
        }
        BasicButtonInteraction Bind(Button button,UnityEvent command)
        {
            var effect=PageButtonMotion.Bind(button,()=>{
                if(button==openBusinessButton)
                {
                    if(!KitchenAudioUi.CanAccept(button))return;
                    KitchenAudioUi.PlayEffect(KitchenSfxIds.StartShift,"start.open-business");
                    CompletedClicks++;command.Invoke();
                }
                else KitchenAudioUi.Run(button,"start."+button.name,()=>{CompletedClicks++;command.Invoke();});
            });
            button.onClick.AddListener(()=>{foreach(var other in Effects)if(other!=effect)other.Button.interactable=!IsAnimating;});
            return effect;
        }
        void Update()
        {
            foreach(var effect in Effects){LastPeak=Mathf.Max(LastPeak,effect.visualTarget.localScale.x/effect.OriginalScale.x);if(!IsAnimating)effect.Button.interactable=true;}
        }
        void OnDisable(){if(Effects!=null)foreach(var effect in Effects)effect.CancelPending();}
        public void SetBackground(Sprite sprite){backgroundImage.sprite=sprite;backgroundImage.color=Color.white;}
    }
}
