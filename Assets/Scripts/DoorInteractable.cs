using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M4-D2：店门的独立命中体，不新增 Spot。只提供准星命中与瞄准点；
    /// 是否允许开门由 <see cref="KitchenGame.TryOpenDoor"/> 统一判定。
    /// </summary>
    public sealed class DoorInteractable : MonoBehaviour
    {
        TextMesh label;
        Transform leftHinge,rightHinge;
        public void BindDoors(Transform left, Transform right) {
            leftHinge = Hinge(left, true); rightHinge = Hinge(right, false);
        }
        Transform Hinge(Transform panel,bool left) {
            var bounds=panel.GetComponentInChildren<Renderer>().bounds;
            var hinge=new GameObject(left?"店门左铰链":"店门右铰链").transform;
            hinge.SetParent(transform,true);hinge.position=new Vector3(left?bounds.min.x:bounds.max.x,0,bounds.center.z);
            panel.SetParent(hinge,true);return hinge;
        }
        public Vector3 AimPosition => transform.position + Vector3.up * 1.2f;

        public void BindLabel(TextMesh value) { label = value; }

        public void SetOpened(bool opened)
        {
            if(leftHinge)leftHinge.localRotation=Quaternion.Euler(0,opened?85:0,0);
            if(rightHinge)rightHinge.localRotation=Quaternion.Euler(0,opened?-85:0,0);
            if(leftHinge)foreach(var hit in leftHinge.GetComponentsInChildren<Collider>())hit.enabled=!opened;
            if(rightHinge)foreach(var hit in rightHinge.GetComponentsInChildren<Collider>())hit.enabled=!opened;
            if (label != null) label.text = opened ? "已开门" : "F · 开门营业";
        }
    }
}
