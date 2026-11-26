using System;
using System.Collections;
using System.Collections.Generic;
using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.Cookbook
{
    [Serializable] public sealed class CookbookRequestEvent : UnityEvent<CookbookRequest> { }
    public sealed class CookbookPage : MonoBehaviour
    {
        public CookbookCatalog catalog;
        public CanvasGroup pageGroup;
        public RectTransform visualFrame, ingredientGrid, content, emptyPanel;
        public ScrollRect scroll;
        public Text recipeTitle, emptyText, bowlTip, scrollHint;
        public CookbookStepRow stepPrefab;
        public Image ingredientPrefab;
        public BasicButtonInteraction back, firstPlate, secondPlate;
        public Text firstPlateLabel, secondPlateLabel;
        public Image firstPlateVisual, secondPlateVisual;
        public UnityEvent onCloseRequested = new UnityEvent();
        public CookbookRequestEvent onPlateRequested = new CookbookRequestEvent();
        // Wire only one existing UI sound service. No AudioSource/audio manager is created here.
        public UnityEvent onUiClickRequested = new UnityEvent();
        public CookbookSnapshot Snapshot { get; private set; }
        public CookbookPlateView CurrentPlate { get; private set; }
        public string State { get; private set; } = "closed";
        public bool Visible { get; private set; }
        public IReadOnlyList<CookbookStepRow> Rows => rows;
        public int RawIconCount => iconObjects.Count;
        public bool HasMissingIcon { get; private set; }
        readonly List<CookbookStepRow> rows = new List<CookbookStepRow>();
        readonly List<GameObject> iconObjects = new List<GameObject>();
        Coroutine opening;
        string previousContentKey, previousOrderKey;
        bool listenersBound;
        float presentationScale=1;
        public void SetPresentationScale(float value){presentationScale=Mathf.Max(.01f,value);if(opening==null)visualFrame.localScale=Vector3.one*presentationScale;}

        void Awake()
        {
            BindListeners();
            bowlTip.text = catalog.Definition.leftPage.tip;
        }
        void BindListeners()
        {
            if (listenersBound) return;
            back.onActivated.AddListener(RequestClose);
            firstPlate.onActivated.AddListener(RequestFirst);
            secondPlate.onActivated.AddListener(RequestSecond);
            listenersBound = true;
        }
        void OnDestroy()
        {
            if (!listenersBound) return;
            back.onActivated.RemoveListener(RequestClose);
            firstPlate.onActivated.RemoveListener(RequestFirst);
            secondPlate.onActivated.RemoveListener(RequestSecond);
        }
        public void SetVisible(bool value)
        {
            if (opening != null) { StopCoroutine(opening); opening = null; }
            Visible = value;
            if (!value)
            {
                CancelButtons();
                pageGroup.alpha = 0; pageGroup.blocksRaycasts = false; pageGroup.interactable = false;
                gameObject.SetActive(false); State = "closed";
                return;
            }
            gameObject.SetActive(true);
            pageGroup.blocksRaycasts = true; pageGroup.interactable = true;
            State = CurrentPlate != null && CurrentPlate.valid ? "normal" : Snapshot == null || Snapshot.lines == null || Snapshot.lines.Count == 0 ? "empty" : "missing";
            opening = StartCoroutine(OpenVisual());
        }
        IEnumerator OpenVisual()
        {
            float t = 0;
            while (t < .16f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .16f));
                pageGroup.alpha = p;
                visualFrame.localScale = Vector3.one * (presentationScale*Mathf.Lerp(.985f, 1, p));
                yield return null;
            }
            pageGroup.alpha = 1; visualFrame.localScale = Vector3.one*presentationScale; opening = null;
        }
        void OnDisable()
        {
            opening = null; Visible = false;
            if (pageGroup) { pageGroup.blocksRaycasts = false; pageGroup.interactable = false; }
            CancelButtons();
        }
        void CancelButtons()
        { if(back) back.CancelPending(); if(firstPlate) firstPlate.CancelPending(); if(secondPlate) secondPlate.CancelPending(); }

        // Caller supplies the current selection. This view never owns delivery matching or persistence.
        public void ApplySnapshot(CookbookSnapshot snapshot)
        {
            Snapshot = snapshot;
            var line = snapshot?.lines?.Find(x => x.orderLineId == snapshot.selectedOrderLineId);
            string key = snapshot == null ? "empty" : snapshot.runId + "/" + snapshot.orderId + "/" + snapshot.selectedOrderLineId;
            float oldScroll = scroll.verticalNormalizedPosition;
            bool changed = previousContentKey != key;
            previousContentKey = key;
            ClearDynamic();
            bool hasLines = snapshot?.lines != null && snapshot.lines.Count > 0;
            firstPlate.gameObject.SetActive(hasLines && snapshot.lines.Count > 1);
            secondPlate.gameObject.SetActive(hasLines && snapshot.lines.Count > 1);
            string orderKey = snapshot == null ? null : snapshot.runId + "/" + snapshot.orderId;
            if (previousOrderKey != orderKey) CancelButtons();
            previousOrderKey = orderKey;
            firstPlate.GetComponent<Button>().interactable = hasLines;
            secondPlate.GetComponent<Button>().interactable = hasLines;
            SetTabVisual(firstPlateVisual, hasLines && line == snapshot.lines[0]);
            SetTabVisual(secondPlateVisual, hasLines && snapshot.lines.Count > 1 && line == snapshot.lines[1]);
            if (hasLines)
            {
                firstPlateLabel.text = "第1份" + (snapshot.lines[0].delivered ? " · 已交" : "");
                if (snapshot.lines.Count > 1) secondPlateLabel.text = "第2份" + (snapshot.lines[1].delivered ? " · 已交" : "");
            }
            CurrentPlate = null;
            if (hasLines && snapshot.lines.Count > 2)
            {
                ShowMessage(catalog.Definition.missingRecipeText, "missing");
                Debug.LogWarning("COOKBOOK_DISPLAY This template supports one or two order lines");
                return;
            }
            if (!hasLines)
            {
                ShowMessage(catalog.Definition.emptyText, "empty");
                return;
            }
            if (line == null)
            {
                ShowMessage(catalog.Definition.missingRecipeText, "missing");
                Debug.LogWarning("COOKBOOK_DISPLAY Missing selected orderLineId: " + snapshot.selectedOrderLineId);
                return;
            }
            CurrentPlate = catalog.Build(line);
            if (!CurrentPlate.valid)
            {
                ShowMessage(catalog.Definition.missingRecipeText, "missing");
                Debug.LogWarning("COOKBOOK_DISPLAY " + CurrentPlate.missingReason);
                return;
            }
            State = "normal";
            emptyPanel.gameObject.SetActive(false);
            scroll.gameObject.SetActive(true);
            recipeTitle.text = CurrentPlate.title;
            float titleHeight = Mathf.Max(62, recipeTitle.preferredHeight + 4);
            recipeTitle.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleHeight);
            float tabsTop = Mathf.Max(237, 163 + titleHeight + 11);
            firstPlate.GetComponent<RectTransform>().anchoredPosition = new Vector2(1014, -tabsTop);
            secondPlate.GetComponent<RectTransform>().anchoredPosition = new Vector2(1185, -tabsTop);
            DrawIcons(CurrentPlate.rawKeys);
            // Start below the optional plate tabs, keeping a readable height for single orders.
            float top = snapshot.lines.Count > 1 ? tabsTop + 63 : Mathf.Max(249, 163 + titleHeight + 24);
            scroll.GetComponent<RectTransform>().anchoredPosition = new Vector2(1014, -top);
            scroll.GetComponent<RectTransform>().sizeDelta = new Vector2(667, Mathf.Max(160, 830 - top));
            Canvas.ForceUpdateCanvases();
            float y = 5;
            foreach (var item in CurrentPlate.steps)
            {
                var row = Instantiate(stepPrefab, content);
                row.gameObject.SetActive(true);
                (row.transform as RectTransform).anchoredPosition = new Vector2(3, -y);
                y += row.Configure(rows.Count + 1, item, 636);
                rows.Add(row);
            }
            content.sizeDelta = new Vector2(648, Mathf.Max(y, scroll.viewport.rect.height));
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = changed ? 1 : oldScroll;
            scrollHint.gameObject.SetActive(content.rect.height > scroll.viewport.rect.height + 1);
        }
        void ShowMessage(string text, string state)
        {
            State = state; emptyPanel.gameObject.SetActive(true); emptyText.text = text;
            recipeTitle.text = ""; scroll.gameObject.SetActive(false); scrollHint.gameObject.SetActive(false);
        }
        void ClearDynamic()
        {
            foreach(var row in rows) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
            foreach(var icon in iconObjects) { icon.SetActive(false); Destroy(icon); }
            rows.Clear(); iconObjects.Clear(); HasMissingIcon = false;
        }
        void DrawIcons(List<string> keys)
        {
            if (keys.Count == 0) return;
            float gap = keys.Count <= 2 ? 45 : 21;
            float size = Mathf.Min(keys.Count <= 2 ? 168 : 135,
                (ingredientGrid.rect.width - gap * (keys.Count - 1)) / keys.Count);
            float startX = (ingredientGrid.rect.width - (keys.Count * size + (keys.Count - 1) * gap)) / 2;
            for (int i=0; i<keys.Count; i++)
            {
                var icon=Instantiate(ingredientPrefab,ingredientGrid);icon.gameObject.SetActive(true);
                // Image.preserveAspect aligns inside its rect using the rect pivot. A top-left
                // pivot made wide ingredients (ham/floss) sit above the tall ingredients.
                icon.rectTransform.pivot=new Vector2(.5f,.5f);
                icon.rectTransform.anchoredPosition=new Vector2(startX+i*(size+gap)+size/2,-ingredientGrid.rect.height/2);
                icon.rectTransform.sizeDelta=new Vector2(size,size);icon.sprite=catalog.RawIcon(keys[i]);icon.preserveAspect=true;
                if(!icon.sprite)
                {
                    HasMissingIcon=true;icon.color=Color.clear;
                    var text=new GameObject("MissingRawIcon",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                    text.transform.SetParent(icon.transform,false);var r=text.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
                    text.font=recipeTitle.font;text.fontSize=22;text.alignment=TextAnchor.MiddleCenter;text.color=new Color32(112,95,74,255);text.raycastTarget=false;
                    text.text="原料图待补";
                    Debug.LogWarning("COOKBOOK_DISPLAY Missing raw icon: "+keys[i]);
                }
                iconObjects.Add(icon.gameObject);
            }
        }
        static void SetTabVisual(Image visual,bool selected)
        { visual.color=selected?new Color32(245,201,123,255):new Color32(231,225,206,255); }
        public void ResetScroll() { scroll.StopMovement(); scroll.verticalNormalizedPosition=1; }
        void RequestClose() { onUiClickRequested.Invoke(); onCloseRequested.Invoke(); }
        void RequestFirst() => RequestPlate(0);
        void RequestSecond() => RequestPlate(1);
        void RequestPlate(int index)
        {
            if(!Visible || Snapshot?.lines==null || index>=Snapshot.lines.Count)return;
            var line=Snapshot.lines[index];
            onUiClickRequested.Invoke();
            onPlateRequested.Invoke(new CookbookRequest(Snapshot.runId,Snapshot.orderId,line.orderLineId,line.recipeId));
        }
    }
}
