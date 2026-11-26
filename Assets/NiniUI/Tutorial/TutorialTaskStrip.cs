using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Tutorial
{
    public sealed class TutorialTaskStrip : MonoBehaviour
    {
        public RectTransform[] slots;
        public Text[] titles, hints, numbers;
        public GameObject[] numberBadges;
        public float transitionSeconds = .26f;
        public bool IsTransitioning { get; private set; }
        public int CompletedTransitions { get; private set; }
        public int VisibleSlot { get; private set; }
        public string RequestedTitle { get; private set; }
        string pendingTitle, pendingHint;
        int pendingNumber;
        Coroutine motion;
        bool initialized;

        public void Present(string title, string hint, int number)
        {
            bool hidden = string.IsNullOrEmpty(title) || title == "隐藏";
            RequestedTitle = hidden ? "" : title;
            if (hidden)
            {
                if (motion != null) StopCoroutine(motion);
                motion = null; IsTransitioning = false; initialized = false;
                gameObject.SetActive(false); return;
            }
            gameObject.SetActive(true);
            pendingTitle = title; pendingHint = hint == "隐藏" ? "" : hint; pendingNumber = number;
            if (!initialized)
            {
                initialized = true; VisibleSlot = 0; Fill(0);
                slots[0].anchoredPosition = Vector2.zero; slots[0].gameObject.SetActive(true);
                slots[1].gameObject.SetActive(false); return;
            }
            if (motion == null && (titles[VisibleSlot].text != pendingTitle || hints[VisibleSlot].text != pendingHint || numbers[VisibleSlot].text != number.ToString()))
                motion = StartCoroutine(Swap());
        }
        void Fill(int index)
        {
            titles[index].text = pendingTitle; hints[index].text = pendingHint;
            numbers[index].text = pendingNumber.ToString(); numberBadges[index].SetActive(pendingNumber > 0);
        }
        IEnumerator Swap()
        {
            IsTransitioning = true;
            do
            {
                int old = VisibleSlot, next = 1 - old;
                Fill(next); slots[next].gameObject.SetActive(true);
                float elapsed = 0, height = ((RectTransform)transform).rect.height;
                while (elapsed < transitionSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / transitionSeconds));
                    slots[old].anchoredPosition = Vector2.up * (height * t);
                    slots[next].anchoredPosition = Vector2.down * (height * (1 - t));
                    yield return null;
                }
                slots[old].gameObject.SetActive(false); slots[next].anchoredPosition = Vector2.zero;
                VisibleSlot = next; CompletedTransitions++;
            } while (titles[VisibleSlot].text != pendingTitle || hints[VisibleSlot].text != pendingHint || numbers[VisibleSlot].text != pendingNumber.ToString());
            IsTransitioning = false; motion = null;
        }
        void OnDisable()
        {
            StopAllCoroutines(); motion = null; IsTransitioning = false; initialized = false;
        }
    }
}
