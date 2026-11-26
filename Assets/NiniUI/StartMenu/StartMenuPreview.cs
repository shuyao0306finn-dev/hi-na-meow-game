using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.StartMenu {
public sealed class StartMenuPreview:MonoBehaviour {
 public StartMenuPage page;
 public int openRequests,settingsRequests;
 void Awake(){page.onOpenBusinessRequested.AddListener(()=>{openRequests++;Debug.Log("START_MENU: open business requested (preview only)");});page.onSettingsRequested.AddListener(()=>{settingsRequests++;Debug.Log("START_MENU: settings requested (preview only)");});}
 IEnumerator Start(){
  string dir=Path.Combine(Application.persistentDataPath,"NiniStartMenuPreview");
  #if UNITY_EDITOR
  dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/nini-start-ui/checks"));
  #endif
  var args=Environment.GetCommandLineArgs();int evidenceArg=Array.IndexOf(args,"-evidence-dir");if(evidenceArg>=0&&evidenceArg+1<args.Length)dir=args[evidenceArg+1];Directory.CreateDirectory(dir);
  #if UNITY_EDITOR
  yield return new WaitForSecondsRealtime(.5f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"editor-live.png"));File.WriteAllText(Path.Combine(dir,"editor-live.json"),"{\"page\":\"StartMenu\",\"unity\":\""+Application.unityVersion+"\"}");
  #endif
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"-start-menu-smoke")<0)yield break;
  int pass=0;void Check(bool ok,string message){if(!ok)throw new Exception(message);pass++;Debug.Log("START_MENU_PASS "+message);}
  yield return new WaitForSecondsRealtime(.6f);Time.timeScale=0;
  Check(page.openBusinessButton!=null&&page.settingsButton!=null,"both controls bound");Check(page.GetComponentsInChildren<Button>(true).Length==2,"only requested buttons interactive");
  foreach(var b in new[]{page.openBusinessButton,page.settingsButton}){
   Vector3 original=b.transform.localScale;var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
   ExecuteEvents.Execute(b.gameObject,data,ExecuteEvents.pointerClickHandler);ExecuteEvents.Execute(b.gameObject,data,ExecuteEvents.pointerClickHandler);
   yield return new WaitForSecondsRealtime(.12f);Check(b.transform.localScale.x>original.x*1.03f,"actual click enlarges while paused");
   ScreenCapture.CaptureScreenshot(Path.Combine(dir,b.name+"-enlarged.png"));yield return new WaitForSecondsRealtime(.5f);
   Check(!page.IsAnimating&&Vector3.Distance(b.transform.localScale,original)<.001f,"animation restores size");Check(page.LastPeak>=1.079f,"reaches declared peak");
  }
  Check(openRequests==1&&settingsRequests==1&&page.CompletedClicks==2,"each callback once, double click guarded");
  page.openBusinessButton.onClick.Invoke();yield return null;page.gameObject.SetActive(false);yield return null;page.gameObject.SetActive(true);yield return null;
  Check(!page.IsAnimating&&page.openBusinessButton.transform.localScale==Vector3.one,"disable during animation resets scale");Check(openRequests==1,"disabled animation does not dispatch");
  page.settingsButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.5f);Check(settingsRequests==2,"can click after reopen");
  var transparent=new Texture2D(2,2);transparent.SetPixels(new[]{Color.blue,Color.blue,Color.blue,Color.blue});transparent.Apply();var sprite=Sprite.Create(transparent,new Rect(0,0,2,2),Vector2.one*.5f);page.SetBackground(sprite);Check(page.backgroundImage.sprite==sprite,"background independently replaceable");page.SetBackground(null);
  foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1440,900),new Vector2Int(1280,720)}){Screen.SetResolution(size.x,size.y,false);yield return new WaitForSecondsRealtime(.4f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"start-menu-"+size.x+"x"+size.y+".png"));yield return new WaitForSecondsRealtime(.3f);}
  File.WriteAllText(Path.Combine(dir,"result.json"),"{\"passed\":"+pass+",\"failed\":0,\"unity\":\""+Application.unityVersion+"\"}");Time.timeScale=1;Application.Quit(0);
 }
}
}
