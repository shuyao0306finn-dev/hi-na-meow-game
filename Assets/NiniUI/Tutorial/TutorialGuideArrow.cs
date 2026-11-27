using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Tutorial
{
    public sealed class TutorialGuideArrow : MonoBehaviour
    {
        public RectTransform canvasRoot, content;
        public Text caption;
        public Vector2 targetOffset = new Vector2(-95, -70);
        public Transform Target { get; private set; }
        public Camera WorldCamera { get; private set; }
        bool permitted;
        public void Bind(Transform target, Camera camera, string label, bool visible)
        {
            Target = target; WorldCamera = camera; caption.text = label ?? ""; permitted = visible;
            Refresh();
        }
        void LateUpdate() => Refresh();
        void Refresh()
        {
            if (!permitted || !Target || !WorldCamera) { content.gameObject.SetActive(false); return; }
            Vector2 screen;
            bool inView;
            var targetRect = Target as RectTransform;
            var targetCanvas = targetRect ? targetRect.GetComponentInParent<Canvas>() : null;
            if(targetCanvas)
            {
                // HUD entries are canvas coordinates, not world-space kitchen props.
                Camera targetCamera=targetCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:targetCanvas.worldCamera;
                screen=RectTransformUtility.WorldToScreenPoint(targetCamera,targetRect.TransformPoint(targetRect.rect.center));
                inView=Target.gameObject.activeInHierarchy&&screen.x>=0&&screen.x<=Screen.width&&screen.y>=0&&screen.y<=Screen.height;
            }
            else
            {
                var point = WorldCamera.WorldToViewportPoint(Target.position);
                inView = point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1;
                screen=WorldCamera.WorldToScreenPoint(Target.position);
            }
            content.gameObject.SetActive(inView);
            if (!inView) return;
            var rootCanvas = canvasRoot.GetComponentInParent<Canvas>();
            Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, screen, uiCamera, out var local);
            local += targetOffset + new Vector2(0, Mathf.Sin(Time.unscaledTime * 3) * 4);
            var rect = canvasRoot.rect;
            local.x = Mathf.Clamp(local.x, rect.xMin + 100, rect.xMax - 100);
            local.y = Mathf.Clamp(local.y, rect.yMin + 370, rect.yMax - 180);
            content.anchoredPosition = local;
        }
    }
}
