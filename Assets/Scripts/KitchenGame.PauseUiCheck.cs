using System;
using System.Collections;
using System.IO;
using System.Linq;
using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int pauseChecks;
        void PauseRequire(bool valid,string detail){KitchenChecks.Require(valid,detail);pauseChecks++;Debug.Log("PAUSE_UI_CHECK "+detail);}
        IEnumerator PauseClick(BasicButtonInteraction control)
        {yield return null;pauseView.Refresh();ClickCookingHud(control.Button);yield return new WaitForSecondsRealtime(.3f);}
        IEnumerator CheckPauseUi()
        {
            yield return new WaitForSecondsRealtime(.6f);
            var page=pauseView.PausePage;
            PauseRequire(page&&!page.IsOpen&&!Resources.Load<GameObject>("UI/Pause"),"new pause is installed but absent at title; old resource removed");
            openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
            PauseRequire(!page.IsOpen,"cat selection contains no pause overlay");
            fishOpening.Page.PlayerName.text="暂停核对";fishOpening.Page.ShopName.text="暂停小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
            model.Business.data.allTeachingSkipped=true;model.TryOpenDay();model.WaitingForCustomer=false;
            model.held=new Item(Kind.Batter);PauseRequire(model.Press(Spot.Pan),"test fixture starts an actual baking pan");model.Tick(3,false);
            HandlePauseEscape();yield return null;
            PauseRequire(page.IsOpen&&menuOpen&&Paused&&!pauseView.transform.Find("Frame")&&!pauseView.transform.Find("Scrim"),"Escape opens only delivered page with no generated frame or scrim");
            PauseRequire(!artistTutorial.Adapter.page.gameObject.activeInHierarchy&&pauseView.transform.GetSiblingIndex()==pauseView.transform.parent.childCount-1,"pause owns top UI layer and hides teaching");
            PauseRequire(page.transform.Find("BubbleCaption").GetComponent<Text>().text=="休息！真的卷不动了喵！","latest editable bubble copy is retained");
            float elapsed=model.BusinessElapsedSeconds,wait=model.waitingTime,bake=model.BakeTimeAt(Spot.Pan);var position=world.cat.position;
            float priorScale=Time.timeScale;Time.timeScale=.35f;
            model.Tick(PauseGate.BusinessDelta(2,Paused),false);
            PauseRequire(model.BusinessElapsedSeconds==elapsed&&model.waitingTime==wait&&model.BakeTimeAt(Spot.Pan)==bake&&world.cat.position==position,"actual customer and pan clocks receive zero business time during pause");
            var hover=new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(page.resume.gameObject,hover,ExecuteEvents.pointerEnterHandler);yield return new WaitForSecondsRealtime(.2f);
            PauseRequire(page.resume.visualTarget.localScale.x>page.resume.OriginalScale.x,"hover animation advances while business is paused");
            ExecuteEvents.Execute(page.resume.gameObject,hover,ExecuteEvents.pointerExitHandler);yield return new WaitForSecondsRealtime(.2f);
            PauseRequire((page.resume.visualTarget.localScale-page.resume.OriginalScale).sqrMagnitude<.0001f,"hover restores original visual without moving hit area");
            yield return CapturePauseCanvas("01_暂停菜单.png");
            int cash=model.balance,flour=model.flourStock;var originalModel=model;string run=model.Business.data.runId;
            yield return PauseClick(page.restart);
            PauseRequire(confirmRestart&&page.IsOpen&&Paused&&ReferenceEquals(model,originalModel)&&model.Business.data.runId==run&&model.balance==cash&&model.flourStock==flour,"restart request enters confirmation without changing current run or money");
            PauseRequire(!page.exit.gameObject.activeSelf&&page.restart.visualTarget.GetComponentInChildren<Text>().text.Contains("确认清空"),"confirmation reuses delivered controls and makes destructive action explicit");
            yield return CapturePauseCanvas("02_重新体验二次确认.png");
            yield return PauseClick(page.resume);
            PauseRequire(!confirmRestart&&menuOpen&&page.IsOpen&&!page.AwaitingHost&&ReferenceEquals(model,originalModel)&&page.exit.gameObject.activeSelf,"cancel returns to usable pause page with all progress intact");
            yield return PauseClick(page.restart);HandlePauseEscape();yield return null;
            PauseRequire(!confirmRestart&&menuOpen&&page.IsOpen&&!page.AwaitingHost,"Escape cancels confirmation before closing menu");
            int commands=UiCommandsAccepted;ClickCookingHud(page.resume.Button);yield return new WaitForSecondsRealtime(.04f);HandlePauseEscape();yield return new WaitForSecondsRealtime(.3f);
            PauseRequire(!page.IsOpen&&!menuOpen&&UiCommandsAccepted==commands&&!page.resume.Busy,"closing mid-bounce cancels pending action and delayed callback");
            bool resumedWithGate=false;UnityEngine.Events.UnityAction observeGate=()=>resumedWithGate=playerStartInputGate;
            page.onResumeRequested.AddListener(observeGate);HandlePauseEscape();yield return PauseClick(page.back);page.onResumeRequested.RemoveListener(observeGate);
            PauseRequire(!menuOpen&&!page.IsOpen&&LastUiCommand==M3UiCommand.ResumeShift&&Mathf.Approximately(Time.timeScale,.35f)&&resumedWithGate,"back resumes through existing command and preserves time scale with held-key gate");
            HandlePauseEscape();tablet.Open();yield return PauseClick(page.resume);
            PauseRequire(!menuOpen&&tablet.IsOpen&&Paused,"resume releases only menu pause and preserves an independently open tablet");tablet.Close();
            HandlePauseEscape();yield return null;Canvas.ForceUpdateCanvases();
            var blankRect=(RectTransform)page.blankArea.transform;
            var blankPointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,blankRect.TransformPoint(new Vector3(blankRect.rect.xMin+100,blankRect.rect.yMax-100))),button=PointerEventData.InputButton.Left};
            var blankHits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(blankPointer,blankHits);
            PauseRequire(blankHits.Count>0&&blankHits[0].gameObject==page.blankArea.gameObject,"real pointer reaches an unoccupied corner of the blank return area");
            ExecuteEvents.Execute(page.blankArea.gameObject,blankPointer,ExecuteEvents.pointerClickHandler);yield return null;
            PauseRequire(!menuOpen&&!page.IsOpen,"blank area returns to store without activating another function");
            HandlePauseEscape();yield return null;commands=UiCommandsAccepted;
            ClickCookingHud(page.resume.Button);ClickCookingHud(page.resume.Button);yield return new WaitForSecondsRealtime(.3f);
            PauseRequire(UiCommandsAccepted==commands+1&&!menuOpen,"rapid repeat click issues exactly one resume command");
            HandlePauseEscape();yield return PauseClick(page.restart);run=model.Business.data.runId;commands=UiCommandsAccepted;yield return PauseClick(page.restart);
            PauseRequire(!started&&!menuOpen&&!confirmRestart&&!page.IsOpen&&PlayerSelectionOpen&&model.Business.data.runId!=run&&UiCommandsAccepted==commands+1,"confirmed restart clears live round once and returns to actual cat selection");
            PauseRequire(model.balance==settings.initialBalance&&model.reviews.Count==0,"confirmed restart uses existing model reset for cash and reviews");
            fishOpening.Page.PlayerName.text="退出核对";fishOpening.Page.ShopName.text="退出小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.3f);
            HandlePauseEscape();yield return null;
            bool quitRequested=false;Func<bool> inspectQuit=()=>{quitRequested=true;return false;};Application.wantsToQuit+=inspectQuit;
            try
            {
                yield return PauseClick(page.exit);
                PauseRequire(quitRequested&&LastUiCommand==M3UiCommand.Quit&&page.AwaitingHost,"exit reaches actual application quit once; test veto keeps verification process alive");
            }
            finally{Application.wantsToQuit-=inspectQuit;Time.timeScale=priorScale;}
            page.ReleaseRequest();yield return PauseClick(page.resume);
            PauseRequire(!menuOpen&&!page.IsOpen,"host-rejected exit can release request and resume without clearing game");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"暂停菜单接入检查.txt"),"PASS "+pauseChecks+" focused pause UI and direct command/clock checks.");
        }
        IEnumerator CapturePauseCanvas(string file)
        {
            yield return null;var canvas=pauseView.Canvas;var mode=canvas.renderMode;var old=canvas.worldCamera;float distance=canvas.planeDistance;
            var cameraObject=new GameObject("暂停画面检查相机");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.white;camera.nearClipPlane=.1f;camera.farClipPlane=10;
            var target=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);var prior=RenderTexture.active;Texture2D image=null;
            var children=canvas.GetComponentsInChildren<Transform>(true);var layers=children.Select(t=>t.gameObject.layer).ToArray();
            try
            {
                foreach(var child in children)child.gameObject.layer=5;camera.cullingMask=1<<5;camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();pauseView.Refresh();Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                image=new Texture2D(1440,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();
                if(image.GetPixels32().Count(p=>p.r<200&&p.g<180&&p.b<160)<1000)throw new Exception("Pause render is empty");
                File.WriteAllBytes(Path.Combine(EvidenceDirectory,file),image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode=mode;canvas.worldCamera=old;canvas.planeDistance=distance;for(int i=0;i<children.Length;i++)if(children[i])children[i].gameObject.layer=layers[i];
                RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);Destroy(cameraObject);Canvas.ForceUpdateCanvases();pauseView.Refresh();
            }
        }
    }
}
