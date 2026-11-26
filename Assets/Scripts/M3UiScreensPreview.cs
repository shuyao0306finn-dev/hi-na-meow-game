using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>Standalone M3 UI preview. No KitchenGame, persistence or production bindings.</summary>
    public sealed class M3UiScreensPreview : MonoBehaviour
    {
        [SerializeField] GameObject mainMenuPrefab;
        [SerializeField] GameObject settingsPrefab;
        [SerializeField] GameObject tabletPrefab;

        public GameObject MainMenuPage { get; private set; }
        public GameObject SettingsPage { get; private set; }
        public GameObject TabletPage { get; private set; }

        static readonly string[] TabletPaths = { "Frame/Desktop", "Frame/Settings", "Frame/Reviews", "Frame/Unlocks", "Frame/Supply", "Frame/Ranking" };
        static readonly string[] TabletTitles = { "营业终端", "设置", "顾客评价", "配方上新", "原料订货", "本地排行" };
        readonly List<string> checks = new List<string>();
        Font font;
        Canvas canvas;
        Camera previewCamera;
        Button[] tabletTiles;
        Button lightButton, bgmButton, vol0, volMinus, volPlus, vol100;
        Text lightLabel, bgmLabel, volumeText;
        RectTransform volumeBar, volumeFill;
        bool lightsOn = true, bgmOn = true;
        int volume = 60, currentTabletApp;
        bool smoke;
        string evidence;
        int failures;

        void Start()
        {
            smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-ui-screens-smoke") >= 0;
            evidence = Argument("-evidence-dir");
            try { BuildPreview(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                checks.Add("BOOT,FAIL," + error.GetType().Name);
                PersistChecks();
                if (smoke) Application.Quit(1);
            }
        }

        void BuildPreview()
        {
            if (mainMenuPrefab == null || settingsPrefab == null || tabletPrefab == null)
                throw new InvalidOperationException("Main menu, settings and tablet prefab references are required.");
            font = CreateFont();
            var root = new GameObject("M3 UI Screens Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var cameraRoot = new GameObject("M3 UI Screens Camera", typeof(Camera));
            previewCamera = cameraRoot.GetComponent<Camera>();
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0.08f, 0.11f, 0.10f);
            previewCamera.transform.position = new Vector3(0f, 0f, -10f);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = previewCamera;
            canvas.planeDistance = 1f;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            if (EventSystem.current == null)
                new GameObject("M3 UI Screens EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            MainMenuPage = InstantiatePage(mainMenuPrefab, root.transform);
            SettingsPage = InstantiatePage(settingsPrefab, root.transform);
            TabletPage = InstantiatePage(tabletPrefab, root.transform);
            foreach (MonoBehaviour behaviour in TabletPage.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null && behaviour.GetType().Name == "TabletView") behaviour.enabled = false;

            WireMainMenu();
            WireSettings();
            WireTablet();
            PrepareTabletCopy();
            RefreshSettings();
            AddToolbar(root.transform);
            Show(0);
            if (smoke) StartCoroutine(Guard(SmokeRoutine()));
        }

        GameObject InstantiatePage(GameObject prefab, Transform parent)
        {
            GameObject page = Instantiate(prefab, parent, false);
            RectTransform rect = (RectTransform)page.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            foreach (Text text in page.GetComponentsInChildren<Text>(true))
                if (font != null) text.font = font;
            foreach (Animator animator in page.GetComponentsInChildren<Animator>(true))
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            return page;
        }

        void WireMainMenu()
        {
            Wire(MainMenuPage.transform, "StartButton", () => Show(2));
            Wire(MainMenuPage.transform, "SettingsButton", () => Show(1));
            Wire(MainMenuPage.transform, "QuitButton", () => TrySetText(MainMenuPage.transform, "Subtitle", "预览已结束；关闭窗口即可退出。"));
        }

        void WireSettings()
        {
            Wire(SettingsPage.transform, "SettingsPage/LightButton", ToggleLights);
            Wire(SettingsPage.transform, "SettingsPage/BgmButton", ToggleBgm);
            Wire(SettingsPage.transform, "SettingsPage/Vol0", () => SetVolume(0));
            Wire(SettingsPage.transform, "SettingsPage/VolMinus", () => SetVolume(volume - 10));
            Wire(SettingsPage.transform, "SettingsPage/VolPlus", () => SetVolume(volume + 10));
            Wire(SettingsPage.transform, "SettingsPage/Vol100", () => SetVolume(100));
            Wire(SettingsPage.transform, "SettingsPage/BackButton", () => Show(0));
            lightLabel = LabelOf(SettingsPage.transform, "SettingsPage/LightButton");
            bgmLabel = LabelOf(SettingsPage.transform, "SettingsPage/BgmButton");
            volumeText = Find(SettingsPage.transform, "SettingsPage/VolumeText").GetComponent<Text>();
            volumeBar = (RectTransform)Find(SettingsPage.transform, "SettingsPage/VolumeBar");
            volumeFill = (RectTransform)Find(SettingsPage.transform, "SettingsPage/VolumeBar/VolumeFill");
            vol0 = Find(SettingsPage.transform, "SettingsPage/Vol0").GetComponent<Button>();
            volMinus = Find(SettingsPage.transform, "SettingsPage/VolMinus").GetComponent<Button>();
            volPlus = Find(SettingsPage.transform, "SettingsPage/VolPlus").GetComponent<Button>();
            vol100 = Find(SettingsPage.transform, "SettingsPage/Vol100").GetComponent<Button>();
        }

        void WireTablet()
        {
            Find(TabletPage.transform, "Scrim").gameObject.SetActive(true);
            Find(TabletPage.transform, "Frame").gameObject.SetActive(true);
            Wire(TabletPage.transform, "Frame/Back", () => { if (currentTabletApp == 0) Show(0); else OpenTabletApp(0); });
            Wire(TabletPage.transform, "Frame/Settings/LightButton", ToggleLights);
            Wire(TabletPage.transform, "Frame/Settings/BgmButton", ToggleBgm);
            Wire(TabletPage.transform, "Frame/Settings/Vol0", () => SetVolume(0));
            Wire(TabletPage.transform, "Frame/Settings/VolMinus", () => SetVolume(volume - 10));
            Wire(TabletPage.transform, "Frame/Settings/VolPlus", () => SetVolume(volume + 10));
            Wire(TabletPage.transform, "Frame/Settings/Vol100", () => SetVolume(100));
            tabletTiles = new Button[5];
            for (int i = 0; i < tabletTiles.Length; i++)
            {
                int app = i + 1;
                Transform tile = Find(TabletPage.transform, "Frame/Desktop/Tile" + i);
                tabletTiles[i] = tile.GetComponentInChildren<Button>(true);
                if (tabletTiles[i] == null) throw new InvalidOperationException("Tablet tile button missing: " + i);
                tabletTiles[i].onClick.AddListener(() => Safe(() => OpenTabletApp(app)));
            }
        }

        public void Show(int page)
        {
            if (MainMenuPage == null || SettingsPage == null || TabletPage == null) return;
            MainMenuPage.SetActive(page == 0);
            SettingsPage.SetActive(page == 1);
            TabletPage.SetActive(page == 2);
            if (page == 0) Replay(MainMenuPage);
            if (page == 1)
            {
                Replay(SettingsPage);
                Transform inner = SettingsPage.transform.Find("SettingsPage");
                if (inner != null) Replay(inner.gameObject);
                RefreshSettings();
            }
            if (page == 2)
            {
                Replay(TabletPage);
                OpenTabletApp(0);
            }
        }

        public void OpenTabletApp(int app)
        {
            if (TabletPage == null || app < 0 || app >= TabletPaths.Length) return;
            currentTabletApp = app;
            for (int i = 0; i < TabletPaths.Length; i++)
            {
                Transform node = TabletPage.transform.Find(TabletPaths[i]);
                if (node == null) continue;
                node.gameObject.SetActive(i == app);
                if (i == app) Replay(node.gameObject);
            }
            TrySetText(TabletPage.transform, "Frame/Title", TabletTitles[app]);
            string hint = app == 0 ? "选择软件进入；本页为独立演示。" : "预览内容仅用于检查界面与交互。";
            TrySetText(TabletPage.transform, "Frame/Hint", hint);
            RefreshTabletCopy(app);
        }

        void PrepareTabletCopy()
        {
            string[] names = { "设置", "评价", "上新", "订货", "排行" };
            string[] badges = { "灯光与音量", "顾客留言", "菜谱解锁", "原料补货", "本地名次" };
            for (int i = 0; i < 5; i++)
            {
                TrySetText(TabletPage.transform, "Frame/Desktop/Tile" + i + "/Name", names[i]);
                TrySetText(TabletPage.transform, "Frame/Desktop/Tile" + i + "/Badge", badges[i]);
            }
            TrySetText(TabletPage.transform, "Frame/Settings/SectionTitle", "门店设置");
            TrySetText(TabletPage.transform, "Frame/Settings/VolumeCaption", "环境音量");
            TrySetText(TabletPage.transform, "Frame/Settings/Footer", "预览中的设置不会写入存档。");
            TrySetText(TabletPage.transform, "Frame/Reviews/SectionTitle", "顾客评价");
            TrySetText(TabletPage.transform, "Frame/Reviews/Summary", "暂无评价 · 开店后，顾客的留言会显示在这里");
            TrySetText(TabletPage.transform, "Frame/Unlocks/SectionTitle", "配方上新");
            TrySetText(TabletPage.transform, "Frame/Unlocks/Caption", "完成教学后逐步开放");
            TrySetText(TabletPage.transform, "Frame/Unlocks/Footer", "预览演示：解锁状态不会保存。");
            TrySetText(TabletPage.transform, "Frame/Supply/SectionTitle", "原料订货");
            TrySetText(TabletPage.transform, "Frame/Supply/Caption", "今日可订清单");
            TrySetText(TabletPage.transform, "Frame/Supply/Note", "本地演示不会扣款或送货。");
            TrySetText(TabletPage.transform, "Frame/Ranking/SectionTitle", "本地排行");
            TrySetText(TabletPage.transform, "Frame/Ranking/Big", "第 3 名");
            TrySetText(TabletPage.transform, "Frame/Ranking/Body", "按本地记录展示。\n预览数据不会保存。");
            string[] unlockNames = { "土豆", "火腿", "肉松", "草莓", "巧克力", "奶油" };
            for (int i = 0; i < unlockNames.Length; i++)
            {
                TrySetText(TabletPage.transform, "Frame/Unlocks/Row" + i + "/RowName", unlockNames[i]);
                TrySetText(TabletPage.transform, "Frame/Unlocks/Row" + i + "/RowStatus", i < 2 ? "已掌握" : "待解锁");
            }
            string[] supplyNames = { "面粉", "土豆", "火腿", "肉松", "草莓", "巧克力", "奶油" };
            for (int i = 0; i < supplyNames.Length; i++)
            {
                TrySetText(TabletPage.transform, "Frame/Supply/Row" + i + "/RowName", supplyNames[i]);
                TrySetText(TabletPage.transform, "Frame/Supply/Row" + i + "/RowPrice", CommerceState.PackPriceOf((SupplySku)i) + " 条");
                TrySetText(TabletPage.transform, "Frame/Supply/Row" + i + "/RowQty", "0");
                TrySetText(TabletPage.transform, "Frame/Supply/Row" + i + "/RowStock", "库存 " + (8 + i));
            }
        }

        void RefreshTabletCopy(int app)
        {
            if (app != 1) return;
            TrySetText(TabletPage.transform, "Frame/Settings/VolumeText", volume + " %");
            LabelOf(TabletPage.transform, "Frame/Settings/LightButton").text = lightsOn ? "店灯：开（点此关灯）" : "店灯：关（点此开灯）";
            LabelOf(TabletPage.transform, "Frame/Settings/BgmButton").text = bgmOn ? "环境音乐：开（点此关）" : "环境音乐：关（点此开）";
            RectTransform bar = (RectTransform)Find(TabletPage.transform, "Frame/Settings/VolumeBar");
            RectTransform fill = (RectTransform)Find(TabletPage.transform, "Frame/Settings/VolumeBar/VolumeFill");
            fill.sizeDelta = new Vector2(bar.rect.width * volume / 100f, fill.sizeDelta.y);
        }

        void ToggleLights()
        {
            lightsOn = !lightsOn;
            RefreshTabletCopy(1);
            if (lightLabel != null) lightLabel.text = lightsOn ? "店灯：开（点此关灯）" : "店灯：关（点此开灯）";
            TrySetText(SettingsPage.transform, "SettingsPage/Footer/FooterText", lightsOn ? "店灯已打开。仅影响本次预览。" : "店灯已关闭。仅影响本次预览。");
        }

        void ToggleBgm()
        {
            bgmOn = !bgmOn;
            RefreshTabletCopy(1);
            if (bgmLabel != null) bgmLabel.text = bgmOn ? "环境音乐：开（点此关）" : "环境音乐：关（点此开）";
            TrySetText(SettingsPage.transform, "SettingsPage/Footer/FooterText", bgmOn ? "环境音乐已打开。仅影响本次预览。" : "环境音乐已关闭。仅影响本次预览。");
        }

        void SetVolume(int value)
        {
            volume = Mathf.Clamp(value, 0, 100);
            RefreshSettings();
            RefreshTabletCopy(1);
            TrySetText(SettingsPage.transform, "SettingsPage/Footer/FooterText", "音量已设为 " + volume + "%。仅影响本次预览。");
        }

        void RefreshSettings()
        {
            if (volumeText == null || volumeFill == null || volumeBar == null) return;
            volumeText.text = volume + " %";
            float width = volumeBar.rect.width;
            if (width <= 0f) width = 760f;
            Vector2 size = volumeFill.sizeDelta;
            size.x = width * volume / 100f;
            volumeFill.sizeDelta = size;
            if (vol0 != null) vol0.interactable = volume > 0;
            if (volMinus != null) volMinus.interactable = volume > 0;
            if (volPlus != null) volPlus.interactable = volume < 100;
            if (vol100 != null) vol100.interactable = volume < 100;
            if (lightLabel != null) lightLabel.text = lightsOn ? "店灯：开（点此关灯）" : "店灯：关（点此开灯）";
            if (bgmLabel != null) bgmLabel.text = bgmOn ? "环境音乐：开（点此关）" : "环境音乐：关（点此开）";
        }

        void AddToolbar(Transform parent)
        {
            var bar = new GameObject("Preview Toolbar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)bar.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 4f);
            rect.sizeDelta = new Vector2(650f, 34f);
            bar.GetComponent<Image>().color = new Color(0.10f, 0.15f, 0.13f, 0.92f);
            string[] labels = { "主菜单", "设置", "平板", "重播" };
            for (int i = 0; i < labels.Length; i++)
            {
                int action = i;
                Button button = CreateToolbarButton(bar.transform, labels[i], new Vector2(-246f + i * 164f, 0f));
                button.onClick.AddListener(() => Safe(() =>
                {
                    if (action < 3) Show(action);
                    else Replay(MainMenuPage.activeSelf ? MainMenuPage : SettingsPage.activeSelf ? SettingsPage : TabletPage);
                }));
            }
        }

        Button CreateToolbarButton(Transform parent, string label, Vector2 position)
        {
            var go = new GameObject("Preview " + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(152f, 26f);
            go.GetComponent<Image>().color = new Color(0.31f, 0.49f, 0.38f);
            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            RectTransform textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            Text text = textGo.GetComponent<Text>();
            text.font = font;
            text.text = "预览 · " + label;
            text.fontSize = 15;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.99f, 0.97f, 0.90f);
            text.raycastTarget = false;
            return go.GetComponent<Button>();
        }

        IEnumerator SmokeRoutine()
        {
            Time.timeScale = 0f;
            Screen.SetResolution(1440, 900, false);
            yield return new WaitForSecondsRealtime(0.12f);
            yield return CheckPageFade(0, "MAIN");
            yield return CheckButtonStates();
            yield return new WaitForSecondsRealtime(0.08f);
            if (CanCapture()) Capture("m3-main-1440x900.png");

            yield return CheckPageFade(1, "SETTINGS");
            Button light = lightButton != null ? lightButton : Find(SettingsPage.transform, "SettingsPage/LightButton").GetComponent<Button>();
            string beforeLight = lightLabel != null ? lightLabel.text : string.Empty;
            light.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.08f);
            Check("SETTINGS-LIGHT-FEEDBACK", lightLabel != null && lightLabel.text != beforeLight && lightLabel.text.Contains("关"));
            light.onClick.Invoke();
            Button bgm = bgmButton != null ? bgmButton : Find(SettingsPage.transform, "SettingsPage/BgmButton").GetComponent<Button>();
            string beforeBgm = bgmLabel != null ? bgmLabel.text : string.Empty;
            bgm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.08f);
            Check("SETTINGS-BGM-FEEDBACK", bgmLabel != null && bgmLabel.text != beforeBgm && bgmLabel.text.Contains("关"));
            bgm.onClick.Invoke();
            vol0.onClick.Invoke(); yield return new WaitForSecondsRealtime(0.05f);
            Check("SETTINGS-VOLUME-ZERO", volume == 0 && volumeText.text.StartsWith("0") && volumeFill.sizeDelta.x < 1f);
            volPlus.onClick.Invoke(); yield return new WaitForSecondsRealtime(0.05f);
            Check("SETTINGS-VOLUME-PLUS", volume == 10 && volumeText.text.StartsWith("10") && volumeFill.sizeDelta.x > 1f);
            vol100.onClick.Invoke(); yield return new WaitForSecondsRealtime(0.05f);
            Check("SETTINGS-VOLUME-MAX", volume == 100 && volumeText.text.StartsWith("100") && volumeFill.sizeDelta.x > 100f);
            SetVolume(60);
            yield return new WaitForSecondsRealtime(0.15f);
            if (CanCapture()) Capture("m3-settings-1440x900.png");
            Find(SettingsPage.transform, "SettingsPage/BackButton").GetComponent<Button>().onClick.Invoke();
            Check("SETTINGS-BACK-TO-MAIN", MainMenuPage.activeSelf && !SettingsPage.activeSelf);

            yield return CheckPageFade(2, "TABLET");
            Check("TABLET-DESKTOP-DEFAULT", TabletPage.transform.Find("Frame/Desktop").gameObject.activeInHierarchy);
            if (CanCapture()) Capture("m3-tablet-desktop-1440x900.png");
            string[] filenames = { "settings", "reviews", "unlocks", "supply", "ranking" };
            for (int i = 0; i < tabletTiles.Length; i++)
            {
                tabletTiles[i].onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.32f);
                Transform page = TabletPage.transform.Find(TabletPaths[i + 1]);
                CanvasGroup group = page != null ? page.GetComponent<CanvasGroup>() : null;
                Check("TABLET-APP-" + filenames[i].ToUpperInvariant(), page != null && page.gameObject.activeInHierarchy && group != null && Mathf.Abs(group.alpha - 1f) < 0.01f);
                if (CanCapture()) Capture("m3-tablet-" + filenames[i] + "-1440x900.png");
                OpenTabletApp(0);
                yield return new WaitForSecondsRealtime(0.14f);
            }
            tabletTiles[0].onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.32f);
            OpenTabletApp(0);
            yield return new WaitForSecondsRealtime(0.14f);
            tabletTiles[0].onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.32f);
            Transform reopened = TabletPage.transform.Find(TabletPaths[1]);
            Check("TABLET-APP-REOPEN", reopened.gameObject.activeInHierarchy && Mathf.Abs(reopened.GetComponent<CanvasGroup>().alpha - 1f) < 0.01f);
            Find(TabletPage.transform, "Frame/Settings/VolPlus").GetComponent<Button>().onClick.Invoke();
            Check("TABLET-SETTINGS-VOLUME-FEEDBACK", volume == 70 && Find(TabletPage.transform, "Frame/Settings/VolumeText").GetComponent<Text>().text.StartsWith("70"));
            Find(TabletPage.transform, "Frame/Back").GetComponent<Button>().onClick.Invoke();
            Check("TABLET-APP-BACK-TO-DESKTOP", currentTabletApp == 0 && TabletPage.transform.Find("Frame/Desktop").gameObject.activeInHierarchy);
            FinishSmoke();
        }

        IEnumerator CheckPageFade(int page, string name)
        {
            Show(page);
            yield return null;
            CanvasGroup group = PageAt(page).GetComponent<CanvasGroup>();
            float start = group != null ? group.alpha : 1f;
            yield return new WaitForSecondsRealtime(0.08f);
            Check(name + "-FADE-IN", group != null && group.alpha > start + 0.01f);
            yield return new WaitForSecondsRealtime(0.25f);
            Check(name + "-VISIBLE", group != null && Mathf.Abs(group.alpha - 1f) < 0.01f);
        }

        IEnumerator CheckButtonStates()
        {
            Show(0);
            yield return new WaitForSecondsRealtime(0.28f);
            if (EventSystem.current != null) EventSystem.current.enabled = false;
            Button button = Find(MainMenuPage.transform, "StartButton").GetComponent<Button>();
            Animator animator = button.GetComponent<Animator>();
            Image graphic = button.targetGraphic as Image;
            string[] states = { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" };
            float[] red = { 0.31f, 0.42f, 0.20f, 0.83f, 0.55f };
            for (int i = 0; i < states.Length; i++)
            {
                foreach (string state in states) animator.ResetTrigger(state);
                animator.SetTrigger(states[i]);
                yield return new WaitForSecondsRealtime(0.06f);
                animator.Update(0.01f);
                bool stateOk = animator.GetCurrentAnimatorStateInfo(0).IsName(states[i]);
                bool colorOk = graphic != null && Mathf.Abs(graphic.color.r - red[i]) < 0.04f;
                Check("BUTTON-" + states[i].ToUpperInvariant(), animator.updateMode == AnimatorUpdateMode.UnscaledTime && stateOk && colorOk);
            }
            foreach (string state in states) animator.ResetTrigger(state);
            animator.SetTrigger("Normal");
        }

        GameObject PageAt(int page) { return page == 0 ? MainMenuPage : page == 1 ? SettingsPage : TabletPage; }

        void Replay(GameObject page)
        {
            if (page == null) return;
            CanvasGroup group = page.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 0f;
            Animator animator = page.GetComponent<Animator>();
            if (animator != null)
            {
                animator.enabled = true;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.Rebind();
                animator.Update(0f);
            }
            else if (group != null) group.alpha = 1f;
        }

        bool CanCapture()
        {
            if (string.IsNullOrEmpty(evidence) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return false;
            Directory.CreateDirectory(evidence);
            return true;
        }

        void Capture(string filename)
        {
            if (!CanCapture()) return;
            var target = new RenderTexture(1440, 900, 24);
            var pixels = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                previewCamera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                previewCamera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0f, 0f, 1440f, 900f), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(evidence, filename), pixels.EncodeToPNG());
            }
            finally
            {
                previewCamera.targetTexture = null;
                RenderTexture.active = previous;
                target.Release();
                Destroy(target);
                Destroy(pixels);
            }
        }

        void FinishSmoke()
        {
            Time.timeScale = 1f;
            PersistChecks();
            Debug.Log("M3_UI_SCREENS_SMOKE_" + (failures == 0 ? "PASS" : "FAIL") + " checks=" + checks.Count + " failures=" + failures + "; independent preview only");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        void PersistChecks()
        {
            if (string.IsNullOrEmpty(evidence)) return;
            try
            {
                Directory.CreateDirectory(evidence);
                File.WriteAllLines(Path.Combine(evidence, "ui-screens-smoke.csv"), checks.ToArray());
            }
            catch (Exception error) { Debug.LogException(error); }
        }

        IEnumerator Guard(IEnumerator routine)
        {
            while (true)
            {
                bool next;
                object current = null;
                try { next = routine.MoveNext(); if (next) current = routine.Current; }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    checks.Add("RUNTIME,FAIL," + error.GetType().Name);
                    failures++;
                    PersistChecks();
                    Time.timeScale = 1f;
                    Application.Quit(1);
                    yield break;
                }
                if (!next) yield break;
                yield return current is IEnumerator ? Guard((IEnumerator)current) : current;
            }
        }

        void Check(string id, bool ok)
        {
            checks.Add(id + "," + (ok ? "PASS" : "FAIL"));
            if (!ok) { failures++; Debug.LogError("M3_UI_SCREENS_FAIL " + id); }
        }

        void Wire(Transform root, string path, Action action)
        {
            Transform node = Find(root, path);
            Button button = node.GetComponent<Button>();
            if (button == null) button = node.GetComponentInChildren<Button>(true);
            if (button == null) throw new InvalidOperationException("Button missing at " + path);
            button.onClick.AddListener(() => Safe(action));
        }

        void Safe(Action action)
        {
            try { action(); }
            catch (Exception error) { Debug.LogException(error); }
        }

        Text LabelOf(Transform root, string path)
        {
            Transform node = Find(root, path);
            return node.GetComponentInChildren<Text>(true);
        }

        bool TrySetText(Transform root, string path, string value)
        {
            Transform node = root.Find(path);
            if (node == null) return false;
            Text text = node.GetComponent<Text>();
            if (text == null) text = node.GetComponentInChildren<Text>(true);
            if (text == null) return false;
            text.text = value;
            if (font != null) text.font = font;
            return true;
        }

        Transform Find(Transform root, string path)
        {
            Transform found = root.Find(path);
            if (found == null) throw new InvalidOperationException("UI path missing: " + path);
            return found;
        }

        static Font CreateFont()
        {
            try { return Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 24); }
            catch (Exception)
            {
                try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (Exception) { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            }
        }

        static string Argument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        void OnDestroy()
        {
            if (smoke) Time.timeScale = 1f;
            if (font != null) Destroy(font);
        }
    }
}
