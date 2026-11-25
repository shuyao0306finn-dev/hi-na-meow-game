using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.ProcessingProgress
{
    public sealed class ProcessingTrackGraphic:MaskableGraphic
    {
        [Range(0,1)] public float progress;
        public Color outlineColor=new Color32(98,55,25,255);
        public Color paperColor=new Color32(255,247,226,255);
        public Color greenColor=new Color32(145,195,162,255);
        public float outlineWidth=4.5f,underHead=12;
        public Texture2D paperAtlas;
        public bool overlayFrame;
        public override Texture mainTexture=>paperAtlas?paperAtlas:base.mainTexture;
        public void SetProgress(float value)
        {
            value=float.IsNaN(value)?0:Mathf.Clamp01(value);
            if(progress==value)return;progress=value;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();Rect outer=rectTransform.rect;
            if(!overlayFrame)Strip(vh,outer,outlineColor*color,1,false);
            float edge=Mathf.Clamp(outlineWidth,0,Mathf.Min(outer.width,outer.height)/3);
            Rect inner=new Rect(outer.x+edge,outer.y+edge,outer.width-2*edge,outer.height-2*edge);
            Strip(vh,inner,(paperAtlas?Color.white:paperColor)*color,1,false);
            if(progress>0)
            {
                float hidden=Mathf.Clamp(underHead,0,inner.width);
                float end=(hidden+(inner.width-hidden)*progress)/inner.width;
                Strip(vh,inner,(paperAtlas?Color.white:greenColor)*color,end,true);
            }
        }
        void Strip(VertexHelper vh,Rect r,Color tint,float end,bool green)
        {
            if(r.width<=0||r.height<=0)return;
            const int steps=192;
            for(int i=0;i<steps;i++)
            {
                float a=(float)i/steps,b=Mathf.Min((float)(i+1)/steps,end);if(b<=a)break;
                int n=vh.currentVertCount;
                vh.AddVert(Point(r,a,false),tint,Uv(a,0,green));vh.AddVert(Point(r,a,true),tint,Uv(a,1,green));
                vh.AddVert(Point(r,b,true),tint,Uv(b,1,green));vh.AddVert(Point(r,b,false),tint,Uv(b,0,green));
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
        }
        static Vector2 Uv(float x,float y,bool green)=>new Vector2((green?.01f:.51f)+x*.48f,.01f+y*.98f);
        static Vector3 Point(Rect r,float t,bool upper)
        {
            float x=r.width*t,rad=Mathf.Min(r.height,r.width)/2,dy=r.height/2;
            if(x<rad)dy=Mathf.Sqrt(Mathf.Max(0,rad*rad-(x-rad)*(x-rad)));
            else if(x>r.width-rad)dy=Mathf.Sqrt(Mathf.Max(0,rad*rad-(x-r.width+rad)*(x-r.width+rad)));
            float roughness=(Mathf.Sin(t*183)+.5f*Mathf.Sin(t*377)+(upper?.25f:-.25f)*Mathf.Sin(t*97))*.7f*Mathf.Min(1,dy/5);
            return new Vector3(r.x+x,r.center.y+(upper?dy:-dy)+roughness);
        }
    }
}
