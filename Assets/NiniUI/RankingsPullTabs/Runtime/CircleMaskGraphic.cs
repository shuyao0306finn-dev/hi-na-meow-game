using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.RankingsPullTabs
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CircleMaskGraphic:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();const int steps=96;float radius=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)/2;
            v.AddVert(Vector3.zero,color,Vector2.zero);
            for(int i=0;i<=steps;i++){float a=i*Mathf.PI*2/steps;v.AddVert(new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0),color,Vector2.zero);if(i>0)v.AddTriangle(0,i,i+1);}
        }
    }
}
