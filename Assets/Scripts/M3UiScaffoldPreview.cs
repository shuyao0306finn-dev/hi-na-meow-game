using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>Isolated asset preview scene. No KitchenGame, model commands or delivery overrides.</summary>
    public sealed class M3UiScaffoldPreview : MonoBehaviour
    {
        [SerializeField] GameObject selectionPrefab;
        [SerializeField] GameObject endPrefab;
        public GameObject SelectionPage { get; private set; }
        public GameObject EndPage { get; private set; }
        readonly List<string> checks = new List<string>();
        int failures;
        Font font;
        Canvas canvas;
        Camera previewCamera;
        bool smoke;
        string evidence;

        void Start()
        {
            smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-ui-scaffold-smoke") >= 0;
            evidence = Argument("-evidence-dir");
            if (selectionPrefab == null || endPrefab == null)
            { Debug.LogError("M3_UI_PREVIEW_MISSING_PREFAB"); if (smoke) Application.Quit(1); return; }
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 24);
            var root = new GameObject("Preview Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var cameraRoot = new GameObject("UI preview camera", typeof(Camera));
            previewCamera = cameraRoot.GetComponent<Camera>(); previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0.12f, 0.16f, 0.15f); previewCamera.transform.position = new Vector3(0f, 0f, -10f);
            canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = previewCamera; canvas.planeDistance = 1f;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 900f); scaler.matchWidthOrHeight = 0.5f;
            if (EventSystem.current == null) new GameObject("Preview EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            SelectionPage = Instantiate(selectionPrefab, root.transform, false);
            EndPage = Instantiate(endPrefab, root.transform, false);
            foreach (GameObject page in new[] { SelectionPage, EndPage })
            {
                RectTransform rect = (RectTransform)page.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
                foreach (Text text in page.GetComponentsInChildren<Text>(true)) text.font = font;
            }
            foreach (string id in new[] { "Cow", "Siamese", "Tabby", "OrangeWhite" })
            {
                string captured = id; Find(SelectionPage, id).GetComponent<Button>().onClick.AddListener(() => Select(captured));
            }
            Find(SelectionPage, "ConfirmButton").GetComponent<Button>().onClick.AddListener(() => Show(1));
            Find(SelectionPage, "QuitButton").GetComponent<Button>().onClick.AddListener(() => SetText(SelectionPage, "Status", "独立预览：退出按钮不执行游戏退出，可从下方切换页面。"));
            Find(EndPage, "ReplayButton").GetComponent<Button>().onClick.AddListener(() => Show(0));
            foreach (string id in new[] { "ReviewsButton", "RankingButton", "QuitButton" })
            {
                string captured = id; Find(EndPage, id).GetComponent<Button>().onClick.AddListener(() => SetText(EndPage, "RankMessage", "独立预览按钮反馈：" + captured));
            }
            AddToolbar(root.transform); Show(0);
            if (smoke) StartCoroutine(Guard(Smoke()));
        }

        void Select(string id)
        {
            foreach (string other in new[] { "Cow", "Siamese", "Tabby", "OrangeWhite" })
                Find(Find(SelectionPage, other).gameObject, "Selected").gameObject.SetActive(other == id);
            SetText(SelectionPage, "Status", "预览选中：" + id + "。Preview 灰框供替换真实 Sprite；未标记正式交付。");
        }

        public void Show(int mode)
        {
            if (SelectionPage == null || EndPage == null) return;
            SelectionPage.SetActive(mode == 0); EndPage.SetActive(mode != 0);
            Find(EndPage, "AwaitPanel").gameObject.SetActive(mode == 1);
            Find(EndPage, "EndOptionsPanel").gameObject.SetActive(mode == 2);
            foreach (CanvasGroup group in EndPage.GetComponentsInChildren<CanvasGroup>(true)) { group.blocksRaycasts = mode == 2; group.interactable = mode == 2; }
            SetText(SelectionPage, "PlayerName", "老板名（运行时文本）"); SetText(SelectionPage, "ShopName", "店名（运行时文本）");
            SetText(SelectionPage, "Status", "可编辑 UI 骨架 · 四猫真实 Sprite 待接入；页面、选中与按钮动效已连接。");
            SetText(EndPage, "AwaitMessage", "最后一笔款项待领取（预览文案）");
            SetText(EndPage, "AwaitRank", "未收款态 · 不拦截厨房操作 · 排名 999");
            SetText(EndPage, "DayMessage", "首日营业结束（预览文案）");
            SetText(EndPage, "ShopName", "店名由运行时写入");
            SetText(EndPage, "RankMessage", "名次、评价和结束文字均由原业务接口写入。");
        }

        void AddToolbar(Transform parent)
        {
            var bar = new GameObject("Preview controls - not game UI", typeof(RectTransform)); bar.transform.SetParent(parent, false);
            RectTransform rect = bar.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f); rect.anchoredPosition = new Vector2(0f, 2f); rect.sizeDelta = new Vector2(1000f, 26f);
            string[] labels = { "选猫页", "结束页：未收款", "结束页：已收款", "重播页面动画" };
            for (int i = 0; i < labels.Length; i++)
            {
                var go = new GameObject("Preview " + i, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(bar.transform, false);
                RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(i * 250f, 0f); r.sizeDelta = new Vector2(240f, 26f);
                go.GetComponent<Image>().color = new Color(0.16f, 0.22f, 0.2f);
                var label = new GameObject("Label", typeof(RectTransform), typeof(Text)); label.transform.SetParent(go.transform, false);
                RectTransform lr = (RectTransform)label.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
                Text t = label.GetComponent<Text>(); t.font = font; t.text = labels[i]; t.fontSize = 15; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
                int mode = i; go.GetComponent<Button>().onClick.AddListener(() => { if (mode < 3) Show(mode); else { GameObject page = SelectionPage.activeSelf ? SelectionPage : EndPage; page.SetActive(false); page.SetActive(true); } });
            }
        }

        IEnumerator Smoke()
        {
            Time.timeScale = 0f;
            Screen.SetResolution(1440, 900, false); yield return new WaitForSecondsRealtime(0.1f);
            Animator page = SelectionPage.GetComponent<Animator>(); page.Rebind(); page.Update(0f);
            float start = SelectionPage.GetComponent<CanvasGroup>().alpha;
            yield return new WaitForSecondsRealtime(0.1f);
            Check("PAGE-UNSCALED-ENTER", SelectionPage.GetComponent<CanvasGroup>().alpha > start + 0.01f);
            yield return new WaitForSecondsRealtime(0.25f);
            Check("PAGE-VISIBLE", Mathf.Abs(SelectionPage.GetComponent<CanvasGroup>().alpha - 1f) < 0.01f);
            Transform selected = Find(Find(SelectionPage, "OrangeWhite").gameObject, "Selected");
            float alpha = selected.GetComponent<CanvasGroup>().alpha; yield return new WaitForSecondsRealtime(0.25f);
            Check("SELECTED-PULSE-UNSCALED", Mathf.Abs(selected.GetComponent<CanvasGroup>().alpha - alpha) > 0.005f);
            Button card = Find(SelectionPage, "Cow").GetComponent<Button>();
            if (EventSystem.current != null) EventSystem.current.enabled = false;
            Animator buttonAnimator = card.GetComponent<Animator>();
            foreach (string trigger in new[] { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" }) buttonAnimator.ResetTrigger(trigger);
            buttonAnimator.SetTrigger("Highlighted"); yield return new WaitForSecondsRealtime(0.1f);
            Debug.Log("UI_PREVIEW_BUTTON_COLOR " + card.GetComponent<Image>().color + " highlighted=" + buttonAnimator.GetCurrentAnimatorStateInfo(0).IsName("Highlighted"));
            Check("BUTTON-HIGHLIGHT-ANIMATION", buttonAnimator.GetCurrentAnimatorStateInfo(0).IsName("Highlighted") && Mathf.Abs(card.GetComponent<Image>().color.r - 0.42f) < 0.03f);
            card.onClick.Invoke(); Check("SELECT-CARD-TOGGLES-MARKER", Find(card.gameObject, "Selected").gameObject.activeSelf && !selected.gameObject.activeSelf);
            yield return new WaitForSecondsRealtime(0.2f);
            if (CanCapture()) Capture("selection-1440x900.png");
            Show(1); yield return new WaitForSecondsRealtime(0.4f);
            Check("AWAIT-STATE", Find(EndPage, "AwaitPanel").gameObject.activeInHierarchy && !Find(EndPage, "EndOptionsPanel").gameObject.activeSelf);
            Check("AWAIT-NO-RAYCAST-BLOCK", Array.TrueForAll(EndPage.GetComponentsInChildren<CanvasGroup>(true), g => !g.blocksRaycasts && !g.interactable));
            if (CanCapture()) Capture("end-await-1440x900.png");
            Show(2); yield return new WaitForSecondsRealtime(0.4f);
            Check("END-OPTIONS-STATE", Find(EndPage, "EndOptionsPanel").gameObject.activeInHierarchy && !Find(EndPage, "AwaitPanel").gameObject.activeSelf);
            Check("END-OPTIONS-INTERACTIVE", EndPage.GetComponent<CanvasGroup>().interactable && EndPage.GetComponent<CanvasGroup>().blocksRaycasts);
            if (CanCapture()) Capture("end-options-1440x900.png");
            Find(EndPage, "ReplayButton").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f); Check("REOPEN-REPLAYS-ENTER", SelectionPage.activeInHierarchy && Mathf.Abs(SelectionPage.GetComponent<CanvasGroup>().alpha - 1f) < 0.01f);
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(evidence)) { Directory.CreateDirectory(evidence); File.WriteAllLines(Path.Combine(evidence, "ui-preview-smoke.csv"), checks); }
            Debug.Log("M3_UI_PREVIEW_SMOKE_" + (failures == 0 ? "PASS" : "FAIL") + " checks=" + checks.Count + " failures=" + failures + " scaffold-only; formal acceptance NOT_EXECUTED");
            Application.Quit(failures == 0 ? 0 : 1);
        }
        bool CanCapture()
        {
            if (string.IsNullOrEmpty(evidence) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return false;
            Directory.CreateDirectory(evidence); return true;
        }
        void Capture(string filename)
        {
            var target = new RenderTexture(1440, 900, 24);
            var pixels = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                previewCamera.targetTexture = target; Canvas.ForceUpdateCanvases(); previewCamera.Render();
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0f, 0f, 1440f, 900f), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(evidence, filename), pixels.EncodeToPNG());
            }
            finally { previewCamera.targetTexture = null; RenderTexture.active = previous; target.Release(); Destroy(target); Destroy(pixels); }
        }
        IEnumerator Guard(IEnumerator routine)
        {
            while (true)
            {
                bool next; object current = null;
                try { next = routine.MoveNext(); if (next) current = routine.Current; }
                catch (Exception error) { Debug.LogException(error); Time.timeScale = 1f; Application.Quit(1); yield break; }
                if (!next) yield break; yield return current;
            }
        }
        void Check(string id, bool ok) { checks.Add(id + "," + (ok ? "PASS" : "FAIL")); if (!ok) { failures++; Debug.LogError("UI_PREVIEW_FAIL " + id); } }
        static Transform Find(GameObject root, string name) { foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; throw new InvalidOperationException("Missing UI node: " + name); }
        static void SetText(GameObject root, string name, string value) { Find(root, name).GetComponent<Text>().text = value; }
        static string Argument(string key) { string[] args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        void OnDestroy() { if (smoke) Time.timeScale = 1f; if (font != null) Destroy(font); }
    }
}
