using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NiniUI.Settings
{
    public sealed class SettingsPreviewChecks : MonoBehaviour
    {
        public SettingsLocalPreviewHost host;
        IEnumerator Start()
        {
            var args=Environment.GetCommandLineArgs();bool smoke=Array.IndexOf(args,"-settings-smoke")>=0;
            int at=Array.IndexOf(args,"-settings-output");
            #if UNITY_EDITOR
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/nini-settings-ui/checks"));
            #else
            string dir=Path.Combine(Application.persistentDataPath,"NiniSettingsChecks");
            #endif
            if(at>=0&&at+1<args.Length)dir=args[at+1];
            #if !UNITY_EDITOR
            if(!smoke&&Array.IndexOf(args,"-settings-reload-check")<0)yield break;
            #endif
            Directory.CreateDirectory(dir);yield return new WaitForSecondsRealtime(.8f);
            #if UNITY_EDITOR
            ScreenCapture.CaptureScreenshot(Path.Combine(dir,"editor-live.png"));
            #endif
            if(Array.IndexOf(args,"-settings-reload-check")>=0){if(host.State.masterVolume!=37||!host.State.soundOn||!host.State.lightsOn)throw new Exception("Cross-process preview settings not restored");File.WriteAllText(Path.Combine(dir,"reload-result.json"),"{\"passed\":true}");Application.Quit(0);yield break;}
            if(!smoke)yield break;
            var p=host.page;int pass=0;void Check(bool ok,string why){if(!ok)throw new Exception(why);pass++;Debug.Log("SETTINGS_PASS "+why);}
            // Automated pointer events still run below; avoid a live pointer
            // changing the sampled state during screenshot/comparison frames.
            var input=EventSystem.current.GetComponent<StandaloneInputModule>();if(input)input.enabled=false;
            foreach(var row in p.rows){var vertices=row.Graphic.canvasRenderer.GetMesh().vertices;float min=float.PositiveInfinity,max=float.NegativeInfinity;foreach(var v in vertices){float x=row.transform.InverseTransformPoint(row.Graphic.transform.TransformPoint(v)).x;min=Mathf.Min(min,x);max=Mathf.Max(max,x);}Check(max-min>((RectTransform)row.transform).rect.width*.9f,"Spine row visibly fills its actual design area "+row.name);}
            void Click(UnityEngine.UI.Button button){var ev=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};ev.position=RectTransformUtility.WorldToScreenPoint(null,button.transform.TransformPoint(((RectTransform)button.transform).rect.center));var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(ev,hits);Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>()==button,"actual pointer hit "+button.name);ExecuteEvents.Execute(button.gameObject,ev,ExecuteEvents.pointerClickHandler);}
            Click(p.defaultsButton);yield return new WaitForSecondsRealtime(.8f);Time.timeScale=0;
            Check(host.State.lightsOn&&host.State.soundOn&&host.State.masterVolume==60,"restore default on on 60");
            Check(Mathf.Approximately(AudioListener.volume,.6f),"all audio bus at 60 percent");
            Click(p.lightsButton);Check(!host.State.lightsOn&&p.lightsMotion.lastAnimation=="ON2","off uses original fish ON2");yield return new WaitForSecondsRealtime(.12f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"toggle-off-mid.png"));yield return new WaitForSecondsRealtime(.4f);Check(p.lightsMotion.completedAnimations>0,"toggle fish animation completes while paused");
            Check(host.previewLight.intensity<.2f,"preview light actually switches");
            Click(p.lightsButton);Check(host.State.lightsOn&&p.lightsMotion.lastAnimation=="ON1","on uses original fish ON1");yield return new WaitForSecondsRealtime(.8f);
            Click(p.soundButton);yield return new WaitForSecondsRealtime(.5f);Check(!host.State.soundOn&&AudioListener.volume==0,"master switch mutes music and sfx together");
            p.volumeSlider.value=25;Check(host.State.masterVolume==25&&AudioListener.volume==0,"volume retained while muted");
            Click(p.soundButton);yield return new WaitForSecondsRealtime(.8f);Check(Mathf.Approximately(AudioListener.volume,.25f),"unmute uses retained global volume");
            foreach(int value in new[]{0,100,37}){p.volumeSlider.value=value;Check(host.State.masterVolume==value&&Mathf.Approximately(AudioListener.volume,value/100f),"global slider "+value);}
            var sliderRect=(RectTransform)p.volumeSlider.transform;var corners=new Vector3[4];sliderRect.GetWorldCorners(corners);foreach(bool right in new[]{false,true}){var ev=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=new Vector2(right?corners[2].x:corners[0].x,(corners[0].y+corners[2].y)/2)};ExecuteEvents.Execute(p.volumeSlider.gameObject,ev,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(p.volumeSlider.gameObject,ev,ExecuteEvents.dragHandler);Check(host.State.masterVolume==(right?100:0),"slider pointer drag reaches "+(right?100:0));}p.volumeSlider.value=37;
            host.Reload();Check(host.State.masterVolume==37&&p.volumeValue.text=="37%","reloaded persisted volume");
            foreach(var row in p.rows){row.Highlight();Check(row.lastAnimation=="highlight","fish row highlight "+row.name);yield return new WaitForSecondsRealtime(.2f);float maximum=1;for(int i=0;i<12;i++){maximum=Mathf.Max(maximum,row.animationComponent.Skeleton.RootBone.Pose.ScaleX);yield return new WaitForSecondsRealtime(.02f);}Check(maximum>1&&maximum<1.02f,"fish row bounce reduced below two percent "+row.name);Check(row.completedAnimations>0,"fish curve completes "+row.name);row.Rest();}
            var fixedOutline=p.volumeSlider.transform.Find("FixedOutlineAndCat").GetComponent<UnityEngine.UI.Image>();Vector3 originalOutlinePosition=fixedOutline.transform.position;Vector2 originalOutlineSize=fixedOutline.rectTransform.sizeDelta;
            foreach(int value in new[]{0,25,50,100}){
                p.volumeSlider.value=value;yield return new WaitForSecondsRealtime(.2f);Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
                Check(Mathf.Approximately(p.volumeFill.fillAmount,value/100f),"blood bar fill follows knob exactly "+value);Check(fixedOutline.transform.position==originalOutlinePosition&&fixedOutline.rectTransform.sizeDelta==originalOutlineSize,"outline and cat remain stationary "+value);
                Vector3 visualCenter=fixedOutline.transform.TransformPoint(fixedOutline.rectTransform.rect.center);var rowRect=(RectTransform)p.rows[2].transform;Check(Vector2.Distance(visualCenter,rowRect.TransformPoint(rowRect.rect.center))<.1f,"complete volume outline centered within its row "+value);
                var knobCorners=new Vector3[4];p.volumeSlider.handleRect.GetWorldCorners(knobCorners);Check(knobCorners[0].x>=corners[0].x+39-.1f&&knobCorners[2].x<=corners[2].x-4+.1f,"new knob stays within track and clear of cat "+value);
                var full=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);full.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);full.Apply();
                if(value==0){var empty=full.GetPixel(1220,Screen.height-635);var background=full.GetPixel(1220,Screen.height-610);Check(Mathf.Abs(empty.r-background.r)+Mathf.Abs(empty.g-background.g)+Mathf.Abs(empty.b-background.b)<.12f,"empty right side reveals actual settings backdrop");}
                if(value==100){var join=full.GetPixel(Mathf.RoundToInt(corners[0].x)+38,Screen.height-633);Check(join.r-join.b>.15f,"no blank seam between fixed cat and supplied color fill");}
                int detailX=Mathf.FloorToInt(corners[0].x)-8,detailY=Mathf.FloorToInt(corners[0].y)-8;int detailW=Mathf.CeilToInt(corners[2].x-corners[0].x)+16,detailH=Mathf.CeilToInt(corners[2].y-corners[0].y)+16;var detail=new Texture2D(detailW,detailH,TextureFormat.RGB24,false);detail.SetPixels(full.GetPixels(detailX,detailY,detailW,detailH));detail.Apply();File.WriteAllBytes(Path.Combine(dir,"volume-detail-"+value+".png"),detail.EncodeToPNG());Destroy(detail);Destroy(full);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir,"volume-"+value+".png"));yield return new WaitForSecondsRealtime(.1f);
            }p.volumeSlider.value=37;
            yield return new WaitForSecondsRealtime(.3f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"settings.png"));yield return new WaitForSecondsRealtime(.2f);
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1440,900),new Vector2Int(1280,720)}){
                Screen.SetResolution(size.x,size.y,false);yield return new WaitForSecondsRealtime(.4f);Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
                foreach(var key in p.keyNames){var vertices=key.canvasRenderer.GetMesh().vertices;var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var v in vertices)bounds.Encapsulate(v);Check(Vector2.Distance(bounds.center,key.rectTransform.rect.center)<.1f,"key text centered "+size+" "+key.text);}
                ScreenCapture.CaptureScreenshot(Path.Combine(dir,"settings-"+size.x+"x"+size.y+".png"));yield return new WaitForSecondsRealtime(.2f);
            }
            Click(p.backButton);yield return new WaitForSecondsRealtime(.5f);Check(host.backRequests==1&&!p.gameObject.activeSelf,"back plays fish then requests once");p.gameObject.SetActive(true);p.ResetVisualState();
            Click(p.backButton);p.gameObject.SetActive(false);yield return new WaitForSecondsRealtime(.5f);p.gameObject.SetActive(true);Check(host.backRequests==1&&!p.Busy,"closing cancels pending back");
            File.WriteAllText(Path.Combine(dir,"result.json"),"{\"passed\":"+pass+",\"failed\":0}");Time.timeScale=1;Application.Quit(0);
        }
    }
}
