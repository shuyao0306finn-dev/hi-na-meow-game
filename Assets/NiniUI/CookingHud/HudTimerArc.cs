using UnityEngine;
using UnityEngine.UI;
namespace NiniUI.CookingHud {
 [RequireComponent(typeof(CanvasRenderer))]
 public class HudTimerArc:MaskableGraphic {
  public float remaining=1;
  public void SetRemaining(float value){value=Mathf.Clamp01(value);if(Mathf.Approximately(remaining,value))return;remaining=value;SetVerticesDirty();}
  protected override void OnPopulateMesh(VertexHelper vh){vh.Clear();int steps=Mathf.CeilToInt(96*remaining);if(steps==0)return;float outer=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.48f,inner=outer-16;
   for(int i=0;i<=steps;i++){float a=Mathf.PI*.5f-2*Mathf.PI*remaining*i/steps;var v=new Vector2(Mathf.Cos(a),Mathf.Sin(a));vh.AddVert(v*outer,color,Vector2.zero);vh.AddVert(v*inner,color,Vector2.zero);if(i>0){int n=i*2;vh.AddTriangle(n-2,n-1,n);vh.AddTriangle(n-1,n+1,n);}}
  }
 }
}
