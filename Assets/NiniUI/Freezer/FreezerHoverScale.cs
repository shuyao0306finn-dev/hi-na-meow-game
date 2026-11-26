using UnityEngine;
using UnityEngine.EventSystems;

namespace NiniUI.Freezer
{
    // Decorative title hover. It deliberately has no click action or Button.
    public sealed class FreezerHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float hoverScale = 1.06f;
        public bool Hovered { get; private set; }
        Vector3 original = Vector3.one;
        void Awake() { original = transform.localScale; }
        public void OnPointerEnter(PointerEventData _) { Hovered = true; }
        public void OnPointerExit(PointerEventData _) { Hovered = false; }
        void Update()
        {
            var target = original * (Hovered ? hoverScale : 1);
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 22));
        }
        void OnDisable() { Hovered = false; transform.localScale = original; }
    }
}
