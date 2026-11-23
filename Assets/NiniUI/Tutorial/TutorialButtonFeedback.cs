using UnityEngine;
using UnityEngine.EventSystems;

namespace NiniUI.Tutorial
{
    public sealed class TutorialButtonFeedback : MonoBehaviour, IPointerClickHandler
    {
        float elapsed = 1;
        public void OnPointerClick(PointerEventData _) { elapsed = 0; }
        void Update()
        {
            if (elapsed >= .24f) return;
            elapsed += Time.unscaledDeltaTime;
            transform.localScale = Vector3.one * (1 + .08f * Mathf.Sin(Mathf.Clamp01(elapsed / .24f) * Mathf.PI));
        }
        void OnDisable() { elapsed = 1; transform.localScale = Vector3.one; }
    }
}
