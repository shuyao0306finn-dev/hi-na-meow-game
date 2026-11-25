using UnityEngine;
using UnityEngine.EventSystems;

namespace NiniUI.BasicMotion
{
    [DisallowMultipleComponent]
    public class BasicHoverDisplay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("Only this visual is scaled. Leave the hit area and layout object unchanged.")]
        public RectTransform visualTarget;
        [Min(1)] public float hoverMultiplier = 1.06f;
        [Min(.01f)] public float responseSpeed = 22;
        public bool Hovered { get; private set; }
        public Vector3 OriginalScale { get; private set; } = Vector3.one;
        protected bool initialized;

        protected virtual void Awake() { Initialize(); }
        void Initialize()
        {
            if (initialized) return;
            if (!visualTarget) visualTarget = transform as RectTransform;
            if (!visualTarget) { enabled = false; return; }
            OriginalScale = visualTarget.localScale;
            initialized = true;
        }
        public void OnPointerEnter(PointerEventData _) { if (isActiveAndEnabled) Hovered = true; }
        public void OnPointerExit(PointerEventData _) { Hovered = false; }
        protected virtual void Update()
        {
            if (!initialized || !visualTarget) return;
            var target = OriginalScale * (Hovered ? hoverMultiplier : 1);
            visualTarget.localScale = Vector3.Lerp(visualTarget.localScale, target, 1 - Mathf.Exp(-Time.unscaledDeltaTime * responseSpeed));
            if ((visualTarget.localScale - target).sqrMagnitude < .000001f) visualTarget.localScale = target;
        }
        public void ResetVisual()
        {
            Hovered = false;
            if (initialized && visualTarget) visualTarget.localScale = OriginalScale;
        }
        protected virtual void OnDisable() { ResetVisual(); }
        // Call explicitly after a host has intentionally changed its authored scale.
        public void CaptureOriginalScale()
        {
            Initialize();
            if (visualTarget) OriginalScale = visualTarget.localScale;
        }
    }
}
