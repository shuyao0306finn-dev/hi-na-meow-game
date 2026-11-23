using UnityEngine;
using UnityEngine.UI;
namespace MeowKitchen
{
    // One live clock per physical cake pan; reading tutorial dialogue never drives this bar.
    [DefaultExecutionOrder(2400)]
    public sealed class PanCookingProgress : MonoBehaviour
    {
        sealed class Bar { public RectTransform root, fill; public Text clock; }
        KitchenGame game;
        RectTransform canvas;
        readonly Bar[] bars = new Bar[2];
        public void Bind(KitchenGame owner, Canvas host)
        {
            game=owner;canvas=(RectTransform)host.transform;
            for(int i=0;i<bars.Length;i++) {
                var root=Rect("饼锅火候进度 "+(i+1),canvas,new Vector2(250,64));
                Image background=root.gameObject.AddComponent<Image>();background.color=new Color(.99f,.96f,.84f,.96f);background.raycastTarget=false;
                var track=Rect("进度底槽",root,new Vector2(224,13));track.anchoredPosition=new Vector2(0,-3);Image back=track.gameObject.AddComponent<Image>();back.color=new Color(.25f,.19f,.13f);back.raycastTarget=false;
                var fill=Rect("按真实秒数填充",track,new Vector2(0,9));fill.anchorMin=fill.anchorMax=fill.pivot=new Vector2(0,.5f);fill.anchoredPosition=new Vector2(2,0);
                Image ink=fill.gameObject.AddComponent<Image>();ink.raycastTarget=false;
                var clock=Label(root,"秒数",new Vector2(0,20),new Vector2(240,18),17);
                var names=new[]{"冒泡","熟了","焦了","燃火"};
                for(int n=0;n<4;n++) {
                    float x=-112+(n+1)*56;
                    var tick=Rect(names[n]+"节点",track,new Vector2(2,19));tick.anchoredPosition=new Vector2(x,0);Image line=tick.gameObject.AddComponent<Image>();line.color=new Color(.2f,.14f,.08f);line.raycastTarget=false;
                    Label(root,names[n],new Vector2(x,-23),new Vector2(53,18),14);
                }
                bars[i]=new Bar{root=root,fill=fill,clock=clock};root.gameObject.SetActive(false);
            }
        }
        RectTransform Rect(string name,Transform parent,Vector2 size) {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.sizeDelta=size;return rect;
        }
        Text Label(Transform parent,string value,Vector2 point,Vector2 size,int fontSize) {
            var rect=Rect(value,parent,size);rect.anchoredPosition=point;var text=rect.gameObject.AddComponent<Text>();text.font=game.world.chineseFont;text.fontSize=fontSize;text.text=value;text.alignment=TextAnchor.MiddleCenter;text.color=new Color(.2f,.14f,.08f);text.raycastTarget=false;return text;
        }
        void LateUpdate()=>Refresh();
        internal void Refresh() {
            if(!game||game.model==null)return;
            float scale=Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
            bool allowed=game.started&&!game.menuOpen&&!game.tablet.IsOpen&&!game.ColdStorageOpen&&!game.FirstDayModalOpen;
            for(int i=0;i<bars.Length;i++) {
                var spot=KitchenModel.BakingSpots[i];var bar=bars[i];int phase=game.model.PanPhase(spot);
                Vector3 world=game.world.stations[spot].Placement()+Vector3.up*.44f;
                Vector3 screen=game.world.cameraView.WorldToScreenPoint(world);
                bool show=allowed&&phase>=0&&phase<4&&screen.z>0&&screen.x>=0&&screen.x<=Screen.width&&screen.y>=0&&screen.y<=Screen.height;
                bar.root.gameObject.SetActive(show);if(!show)continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen,null,out var point);
                if(i>0&&bars[0].root.gameObject.activeSelf) {
                    var a=bars[0].root.anchoredPosition;
                    if(Mathf.Abs(point.x-a.x)<260*scale&&Mathf.Abs(point.y-a.y)<76*scale)point.y=a.y+78*scale;
                }
                bar.root.anchoredPosition=point;bar.root.localScale=Vector3.one*scale;
                float elapsed=game.model.BakeTimeAt(spot),end=game.model.config.bakingStageSeconds*4;
                bar.fill.sizeDelta=new Vector2(220*Mathf.Clamp01(elapsed/end),9);
                bar.fill.GetComponent<Image>().color=phase>=3?new Color(.88f,.22f,.12f):phase>=2?new Color(.94f,.67f,.16f):new Color(.42f,.7f,.48f);
                bar.clock.text=elapsed.ToString("0.0")+" / "+end.ToString("0")+" 秒";
            }
        }
        internal bool Visible(int index)=>bars[index].root.gameObject.activeInHierarchy;
        internal float FillRatio(int index)=>bars[index].fill.sizeDelta.x/220f;
    }
    public partial class KitchenGame { internal PanCookingProgress panCookingProgress; }
}
