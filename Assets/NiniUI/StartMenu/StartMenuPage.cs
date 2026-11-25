using System;
using System.Collections;
using MeowKitchen;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.StartMenu {
// Presentation only. Business callbacks belong to the scene adapter, not this prefab.
public sealed class StartMenuPage:MonoBehaviour {
 public Button openBusinessButton,settingsButton;
 public Image backgroundImage;
 public UnityEvent onOpenBusinessRequested=new UnityEvent();
 public UnityEvent onSettingsRequested=new UnityEvent();
 [Range(1.01f,1.2f)] public float clickScale=1.08f;
 public float growSeconds=.12f,restoreSeconds=.16f;
 public bool IsAnimating {get;private set;}
 public float LastPeak {get;private set;}=1;
 public int CompletedClicks {get;private set;}
 Vector3 openScale=Vector3.one,settingsScale=Vector3.one;
 void Awake(){openScale=openBusinessButton.transform.localScale;settingsScale=settingsButton.transform.localScale;openBusinessButton.onClick.AddListener(Open);settingsButton.onClick.AddListener(Settings);}
 void Open(){if(isActiveAndEnabled&&!IsAnimating)KitchenAudioUi.Run(openBusinessButton,"start.open",()=>StartCoroutine(Pulse(openBusinessButton.transform,openScale,onOpenBusinessRequested)));}
 void Settings(){if(isActiveAndEnabled&&!IsAnimating)KitchenAudioUi.Run(settingsButton,"start.settings",()=>StartCoroutine(Pulse(settingsButton.transform,settingsScale,onSettingsRequested)));}
 IEnumerator Pulse(Transform target,Vector3 start,UnityEvent callback){
  IsAnimating=true;LastPeak=1;EnableButtons(false);
  float t=0;while(t<growSeconds){t+=Time.unscaledDeltaTime;float k=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/Mathf.Max(.001f,growSeconds)));target.localScale=start*Mathf.Lerp(1,clickScale,k);LastPeak=Mathf.Max(LastPeak,target.localScale.x/start.x);yield return null;}
  target.localScale=start*clickScale;t=0;
  while(t<restoreSeconds){t+=Time.unscaledDeltaTime;float k=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/Mathf.Max(.001f,restoreSeconds)));target.localScale=start*Mathf.Lerp(clickScale,1,k);yield return null;}
  target.localScale=start;IsAnimating=false;EnableButtons(true);CompletedClicks++;callback.Invoke();
 }
 void EnableButtons(bool enabled){openBusinessButton.interactable=enabled;settingsButton.interactable=enabled;}
 void OnDisable(){StopAllCoroutines();if(openBusinessButton!=null)openBusinessButton.transform.localScale=openScale;if(settingsButton!=null)settingsButton.transform.localScale=settingsScale;IsAnimating=false;if(openBusinessButton!=null&&settingsButton!=null)EnableButtons(true);}
 public void SetBackground(Sprite sprite){backgroundImage.sprite=sprite;backgroundImage.color=Color.white;}
}
}
