using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Cookbook
{
    public sealed class CookbookStepRow : MonoBehaviour
    {
        public Text number, title, body, controls;
        public float Configure(int index, CookbookStepView step, float width)
        {
            number.text = index.ToString();
            title.text = step.title + (step.repeatTotal > 1 && step.id != "RCP-ADD"
                ? "（第" + step.repeatIndex + "/" + step.repeatTotal + "轮）" : "");
            body.text = step.body;
            controls.text = step.keyHint;
            SetRect(title.rectTransform, 56, 1, width - 60, 44);
            float bodyHeight = Mathf.Max(37, body.preferredHeight + 5);
            SetRect(body.rectTransform, 56, 50, width - 66, bodyHeight);
            float controlHeight = Mathf.Max(30, controls.preferredHeight + 4);
            SetRect(controls.rectTransform, 56, 50 + bodyHeight + 7, width - 66, controlHeight);
            float height = 50 + bodyHeight + 7 + controlHeight + 27;
            (transform as RectTransform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return height;
        }
        static void SetRect(RectTransform r, float x, float y, float w, float h)
        { r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
    }
}
