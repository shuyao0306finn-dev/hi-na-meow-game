using System;
using System.Collections;
using System.IO;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Spine.Unity;
using NiniUI.Shared;
using NiniUI.BasicMotion;

namespace NiniUI {
public class FishSelectionPage : MonoBehaviour {
 public Texture2D background, inputPanel, tip, footnote;
 public SkeletonDataAsset[] cards;
 public SkeletonDataAsset startButton;
 public Material graphicMaterial;
 public Material cardGraphicMaterial;
 public Font font;
 public Texture2D orangeWhiteAvatar;
 public string orangeWhiteName = "橘白猫";
 public event Action<int,string,string> StartRequested;
 public event Action<int> SelectionChanged;
 public int Selected {get; private set;}
 public int CompletedClicks {get; private set;}
 public InputField PlayerName {get; private set;}
 public InputField ShopName {get; private set;}
 public Button Confirm {get; private set;}
 public Button[] CardButtons {get; private set;}
 public BasicButtonInteraction[] CardEffects {get; private set;}
 public bool CardAnimating {get {if(CardEffects!=null)foreach(var effect in CardEffects)if(effect!=null&&effect.Busy)return true;return false;}}
 public bool Busy {get; private set;}
 Text status; FishSpineButton[] effects;
 void Awake(){ if(Application.isPlaying) Build(); }
 RectTransform Node(string name,Transform parent,Vector2 pos,Vector2 size){
  var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.anchoredPosition=pos;r.sizeDelta=size;return r;
 }
 void Picture(string name,Texture2D tex,Transform parent,Vector2 pos,Vector2 size){float fit=Mathf.Min(size.x/tex.width,size.y/tex.height);size=new Vector2(tex.width*fit,tex.height*fit);var r=Node(name,parent,pos,size);var im=r.gameObject.AddComponent<RawImage>();im.texture=tex;im.raycastTarget=false;}
 Text Label(string name,string value,Transform parent,Vector2 pos,Vector2 size,int fontSize){var r=Node(name,parent,pos,size);var t=r.gameObject.AddComponent<Text>();t.font=font;t.supportRichText=false;t.text=value;t.fontSize=fontSize;t.color=new Color(.25f,.18f,.13f);t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;return t;}
 InputField Field(string name,string initial,Vector2 pos){
  var r=Node(name,transform,pos,new Vector2(480,66));var image=r.gameObject.AddComponent<Image>();image.color=new Color(1,1,1,.01f);var f=r.gameObject.AddComponent<InputField>();f.targetGraphic=image;f.characterLimit=0;
  var t=Label("Text",initial,r,Vector2.zero,new Vector2(460,60),30);t.alignment=TextAnchor.MiddleLeft;f.textComponent=t;f.text=initial;f.onValueChanged.AddListener(_=>Refresh());return f;
 }
 FishSpineButton SpineButton(string name,SkeletonDataAsset data,Vector2 pos,Vector2 size){
  var r=Node(name,transform,pos,size);var image=r.gameObject.AddComponent<Image>();image.color=new Color(1,1,1,.001f);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;b.transition=Selectable.Transition.None;
  var go=new GameObject("Spine",typeof(RectTransform));go.transform.SetParent(r,false);
  var components=SkeletonGraphic.AddSkeletonGraphicAnimationComponents(go,data,graphicMaterial);
  components.skeletonRenderer.raycastTarget=false;components.skeletonAnimation.UnscaledTime=true;
  var sk=components.skeletonRenderer.Skeleton;sk.SetupPose();sk.UpdateWorldTransform(Spine.Physics.Update);
  float x,y,w,h;float[] buffer=null;sk.GetBounds(out x,out y,out w,out h,ref buffer);
  float units=components.skeletonRenderer.CanvasReferencePixelsPerUnit;float scale=Mathf.Min(size.x/w,size.y/h)/units;go.transform.localScale=Vector3.one*scale;((RectTransform)go.transform).anchoredPosition=new Vector2(-(x+w/2)*units*scale,-(y+h/2)*units*scale);
  var e=r.gameObject.AddComponent<FishSpineButton>();e.animationComponent=components.skeletonAnimation;return e;
 }
 public void Build(){
  for(int i=transform.childCount-1;i>=0;i--) {var child=transform.GetChild(i).gameObject;if(Application.isPlaying) Destroy(child);else DestroyImmediate(child);}
  Picture("FishBackground",background,transform,new Vector2(-2.5f,4.5f),new Vector2(1697,949));
  effects=new FishSpineButton[4];CardButtons=new Button[4];CardEffects=new BasicButtonInteraction[4];
  for(int i=0;i<4;i++){
   int index=i;effects[i]=SpineButton("FishCat"+(i+1),cards[i],new Vector2(i%2==0?-571:-143,i<2?165:-194),new Vector2(411,337));
   var graphic=effects[i].GetComponentInChildren<SkeletonGraphic>();var mat=new Material(cardGraphicMaterial);
   // Keep the authored card geometry and selected appearance. The shared button
   // template owns pointer feedback, so Spine must not scale/shear it a second time.
   graphic.UpdateLocal += renderer=>{var root=renderer.Skeleton.RootBone.Pose;root.ScaleX=1;root.ScaleY=1;root.ShearX=0;root.ShearY=0;};
   var tex=cards[i].atlasAssets[0].PrimaryMaterial.mainTexture;int pad=i==0?2:0;mat.SetVector("_CardUV",new Vector4((float)pad/tex.width,(float)pad/tex.height,(float)(pad+411)/tex.width,(float)(pad+337)/tex.height));graphic.material=mat;effects[i].cardMaterial=mat;
   if(i==2 && orangeWhiteAvatar){
    Picture("OrangeWhiteAvatar",orangeWhiteAvatar,effects[i].transform,new Vector2(-111.5f,80.5f),new Vector2(148,148));
    Label("OrangeWhiteName",orangeWhiteName,effects[i].transform,new Vector2(21,104.5f),new Vector2(138,56),41);
   }
   var mark=Node("Selected",effects[i].transform,new Vector2(156,130),new Vector2(46,46));mark.gameObject.AddComponent<CanvasRenderer>();mark.gameObject.AddComponent<FishSelectionMark>().raycastTarget=false;effects[i].selectionMark=mark.gameObject;CardButtons[i]=effects[i].GetComponent<Button>();
   effects[i].pointerFeedback=false;
   CardEffects[i]=PageButtonMotion.Bind(CardButtons[i],()=>KitchenAudioUi.Run(CardButtons[index],"fish.card."+index,()=>Select(index)));
   CardButtons[i].onClick.AddListener(Refresh);
  }
  Picture("Tip",tip,transform,new Vector2(-407.5f,373),new Vector2(703,44));
  Picture("InputPanel",inputPanel,transform,new Vector2(441,148),new Vector2(651,369));
  Picture("LabelsAndFootnote",footnote,transform,new Vector2(450.5f,113),new Vector2(595,372));
  PlayerName=Field("PlayerName","",new Vector2(350,222));ShopName=Field("ShopName","",new Vector2(350,85));
  ((RectTransform)PlayerName.transform).sizeDelta=new Vector2(380,66);((RectTransform)PlayerName.textComponent.transform).sizeDelta=new Vector2(360,60);
  ((RectTransform)ShopName.transform).sizeDelta=new Vector2(380,66);((RectTransform)ShopName.textComponent.transform).sizeDelta=new Vector2(360,60);
  Label("PlayerSuffix","老板",transform,new Vector2(650,222),new Vector2(100,50),28);
  Label("ShopSuffix","的蛋烘糕店",transform,new Vector2(620,85),new Vector2(180,50),28);
  var start=SpineButton("ConfirmButton",startButton,new Vector2(519,-292),new Vector2(461,142));Confirm=start.GetComponent<Button>();Confirm.onClick.AddListener(()=>{if(Busy)return;KitchenAudioUi.Run(Confirm,"fish.confirm",()=>StartCoroutine(Submit(start)));});
  status=Label("PreviewStatus","",transform,new Vector2(0,-508),new Vector2(1600,30),16);
  status.gameObject.SetActive(false);
  Select(0);Refresh();
 }
 public void Select(int index){if(Busy||CardAnimating||index<0||index>=4)return;Selected=index;for(int i=0;i<4;i++)effects[i].SetSelected(i==index);SelectionChanged?.Invoke(index);Refresh();}
 public void ShowFeedback(string message){status.gameObject.SetActive(true);status.text=message;}
 void Refresh(){if(Confirm==null||PlayerName==null||ShopName==null)return;Confirm.interactable=!Busy&&!CardAnimating&&NiniNameRules.TryValidate(PlayerName.text,out _)&&NiniNameRules.TryValidate(ShopName.text,out _);for(int i=0;i<CardButtons.Length;i++)CardButtons[i].interactable=!Busy&&(!CardAnimating||CardEffects[i].Busy);if(status!=null)status.text="UI测试页 · 开张只发出接口请求，不改变游戏进度";}
 void OnEnable(){Refresh();}
 void OnDisable(){if(CardEffects!=null)foreach(var effect in CardEffects)if(effect)effect.CancelPending();}
 IEnumerator Submit(FishSpineButton button){if(Input.compositionString.Length>0||!NiniNameSession.Seed(PlayerName.text,ShopName.text))yield break;string boss=NiniNameSession.Boss,shop=NiniNameSession.Shop;Busy=true;PlayerName.interactable=ShopName.interactable=false;Refresh();var track=button.Play("pressed",false);float duration=track==null?.2f:track.Animation.Duration;yield return new WaitForSecondsRealtime(duration+.1f);CompletedClicks++;StartRequested?.Invoke(Selected,boss,shop);Busy=false;PlayerName.interactable=ShopName.interactable=true;button.ResetPose();Refresh();}
 IEnumerator Start(){

  if(!Application.isPlaying||Array.IndexOf(Environment.GetCommandLineArgs(),"-fish-ui-smoke")<0)yield break;
  var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-evidence-dir");string dir=at>=0?args[at+1]:Application.persistentDataPath;Directory.CreateDirectory(dir);
  int passed=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);passed++;Debug.Log("FISH_UI_PASS "+label);}
  yield return null;Time.timeScale=0;Check(cards.Length==4,"four cards");
  for(int i=0;i<4;i++){foreach(var a in new[]{"highlighted","pressed","selected"})Check(cards[i].GetSkeletonData(false).FindAnimation(a)!=null,"card "+i+" "+a);var ev=new PointerEventData(EventSystem.current);effects[i].OnPointerEnter(ev);effects[i].OnPointerDown(ev);effects[i].OnPointerUp(ev);CardButtons[i].onClick.Invoke();effects[i].OnPointerExit(ev);Check(Selected==i&&effects[i].selectionMark.activeSelf,"select and mark "+i);yield return new WaitForSecondsRealtime(.3f);for(int j=0;j<4;j++)Check(effects[j].selectionMark.activeSelf==(j==i),"exclusive mark "+i+"/"+j);}
  PlayerName.text=" ";Check(!Confirm.interactable,"empty name disabled");PlayerName.text="测试老板";ShopName.text="妮妮";Check(Confirm.interactable,"valid name enabled");
  int callbacks=0;StartRequested+=(i,p,s)=>callbacks++;Confirm.onClick.Invoke();Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);Check(callbacks==1&&CompletedClicks==1&&!Busy,"press ends and request once while paused");
  foreach(var size in new[]{new Vector2Int(1440,900),new Vector2Int(1920,1080),new Vector2Int(1280,720)}){Screen.SetResolution(size.x,size.y,false);yield return new WaitForSecondsRealtime(.5f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"fish-selection-"+size.x+"x"+size.y+".png"));yield return new WaitForSecondsRealtime(.4f);}
  Screen.SetResolution(1920,1080,false);yield return new WaitForSecondsRealtime(.4f);
  for(int i=0;i<4;i++){CardButtons[i].onClick.Invoke();yield return new WaitForSecondsRealtime(.3f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"selected-card-"+i+".png"));yield return new WaitForSecondsRealtime(.3f);}
  File.WriteAllText(Path.Combine(dir,"fish-ui-result.json"),"{\"passed\":"+passed+",\"failed\":0,\"unity\":\""+Application.unityVersion+"\"}");Time.timeScale=1;Application.Quit(0);
 }
}
}
