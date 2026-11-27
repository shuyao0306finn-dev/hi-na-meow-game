using System;
using NiniUI.ProcessingProgress;
using UnityEngine;

namespace MeowKitchen
{
    internal struct KitchenProcessingSnapshot
    {
        public object target;
        public string task;
        public float progress;
        public bool visible;
    }
    public partial class KitchenGame
    {
        internal ProcessingKitchenBridge processingUi;
        internal void InstallProcessingUi(Canvas canvas)
        {
            var prefab=Resources.Load<GameObject>("UI/ProcessingProgressView");
            if(!prefab)throw new InvalidOperationException("Delivered processing progress view missing.");
            var host=new GameObject("加工进度接入");host.transform.SetParent(transform,false);host.SetActive(false);
            var page=Instantiate(prefab,canvas.transform,false).GetComponent<ProcessingProgressView>();page.name="猫头加工进度";page.Hide();
            processingUi=host.AddComponent<ProcessingKitchenBridge>();processingUi.Bind(this,canvas,page);host.SetActive(true);
            // Legacy HUD is absent in the approved artist kitchen; remove its old tracks
            // as well if a diagnostic/legacy scene happens to install that HUD.
            if(hudView&&hudView.Frame)foreach(string name in new[]{HudLayout.WorkTrack,HudLayout.WorkFill}){
                var old=hudView.Frame.Find(name);if(old){old.gameObject.SetActive(false);Destroy(old.gameObject);}
            }
        }
        internal KitchenProcessingSnapshot ReadProcessingSnapshot()
        {
            var result=new KitchenProcessingSnapshot();
            if(model==null)return result;
            bool allowed=started&&!Paused&&!PlayerSelectionOpen&&!IsBankrupt&&!BusinessSaveBlocked;
            if(model.wash.Running){return new KitchenProcessingSnapshot{target=model.wash,task="wash",progress=model.wash.Progress,visible=allowed};}
            var station=StationInteraction;
            if(station&&model.CanHold(station.spot)){
                object target;
                if(KitchenModel.IsKitchenFridge(station.spot))target=model.magicFridge;
                else if(station.spot==Spot.Board||KitchenModel.IsStove(station.spot)||station.spot==Spot.Mixing)target=model.At(station.spot);
                else if(KitchenModel.IsBakingSpot(station.spot))target=model.CakeInPan(station.spot);
                else target=model.held;
                return new KitchenProcessingSnapshot{target=target,task=station.spot+":"+model.WorkName(station.spot),progress=model.Progress(station.spot),visible=allowed&&processingLocked};
            }
            if(CanWorkLooseItem){
                bool mixing=floorFocus.onCountertop&&model.CanMix(floorFocus.item);
                var item=mixing?floorFocus.item:model.held;
                return new KitchenProcessingSnapshot{target=item,task=mixing?model.MixWorkName(item):"filling",progress=item.progress/model.ProcessingDuration(item),visible=allowed&&processingLocked};
            }
            return result;
        }
    }
    [DefaultExecutionOrder(2450)]
    internal sealed class ProcessingKitchenBridge:MonoBehaviour
    {
        KitchenGame game;RectTransform canvas,rect;object target;string task;int generation;
        internal ProcessingProgressView Page {get;private set;}
        internal bool IsVisible=>Page&&Page.IsVisible;
        internal void Bind(KitchenGame owner,Canvas host,ProcessingProgressView page){game=owner;canvas=(RectTransform)host.transform;Page=page;rect=(RectTransform)page.transform;Refresh();}
        void LateUpdate()=>Refresh();
        internal void Refresh()
        {
            if(!game||!Page)return;
            var snapshot=game.ReadProcessingSnapshot();
            if(!ReferenceEquals(target,snapshot.target)||task!=snapshot.task){target=snapshot.target;task=snapshot.task;generation++;}
            // Normalized progress also supports the existing 4/6-second batter batches.
            // The page owns no timer and never issues a completion command.
            Page.ApplyNormalized("process:"+generation,snapshot.progress,snapshot.visible,game.Paused);
            float scale=Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=new Vector2(0,-148)*scale;rect.localScale=Vector3.one*(scale*.5f);
        }
    }
}
