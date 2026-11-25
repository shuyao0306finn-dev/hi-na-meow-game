using System;
using System.Collections;
using System.IO;
using System.Linq;
using NiniUI.BakingTimer;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int bakingTimerChecks;
        void BakingRequire(bool value,string detail){KitchenChecks.Require(value,detail);bakingTimerChecks++;Debug.Log("BAKING_TIMER_CHECK "+detail);}
        void LoadTimerPan(Spot spot){model.held=new Item(Kind.Batter,true);BakingRequire(model.Press(spot),"actual batter loads "+spot);model.held=null;RefreshVisuals(true);panCookingProgress.Refresh();}
        IEnumerator CheckBakingTimerSize()
        {
            Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.6f);
            openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
            fishOpening.Page.PlayerName.text="尺寸核对";fishOpening.Page.ShopName.text="双锅小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
            automated=true;model.Business.data.allTeachingSkipped=true;artistTutorial.Sync();
            FocusArt(Spot.Pan);AimWithPlayerCamera((world.stations[Spot.Pan].Placement()+world.stations[Spot.Pan2].Placement())*.5f);
            LoadTimerPan(Spot.Pan);model.Tick(5,false);LoadTimerPan(Spot.Pan2);model.Tick(5,false);RefreshVisuals(true);panCookingProgress.Refresh();yield return new WaitForSecondsRealtime(.2f);
            var canvas=(RectTransform)pauseView.Canvas.transform;float expected=.4f*Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
            BakingRequire(KitchenModel.BakingSpots.Select((_,i)=>Mathf.Abs(panCookingProgress.View(i).transform.localScale.x-expected)<.001f).All(v=>v),"both real timer cards are twenty percent smaller than the integrated baseline");
            BakingRequire(panCookingProgress.Visible(0)&&panCookingProgress.Visible(1)&&!panCookingProgress.CardsOverlap,"smaller cards remain visible, follow both pans and do not overlap");
            var corners=new Vector3[4];bool inside=true;
            for(int i=0;i<2;i++){((RectTransform)panCookingProgress.View(i).transform).GetWorldCorners(corners);foreach(var corner in corners){var p=canvas.InverseTransformPoint(corner);inside&=canvas.rect.Contains(p);}}
            BakingRequire(inside,"both smaller cards stay fully within canvas edges");
            yield return CaptureBakingTimers("03_缩小20%的双锅计时卡.png");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"烙饼计时器缩小检查.txt"),"PASS 3 size and placement assertions; two actual pan setup checks. Existing 30 timer checks retained as prior baseline.");
        }
        IEnumerator CheckBakingTimerUi()
        {
            Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.6f);
            BakingRequire(panCookingProgress&&!panCookingProgress.Visible(0)&&!panCookingProgress.Visible(1),"both cards absent behind title and empty pans");
            openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
            fishOpening.Page.PlayerName.text="火候核对";fishOpening.Page.ShopName.text="双锅小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
            model.Business.data.allTeachingSkipped=true;artistTutorial.Sync();
            BakingRequire(settings.bakingStageSeconds==5&&new PrototypeConfig().bakingStageSeconds==5,"scene and new-model defaults both use real five-second stages");
            FocusArt(Spot.Pan);AimWithPlayerCamera((world.stations[Spot.Pan].Placement()+world.stations[Spot.Pan2].Placement())*.5f);
            var first=panCookingProgress.View(0);var second=panCookingProgress.View(1);
            LoadTimerPan(Spot.Pan);
            BakingRequire(panCookingProgress.Visible(0)&&!panCookingProgress.Visible(1)&&first.TargetProgress==0&&first.Current.stage==BakingStage.Spreading,"zero starts spreading only on the loaded real pan");
            BakingRequire(!first.GetComponentsInChildren<Graphic>(true).Any(g=>g.raycastTarget)&&!first.content.blocksRaycasts,"delivered card cannot intercept kitchen pointer input");
            BakingRequire(!pauseView.Canvas.GetComponentsInChildren<Transform>(true).Any(t=>t.name.StartsWith("饼锅火候进度")||t.name=="按真实秒数填充"),"old generated timer track and nodes are removed");
            float origin=first.gauge.rectTransform.anchoredPosition.x,width=first.gauge.rectTransform.rect.width;
            BakingRequire(first.thresholdTicks.Select((t,i)=>Mathf.Abs(t.anchoredPosition.x+t.rect.width/2-origin-width*(i+1)/4)<.1f).All(v=>v),"four supplied tick marks align to five, ten, fifteen and twenty seconds");
            model.Tick(4.99f,false);panCookingProgress.Refresh();
            BakingRequire(first.Current.stage==BakingStage.Spreading&&model.PanPhase(Spot.Pan)==0,"real cake remains spreading before five seconds");
            model.Tick(.01f,false);panCookingProgress.Refresh();
            BakingRequire(first.Current.stage==BakingStage.Bubbling&&model.PanPhase(Spot.Pan)==1&&Mathf.Abs(first.TargetProgress-.25f)<.001f,"five-second bubble state and quarter fill agree with actual pan");
            LoadTimerPan(Spot.Pan2);model.Tick(5,false);RefreshVisuals(true);panCookingProgress.Refresh();yield return new WaitForSecondsRealtime(.2f);
            BakingRequire(first.Current.stage==BakingStage.Cooked&&second.Current.stage==BakingStage.Bubbling&&first.TargetProgress==.5f&&second.TargetProgress==.25f,"first cake reaches ten seconds while later second cake reaches five");
            BakingRequire(first.Current.panId!=second.Current.panId&&panCookingProgress.Visible(0)&&panCookingProgress.Visible(1)&&!panCookingProgress.CardsOverlap,"independent visible cards follow both physical pans without overlapping");
            BakingRequire(Mathf.Abs(first.DisplayedProgress-first.TargetProgress)<.001f&&Mathf.Abs(second.DisplayedProgress-second.TargetProgress)<.001f,"visual catchup reaches real supplied times without running a separate clock");
            yield return CaptureBakingTimers("01_双锅分别10秒与5秒.png");
            float a=model.BakeTimeAt(Spot.Pan),b=model.BakeTimeAt(Spot.Pan2);menuOpen=true;panCookingProgress.Refresh();model.Tick(PauseGate.BusinessDelta(3,Paused),false);
            BakingRequire(!panCookingProgress.Visible(0)&&!panCookingProgress.Visible(1)&&model.BakeTimeAt(Spot.Pan)==a&&model.BakeTimeAt(Spot.Pan2)==b,"menu pause hides both cards and freezes both real pans");
            menuOpen=false;panCookingProgress.Refresh();BakingRequire(first.TargetProgress==.5f&&second.TargetProgress==.25f,"menu close resumes both exact prior values");
            tablet.Open();panCookingProgress.Refresh();BakingRequire(!panCookingProgress.Visible(0)&&!panCookingProgress.Visible(1),"tablet covers timer cards");tablet.Close();
            BakingRequire(OpenColdStorage(),"existing freezer opens for direct timer overlay check");panCookingProgress.Refresh();BakingRequire(!panCookingProgress.Visible(0)&&!panCookingProgress.Visible(1),"freezer covers timer cards");CloseColdStorage();
            model.Tick(5,false);panCookingProgress.Refresh();
            BakingRequire(first.Current.stage==BakingStage.Burnt&&model.CakeInPan(Spot.Pan).burnt&&first.TargetProgress==.75f&&second.Current.stage==BakingStage.Cooked,"fifteen-second burnt state uses actual food fact while other cake is cooked");
            model.Tick(5,false);RefreshVisuals(true);panCookingProgress.Refresh();
            BakingRequire(model.FireAt(Spot.Pan)&&first.Current.stage==BakingStage.Fire&&first.DisplayedProgress==1&&!panCookingProgress.Visible(0),"twenty seconds fills then immediately hides only the actual burning pan card");
            BakingRequire(!model.FireAt(Spot.Pan2)&&model.BakeTimeAt(Spot.Pan2)==15&&panCookingProgress.Visible(1)&&second.TargetProgress==.75f,"first pan fire does not reset or hide the second pan at fifteen seconds");
            yield return CaptureBakingTimers("02_第一锅起火_第二锅继续显示.png");
            model.held=new Item(Kind.Extinguisher);model.Work(Spot.Pan,2.1f);model.held=null;RefreshVisuals(true);panCookingProgress.Refresh();
            BakingRequire(model.CakeInPan(Spot.Pan)==null&&!panCookingProgress.Visible(0)&&model.BakeTimeAt(Spot.Pan2)==15,"extinguishing clears only its own pan and keeps other real elapsed time");
            string oldId=first.Current.panId;LoadTimerPan(Spot.Pan);
            BakingRequire(first.Current.panId!=oldId&&first.DisplayedProgress==0&&first.TargetProgress==0&&second.TargetProgress==.75f,"new cake identity immediately resets only its own visual");
            BakingRequire(model.Press(Spot.Pan2)&&model.held?.kind==Kind.OpenCake,"actual cooked or burnt cake can be picked up");model.held=null;RefreshVisuals(true);panCookingProgress.Refresh();
            BakingRequire(!panCookingProgress.Visible(1)&&panCookingProgress.Visible(0)&&first.TargetProgress==0,"pickup hides just the emptied card");
            model.Tick(3,false);LoadTimerPan(Spot.Pan2);model.Tick(2,false);panCookingProgress.Refresh();
            var save=model.CaptureBusiness(ConfirmedPlayerId.Value,"Opening");model=KitchenModel.RestoreBusiness(save,settings);panCookingProgress.Refresh();
            BakingRequire(first.Current.elapsedSeconds==5&&second.Current.elapsedSeconds==2&&first.TargetProgress==.25f&&Mathf.Abs(second.TargetProgress-.1f)<.001f,"restored actual pan seconds immediately reconstruct independent display values");
            var rotation=world.cameraView.transform.rotation;world.cameraView.transform.rotation=rotation*Quaternion.Euler(0,180,0);panCookingProgress.Refresh();
            BakingRequire(!panCookingProgress.Visible(0)&&!panCookingProgress.Visible(1),"cards hide when physical pans are behind the camera");world.cameraView.transform.rotation=rotation;panCookingProgress.Refresh();
            BakingRequire(panCookingProgress.Visible(0)&&panCookingProgress.Visible(1)&&!panCookingProgress.CardsOverlap,"turning back restores correct cards without changing cooking state");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"烙饼计时器接入检查.txt"),"PASS "+bakingTimerChecks+" focused actual-pan timer integration checks.");
        }
        IEnumerator CaptureBakingTimers(string file)
        {
            yield return null;var camera=world.cameraView;var canvas=pauseView.Canvas;var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;float distance=canvas.planeDistance;int mask=camera.cullingMask;
            var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var target=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);Texture2D image=null;
            try
            {
                camera.targetTexture=target;camera.cullingMask|=1<<5;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=camera.nearClipPlane+.1f;
                Canvas.ForceUpdateCanvases();panCookingProgress.Refresh();Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                image=new Texture2D(1440,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(EvidenceDirectory,file),image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode=mode;canvas.worldCamera=oldCamera;canvas.planeDistance=distance;camera.cullingMask=mask;camera.targetTexture=oldTarget;RenderTexture.active=oldActive;
                RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);Canvas.ForceUpdateCanvases();panCookingProgress.Refresh();
            }
        }
    }
}
