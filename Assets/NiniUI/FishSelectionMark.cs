using UnityEngine;
using UnityEngine.UI;
namespace NiniUI {
// Temporary native UI mark approved by the owner; replaceable with Fish's PNG later.
[RequireComponent(typeof(CanvasRenderer))]
public class FishSelectionMark:MaskableGraphic {
 protected override void OnPopulateMesh(VertexHelper vh){
  vh.Clear();var dark=new Color(.29f,.19f,.12f);var orange=new Color(.88f,.48f,.20f);
  Disk(vh,22,dark);Disk(vh,17,orange);Stroke(vh,new Vector2(-8,0),new Vector2(-2,-6),4,dark);Stroke(vh,new Vector2(-2,-6),new Vector2(9,7),4,dark);
 }
 void Disk(VertexHelper v,float radius,Color col){int start=v.currentVertCount;v.AddVert(Vector2.zero,col,Vector2.zero);for(int i=0;i<12;i++){float a=i*Mathf.PI/6;v.AddVert(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius*(i%3==0?.96f:1),col,Vector2.zero);}for(int i=0;i<12;i++)v.AddTriangle(start,start+1+i,start+1+(i+1)%12);}
 void Stroke(VertexHelper v,Vector2 a,Vector2 b,float w,Color col){var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*w/2;int i=v.currentVertCount;foreach(var p in new[]{a+n,a-n,b-n,b+n})v.AddVert(p,col,Vector2.zero);v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);}
}
}
