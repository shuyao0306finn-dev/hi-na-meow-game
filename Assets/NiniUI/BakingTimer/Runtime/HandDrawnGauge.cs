using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.BakingTimer
{
    // UI geometry, not a simulation clock. Fill and marker share one displayed ratio.
    public sealed class HandDrawnGauge : MaskableGraphic
    {
        [Range(0,1)] public float progress;
        public bool gauge = true;
        public Color ink = new Color32(77,52,31,255);
        public Color fill = new Color32(128,181,155,255);
        public float outline = 5f;
        static readonly Color[] Zones = {
            new Color32(226,228,190,255), new Color32(250,226,167,255),
            new Color32(226,194,157,255), new Color32(235,181,161,255) };
        public void Refresh() => SetVerticesDirty();
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            Strip(vh,r,ink*color,0,1,false);
            if(!gauge)return;
            var inner=new Rect(r.x+outline,r.y+outline,r.width-2*outline,r.height-2*outline);
            Strip(vh,inner,Color.white,0,1,true);
            if(progress>0)Strip(vh,inner,fill,0,Mathf.Clamp01(progress),false);
        }
        static void Strip(VertexHelper vh,Rect r,Color tint,float start,float end,bool zones)
        {
            if(r.width<=0||r.height<=0)return;
            const int steps=192;
            for(int i=0;i<steps;i++)
            {
                float a=Mathf.Max(start,(float)i/steps),b=Mathf.Min(end,(float)(i+1)/steps);
                if(b<=a)continue;
                Color c=zones?Zones[Mathf.Min(3,(int)((a+b)*2))]:tint;
                int n=vh.currentVertCount;
                vh.AddVert(Point(r,a,false),c,Vector2.zero);vh.AddVert(Point(r,a,true),c,Vector2.zero);
                vh.AddVert(Point(r,b,true),c,Vector2.zero);vh.AddVert(Point(r,b,false),c,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
        }
        static Vector3 Point(Rect r,float t,bool top)
        {
            float x=t*r.width,rad=r.height/2,dy=rad;
            if(x<rad)dy=Mathf.Sqrt(Mathf.Max(0,rad*rad-(x-rad)*(x-rad)));
            else if(x>r.width-rad)dy=Mathf.Sqrt(Mathf.Max(0,rad*rad-(x-r.width+rad)*(x-r.width+rad)));
            float wobble=(Mathf.Sin(t*137f)+.5f*Mathf.Sin(t*311f))*.6f*Mathf.Min(1,dy/4);
            return new Vector3(r.x+x,r.center.y+(top?dy:-dy)+wobble);
        }
    }
}
