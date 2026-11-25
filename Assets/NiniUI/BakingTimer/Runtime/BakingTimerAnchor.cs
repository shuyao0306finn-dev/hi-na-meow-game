using UnityEngine;

namespace NiniUI.BakingTimer
{
    // Optional screen-space following adapter. Does not choose the focused pan or read gameplay state.
    public sealed class BakingTimerAnchor:MonoBehaviour
    {
        public Camera worldCamera;
        public Transform target;
        public Canvas canvas;
        public BakingTimerView view;
        public Vector3 worldOffset=new Vector3(0,.25f,0);
        public Vector2 screenOffset=new Vector2(0,75);
        public float edgePadding=16;
        void LateUpdate()
        {
            if(!target||!worldCamera||!canvas||!view)return;
            var root=(RectTransform)transform;var parent=root.parent as RectTransform;if(!parent)return;
            Vector3 p=worldCamera.WorldToScreenPoint(target.position+worldOffset);
            view.content.alpha=p.z>0&&view.WantsVisible?1:0;
            if(p.z<=0)return;
            Vector2 local;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,p,canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,out local))return;
            local+=screenOffset;
            float hx=root.rect.width*Mathf.Abs(root.localScale.x)/2,hy=root.rect.height*Mathf.Abs(root.localScale.y)/2;
            var bounds=parent.rect;
            // Keep the whole widget on screen; tiny viewports fall back to parent centre.
            local.x=bounds.width>2*(hx+edgePadding)?Mathf.Clamp(local.x,bounds.xMin+hx+edgePadding,bounds.xMax-hx-edgePadding):bounds.center.x;
            local.y=bounds.height>2*(hy+edgePadding)?Mathf.Clamp(local.y,bounds.yMin+hy+edgePadding,bounds.yMax-hy-edgePadding):bounds.center.y;
            root.position=parent.TransformPoint(local);
        }
    }
}
