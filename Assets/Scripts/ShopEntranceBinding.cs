using UnityEngine;
namespace MeowKitchen {
 // Authored references and route markers survive future artwork replacement.
 public sealed class ShopEntranceBinding:MonoBehaviour {
 public Transform leftDoor,rightDoor;
 public Vector3[] customerRoute;
 void OnDrawGizmosSelected(){
  if(customerRoute==null)return;Gizmos.color=Color.cyan;
  for(int i=0;i<customerRoute.Length;i++){Gizmos.DrawWireSphere(customerRoute[i]+Vector3.up*.12f,.22f);if(i>0)Gizmos.DrawLine(customerRoute[i-1]+Vector3.up*.12f,customerRoute[i]+Vector3.up*.12f);}
 }
 }
}
