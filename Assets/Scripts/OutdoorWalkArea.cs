using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
 public sealed class OutdoorWalkArea:MonoBehaviour
 {
  public Rect footprint=new Rect(-9,4.25f,23,12.2f);
  public Collider[] groundSurfaces;
  public Collider[] perimeter;
  public Rect entranceCorridor=new Rect(4.2f,3.1f,3,1.2f);
  HashSet<Collider> surfaceSet;
  public bool Contains(Vector3 point)=>point.x>=footprint.xMin&&point.x<=footprint.xMax&&point.z>=footprint.yMin&&point.z<=footprint.yMax;
  public bool Supports(Collider surface,Vector3 point){
   if(!Contains(point)&&!entranceCorridor.Contains(new Vector2(point.x,point.z)))return false;
   if(surfaceSet==null)surfaceSet=new HashSet<Collider>(groundSurfaces??System.Array.Empty<Collider>());
   return surfaceSet.Contains(surface);
  }
  void OnDrawGizmosSelected(){
   Gizmos.color=new Color(.2f,1,.35f,.8f);Gizmos.DrawWireCube(new Vector3(footprint.center.x,.1f,footprint.center.y),new Vector3(footprint.width,.2f,footprint.height));
  }
 }
}
