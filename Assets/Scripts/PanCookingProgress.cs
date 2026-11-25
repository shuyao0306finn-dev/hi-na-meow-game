using NiniUI.BakingTimer;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>Two delivered views read the two real pans. No UI-owned cooking clock.</summary>
    [DefaultExecutionOrder(2400)]
    public sealed class PanCookingProgress:MonoBehaviour
    {
        KitchenGame game;
        Canvas host;
        RectTransform canvas;
        readonly BakingTimerView[] views=new BakingTimerView[2];
        readonly Item[] cakes=new Item[2];
        readonly int[] generations=new int[2];
        readonly Rect[] occupied=new Rect[2];
        public void Bind(KitchenGame owner,Canvas parent)
        {
            game=owner;host=parent;canvas=(RectTransform)parent.transform;
            var prefab=Resources.Load<GameObject>("UI/BakingTimerView");
            if(!prefab)throw new System.InvalidOperationException("Delivered baking timer prefab is missing.");
            for(int i=0;i<views.Length;i++)
            {
                var root=Instantiate(prefab,canvas,false);root.name="手绘饼锅计时 "+(i+1);
                views[i]=root.GetComponent<BakingTimerView>();
                views[i].Apply(BakingTiming.FromElapsed("PAN-"+i,0,false),true);
            }
        }
        void LateUpdate()=>Refresh();
        internal void Refresh()
        {
            if(!game||game.model==null)return;
            float scale=.4f*Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
            bool allowed=game.started&&!game.menuOpen&&!game.tablet.IsOpen&&!game.ColdStorageOpen&&!game.FirstDayModalOpen&&!game.IsBankrupt&&!game.BusinessSaveBlocked;
            for(int i=0;i<views.Length;i++)
            {
                var view=views[i];var spot=KitchenModel.BakingSpots[i];var cake=game.model.CakeInPan(spot);
                if(!ReferenceEquals(cakes[i],cake)){cakes[i]=cake;generations[i]++;}
                view.Apply(BakingTiming.FromElapsed("PAN-"+i+":"+generations[i],game.model.BakeTimeAt(spot),cake!=null&&allowed,game.Paused));
                var root=(RectTransform)view.transform;root.localScale=Vector3.one*scale;
                bool onScreen=false;
                if(game.world.stations.TryGetValue(spot,out var station))
                {
                    var projected=game.world.cameraView.WorldToScreenPoint(station.Placement()+Vector3.up*.3f);
                    onScreen=projected.z>0&&projected.x>=0&&projected.x<=Screen.width&&projected.y>=0&&projected.y<=Screen.height;
                    if(onScreen)
                    {
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,projected,host.renderMode==RenderMode.ScreenSpaceOverlay?null:host.worldCamera,out var point);
                        Vector2 size=root.rect.size*scale;point.y+=size.y/2+12;
                        point=Clamp(point,size);
                        var rect=new Rect(point-size/2,size);
                        if(i>0&&views[0].IsVisible&&rect.Overlaps(occupied[0]))
                        {
                            float above=occupied[0].yMax+12+size.y/2;
                            point.y=above+size.y/2<=canvas.rect.yMax-12?above:occupied[0].yMin-12-size.y/2;
                            point=Clamp(point,size);
                        }
                        root.anchoredPosition=point;occupied[i]=new Rect(point-size/2,size);
                    }
                }
                // Apply always receives actual time, even when another interface covers the kitchen.
                // At 20 seconds it snaps to full internally, then remains invisible.
                if(!onScreen||!view.WantsVisible)view.content.alpha=0;
            }
        }
        Vector2 Clamp(Vector2 point,Vector2 size)
        {
            var bounds=canvas.rect;float hx=size.x/2+12,hy=size.y/2+12;
            point.x=bounds.width>2*hx?Mathf.Clamp(point.x,bounds.xMin+hx,bounds.xMax-hx):bounds.center.x;
            point.y=bounds.height>2*hy?Mathf.Clamp(point.y,bounds.yMin+hy,bounds.yMax-hy):bounds.center.y;
            return point;
        }
        internal BakingTimerView View(int index)=>views[index];
        internal bool Visible(int index)=>views[index].IsVisible;
        internal float FillRatio(int index)=>views[index].TargetProgress;
        internal bool CardsOverlap=>views[0].IsVisible&&views[1].IsVisible&&occupied[0].Overlaps(occupied[1]);
    }
    public partial class KitchenGame {internal PanCookingProgress panCookingProgress;}
}
