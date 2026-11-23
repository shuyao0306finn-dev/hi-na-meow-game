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
        public Vector3 AimPosition => transform.position + Vector3.up * 1.2f;

        public void BindLabel(TextMesh value) { label = value; }

        public void SetOpened(bool opened)
        {
            if (label != null) label.text = opened ? "已开门" : "F · 开门营业";
        }
    }
}
