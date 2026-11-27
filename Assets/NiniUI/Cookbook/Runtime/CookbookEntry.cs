using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.Events;

namespace NiniUI.Cookbook
{
    public sealed class CookbookEntry : MonoBehaviour
    {
        public BasicButtonInteraction motion;
        public UnityEvent onOpenRequested = new UnityEvent();
        public UnityEvent onUiClickRequested = new UnityEvent();
        void Awake() { motion.onActivated.AddListener(RequestOpen); }
        void OnDestroy() { if(motion)motion.onActivated.RemoveListener(RequestOpen); }
        void RequestOpen() { onUiClickRequested.Invoke(); onOpenRequested.Invoke(); }
        public void SetAvailable(bool value) { motion.CancelPending(); motion.GetComponent<UnityEngine.UI.Button>().interactable=value; }
    }
}
