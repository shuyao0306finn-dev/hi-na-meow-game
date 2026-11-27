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
        public UnityEvent onOpenBusinessRequested=new UnityEvent(),onSettingsRequested=new UnityEvent();
        public UnityEvent onQuitRequested=new UnityEvent();
        public Button QuitButton {get;private set;}
        public BasicButtonInteraction[] Effects {get;private set;}
        public bool IsAnimating=>Effects!=null&&Effects.Any(e=>e.Busy);
        public float LastPeak {get;private set;}=1;
        public int CompletedClicks {get;private set;}
        void Awake()
        {
            SeparateFooterArtwork();
            var settingsRect=(RectTransform)settingsButton.transform;
            settingsRect.sizeDelta=new Vector2(178.25f,92);
            settingsRect.anchoredPosition=new Vector2(-825.875f,-462);
            QuitButton=Extra("QuitButton",new Vector2(-609.75f,-462),new Vector2(230,92));
            var art=transform.Find("OriginalArt").GetComponent<Image>();
            QuitButton.GetComponent<Image>().sprite=Sprite.Create(art.sprite.texture,new Rect(400,32,200,80),Vector2.one*.5f,100);
            Effects=new[]{Bind(openBusinessButton,onOpenBusinessRequested),Bind(settingsButton,onSettingsRequested),Bind(QuitButton,onQuitRequested)};
            var clock=transform.Find("Real local clock");if(clock)PageButtonMotion.Display((RectTransform)clock);
        }
        void SeparateFooterArtwork()
        {
            var original=transform.Find("OriginalArt").GetComponent<Image>();var source=original.sprite;original.enabled=false;
            // Render the original transparent texture around the two footer slots.
            // No pixels are repainted, matted, or changed in the original asset.
            var sections=new[]{new Rect(0,120,1920,960),new Rect(0,0,1920,25),new Rect(600,25,1320,95)};
            foreach(var section in sections){var node=new GameObject("OriginalArtSlice",typeof(RectTransform),typeof(RawImage));var rect=(RectTransform)node.transform;rect.SetParent(original.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;rect.anchoredPosition=section.position;rect.sizeDelta=section.size;
                var image=node.GetComponent<RawImage>();image.texture=source.texture;image.uvRect=new Rect(section.x/1920,section.y/1080,section.width/1920,section.height/1080);image.raycastTarget=false;}
        }
        Button Extra(string name,Vector2 position,Vector2 size)
        {
            var node=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button));var rect=(RectTransform)node.transform;rect.SetParent(transform,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=position;rect.sizeDelta=size;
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
