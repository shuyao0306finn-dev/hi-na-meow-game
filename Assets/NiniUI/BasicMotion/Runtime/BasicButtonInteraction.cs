using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.BasicMotion
{
    [RequireComponent(typeof(Button))]
    public sealed class BasicButtonInteraction : BasicHoverDisplay, IPointerClickHandler
    {
        [Min(.01f)] public float clickSeconds = .22f;
        [Min(0)] public float bounceAmplitude = .06f;
        public bool disabledFeedback = true;
        public bool activateImmediately;
        public UnityEvent onActivated = new UnityEvent();
        public UnityEvent onUnavailable = new UnityEvent();
        public bool Busy { get; private set; }
        public Button Button { get; private set; }
        float elapsed, startingMultiplier;
        bool pendingAction, invoking;
        int completedFrame = -1;

        protected override void Awake() { base.Awake(); Button = GetComponent<Button>(); }

        // Explicit opt-in: connect Button.onClick to this method, then move the
        // original function to onActivated. No existing listeners are auto-edited.
        public void PlayAndInvoke() { TryActivate(); }
        public bool TryActivate()
        {
            if (!isActiveAndEnabled || !initialized || !visualTarget || !Button || !Button.IsInteractable() || Busy || invoking || completedFrame == Time.frameCount) return false;
            StartFeedback(!activateImmediately);
            if (activateImmediately) onActivated.Invoke();
            return true;
        }
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && disabledFeedback && Button && !Button.IsInteractable() && isActiveAndEnabled && !Busy && !invoking && completedFrame != Time.frameCount)
                StartFeedback(false);
        }
        void StartFeedback(bool activate)
        {
            Busy = true; pendingAction = activate; elapsed = 0;
            startingMultiplier = Hovered ? hoverMultiplier : 1;
        }
        protected override void Update()
        {
            if (!Busy) { base.Update(); return; }
            if (!visualTarget) { CancelPending(); return; }
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, clickSeconds));
            float end = Hovered ? hoverMultiplier : 1;
            visualTarget.localScale = OriginalScale * (Mathf.Lerp(startingMultiplier, end, t) + bounceAmplitude * Mathf.Sin(t * Mathf.PI));
            if (t < 1) return;
            bool activate = pendingAction;
            Busy = false; pendingAction = false; completedFrame = Time.frameCount;
            if (!isActiveAndEnabled || !Button) return;
            invoking = true;
            try
            {
                if (activate) { if (Button.IsInteractable()) onActivated.Invoke(); }
                else onUnavailable.Invoke();
            }
            finally { invoking = false; }
        }
        public void CancelPending()
        {
            Busy = false; pendingAction = false; elapsed = 0; ResetVisual();
        }
        protected override void OnDisable() { CancelPending(); }
    }
}
