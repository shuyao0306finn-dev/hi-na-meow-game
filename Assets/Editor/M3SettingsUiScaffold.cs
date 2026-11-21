using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings page handoff scaffold. Editor-only: builds an editable 1440x900 prefab,
/// shared-button instances and presentation-only Animator assets. It never touches
/// Tablet.prefab, runtime code, game rules or production JSON.
/// </summary>
public static class M3SettingsUiScaffold
{
    public const string PrefabFolder = "Assets/M3/UI/Settings";
    public const string PrefabPath = PrefabFolder + "/SettingsPage_TEMPLATE.prefab";
    public const string AnimationFolder = "Assets/M3/UI/Animation";
    public const string PageControllerPath = AnimationFolder + "/SettingsPage.controller";
    public const string PanelControllerPath = AnimationFolder + "/SettingsPanel.controller";
    public const string ButtonPrefabPath = "Assets/Resources/UI/Button.prefab";
    public const string ButtonAnimPath = "Assets/Resources/UI/ButtonAnim.controller";

    const string Menu = "Meow Kitchen/M3 接入/UI 预制体/";
    const float PageWidth = 1440f;
    const float PageHeight = 900f;
    const float Tolerance = 0.01f;

    static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 1f);
    static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f, 1f);
    static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f, 1f);
    static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f, 1f);
    static readonly Color Shell = new Color(0.95f, 0.93f, 0.84f, 1f);
    static readonly Color BarBack = new Color(0.78f, 0.80f, 0.70f, 1f);
    static readonly Color BarFill = new Color(0.31f, 0.49f, 0.38f, 1f);
    static readonly Color Backdrop = new Color(0.08f, 0.11f, 0.10f, 0.72f);
    static readonly Color FooterTint = new Color(0.89f, 0.87f, 0.78f, 0.72f);

    [MenuItem(Menu + "创建设置页骨架", false, 20)]
    public static void CreateMenu()
    {
        GameObject page = CreateOrLoad();
        if (page == null) return;
        Selection.activeObject = page;
        if (!OpenInPrefabStage())
        {
            EditorUtility.DisplayDialog("M3 UI 预制体",
                "设置页骨架已加载，但 Prefab Stage 打开失败：\n" + PrefabPath, "好");
        }
    }

    /// <summary>Only creates missing assets. Existing prefab and art edits are never overwritten.</summary>
    public static GameObject CreateOrLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[MeowKitchen][M3 Settings] Play Mode 中不能创建设置页骨架。");
            return null;
        }

        try
        {
            EnsureAnimationAssets();
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 Settings] 动画资产创建失败：" + error);
            return null;
        }

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        if (File.Exists(Path.GetFullPath(PrefabPath)))
        {
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;
            Debug.LogError("[MeowKitchen][M3 Settings] prefab 文件已存在但无法加载，拒绝覆盖：" + PrefabPath);
            return null;
        }

        GameObject page = null;
        try
        {
            page = BuildPage();
            EnsureFolder(PrefabFolder);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(page, PrefabPath);
            if (saved == null) throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset 返回空。");
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject reloaded = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (reloaded == null) throw new InvalidOperationException("保存后无法重新加载 prefab：" + PrefabPath);
            Selection.activeObject = reloaded;
            Debug.Log("[MeowKitchen][M3 Settings] 已生成设置页骨架：" + PrefabPath);
            return reloaded;
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 Settings] 设置页骨架生成失败：" + error);
            return null;
        }
        finally
        {
            if (page != null) UnityEngine.Object.DestroyImmediate(page);
        }
    }

    static GameObject BuildPage()
    {
        GameObject buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
        if (buttonPrefab == null)
            throw new InvalidOperationException("缺少共享按钮 prefab：" + ButtonPrefabPath);

        GameObject root = new GameObject("SettingsPage_TEMPLATE", typeof(RectTransform));
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = new Vector2(PageWidth, PageHeight);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.localScale = Vector3.one;
        root.layer = 5;
        ConfigureAnimator(root, PageControllerPath);

        GameObject panel = new GameObject("SettingsPage", typeof(RectTransform));
        panel.layer = 5;
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(root.transform, false);
        SetTopLeft(panelRect, 0f, 0f, PageWidth, PageHeight);
        panelRect.localScale = Vector3.one;
        ConfigureAnimator(panel, PanelControllerPath);

        Image backdrop = CreateImage(panel.transform, "Backdrop", Backdrop);
        Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;

        Image shell = CreateImage(panel.transform, "Shell", Shell);
        SetTopLeft(shell.rectTransform, 150f, 96f, 1140f, 708f);

        CreateText(panel.transform, "Title", "设置", 26, TextAnchor.MiddleLeft, Ink,
            214f, 286f, 1034f, 34f);

        CreateButton(buttonPrefab, panel.transform, "LightButton", "LightLabel",
            "店灯：开（点此关灯）", 214f, 342f, 320f, 52f);
        CreateButton(buttonPrefab, panel.transform, "BgmButton", "BgmLabel",
            "环境音乐：开（点此关）", 554f, 342f, 320f, 52f);

        CreateText(panel.transform, "VolumeCaption", "音乐音量", 18,
            TextAnchor.MiddleLeft, Muted, 214f, 414f, 1034f, 28f);

        Image bar = CreateImage(panel.transform, "VolumeBar", BarBack);
        SetTopLeft(bar.rectTransform, 214f, 452f, 760f, 26f);
        bar.raycastTarget = false;

        Image fill = CreateImage(bar.transform, "VolumeFill", BarFill);
        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.sizeDelta = new Vector2(456f, 0f);

        Text volumeText = CreateText(panel.transform, "VolumeText", "60 %", 24,
            TextAnchor.MiddleLeft, Ink, 990f, 448f, 230f, 32f);
        volumeText.supportRichText = false;

        CreateButton(buttonPrefab, panel.transform, "Vol0", "Label", "静音", 214f, 494f, 110f, 44f);
        CreateButton(buttonPrefab, panel.transform, "VolMinus", "Label", "−10", 336f, 494f, 110f, 44f);
        CreateButton(buttonPrefab, panel.transform, "VolPlus", "Label", "+10", 458f, 494f, 110f, 44f);
        CreateButton(buttonPrefab, panel.transform, "Vol100", "Label", "最大", 580f, 494f, 110f, 44f);

        Image footer = CreateImage(panel.transform, "Footer", FooterTint);
        SetTopLeft(footer.rectTransform, 214f, 560f, 1034f, 150f);
        Text footerText = CreateText(footer.transform, "FooterText",
            "调整店灯、环境音乐与音乐音量，找到适合你的营业氛围。",
            17, TextAnchor.UpperLeft, Muted, 20f, 18f, 994f, 112f);
        footerText.horizontalOverflow = HorizontalWrapMode.Wrap;

        CreateButton(buttonPrefab, panel.transform, "BackButton", "BackLabel",
            "返回", 1044f, 206f, 232f, 44f);

        ApplyFallbackFont(root);
        return root;
    }

    static Button CreateButton(GameObject prefab, Transform parent, string name, string labelName,
        string labelText, float x, float y, float width, float height)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.layer = parent.gameObject.layer;
        SetTopLeft((RectTransform)go.transform, x, y, width, height);

        Button button = go.GetComponent<Button>();
        if (button == null) throw new InvalidOperationException("共享按钮 prefab 缺 Button：" + name);
        ConfigureAnimator(go, ButtonAnimPath);

        Text label = go.GetComponentInChildren<Text>(true);
        if (label == null) throw new InvalidOperationException("共享按钮 prefab 缺文字子节点：" + name);
        label.gameObject.name = labelName;
        label.text = labelText;
        label.fontSize = 18;
        label.color = Paper;
        label.alignment = TextAnchor.MiddleCenter;
        label.supportRichText = false;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        Font font = EditorFont();
        if (font != null) label.font = font;
        return button;
    }

    public static bool Validate(GameObject page, out string[] problems)
    {
        var issues = new List<string>();
        if (page == null)
        {
            problems = new[] { "设置页骨架为空。" };
            return false;
        }

        RectTransform rootRect = page.transform as RectTransform;
        if (rootRect == null) issues.Add("根节点缺 RectTransform。");
        else CheckSize(rootRect, "根节点", PageWidth, PageHeight, issues);

        GameObject panel = FindPath(page, "SettingsPage");
        if (panel == null) issues.Add("缺少 SettingsPage 节点。");
        else
        {
            RectTransform panelRect = panel.transform as RectTransform;
            if (panelRect == null) issues.Add("SettingsPage 缺 RectTransform。");
            else CheckSize(panelRect, "SettingsPage", PageWidth, PageHeight, issues);
        }

        Require<Text>(page, "SettingsPage/Title", issues);
        Require<Button>(page, "SettingsPage/LightButton", issues);
        Require<Text>(page, "SettingsPage/LightButton/LightLabel", issues);
        Require<Button>(page, "SettingsPage/BgmButton", issues);
        Require<Text>(page, "SettingsPage/BgmButton/BgmLabel", issues);
        Require<Text>(page, "SettingsPage/VolumeCaption", issues);
        Require<Text>(page, "SettingsPage/VolumeText", issues);
        Require<RectTransform>(page, "SettingsPage/VolumeBar", issues);
        Require<RectTransform>(page, "SettingsPage/VolumeBar/VolumeFill", issues);
        Require<Button>(page, "SettingsPage/Vol0", issues);
        Require<Button>(page, "SettingsPage/VolMinus", issues);
        Require<Button>(page, "SettingsPage/VolPlus", issues);
        Require<Button>(page, "SettingsPage/Vol100", issues);
        Require<Button>(page, "SettingsPage/BackButton", issues);

        CheckTopLeft(page, "SettingsPage/Title", 214f, 286f, 1034f, 34f, issues);
        CheckTopLeft(page, "SettingsPage/LightButton", 214f, 342f, 320f, 52f, issues);
        CheckTopLeft(page, "SettingsPage/BgmButton", 554f, 342f, 320f, 52f, issues);
        CheckTopLeft(page, "SettingsPage/VolumeCaption", 214f, 414f, 1034f, 28f, issues);
        CheckTopLeft(page, "SettingsPage/VolumeBar", 214f, 452f, 760f, 26f, issues);
        CheckTopLeft(page, "SettingsPage/VolumeText", 990f, 448f, 230f, 32f, issues);
        CheckTopLeft(page, "SettingsPage/Vol0", 214f, 494f, 110f, 44f, issues);
        CheckTopLeft(page, "SettingsPage/VolMinus", 336f, 494f, 110f, 44f, issues);
        CheckTopLeft(page, "SettingsPage/VolPlus", 458f, 494f, 110f, 44f, issues);
        CheckTopLeft(page, "SettingsPage/Vol100", 580f, 494f, 110f, 44f, issues);
        CheckTopLeft(page, "SettingsPage/BackButton", 1044f, 206f, 232f, 44f, issues);

        GameObject fillNode = FindPath(page, "SettingsPage/VolumeBar/VolumeFill");
        if (fillNode != null)
        {
            RectTransform fillRect = fillNode.transform as RectTransform;
            if (fillRect != null)
            {
                if (!Near(fillRect.anchorMin, new Vector2(0f, 0f))
                    || !Near(fillRect.anchorMax, new Vector2(0f, 1f))
                    || !Near(fillRect.pivot, new Vector2(0f, 0.5f))
                    || !Near(fillRect.anchoredPosition, Vector2.zero)
                    || Mathf.Abs(fillRect.sizeDelta.x - 456f) > Tolerance)
                    issues.Add("VolumeFill 需保持左对齐拉伸契约：anchor 0,0-0,1 / pivot 0,0.5 / width=456。");
            }
        }

        RuntimeAnimatorController pageController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PageControllerPath);
        RuntimeAnimatorController panelController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PanelControllerPath);
        if (pageController == null) issues.Add("缺少 controller：" + PageControllerPath);
        if (panelController == null) issues.Add("缺少 controller：" + PanelControllerPath);
        CheckAnimator(page, pageController, "根节点", issues);
        CheckAnimator(panel, panelController, "SettingsPage", issues);

        RuntimeAnimatorController buttonController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ButtonAnimPath);
        if (buttonController == null) issues.Add("缺少共享按钮 controller：" + ButtonAnimPath);

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            string where = PathOf(button.transform);
            if (button.targetGraphic == null || !(button.targetGraphic is Image))
                issues.Add(where + " 缺同节点 Image。");
            if (button.transition != Selectable.Transition.Animation)
                issues.Add(where + " 应使用 Animation 过渡。");
            Animator animator = button.GetComponent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
                issues.Add(where + " 缺共享按钮 Animator。");
            else if (buttonController != null && animator.runtimeAnimatorController != buttonController)
                issues.Add(where + " 的 Animator 应引用 " + ButtonAnimPath + "。");
            if (button.onClick.GetPersistentEventCount() != 0)
                issues.Add(where + " 不得预挂业务 onClick。");
        }

        Text[] texts = page.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
            if (texts[i].font == null) issues.Add(PathOf(texts[i].transform) + " 缺字体。");

        if (page.GetComponentsInChildren<Collider>(true).Length != 0
            || page.GetComponentsInChildren<Collider2D>(true).Length != 0)
            issues.Add("设置页不得包含 Collider/Collider2D。");

        CheckClips(issues);

        problems = issues.ToArray();
        return issues.Count == 0;
    }

    static void CheckClips(List<string> issues)
    {
        if (!Directory.Exists(AnimationFolder))
        {
            issues.Add("缺少动画目录：" + AnimationFolder);
            return;
        }

        string[] clips = Directory.GetFiles(AnimationFolder, "Settings*.anim");
        if (clips.Length < 4) issues.Add("Settings 动画 clip 少于 4 个。");
        foreach (string raw in clips)
        {
            string path = raw.Replace('\\', '/');
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { issues.Add("无法加载 clip：" + path); continue; }
            if (AnimationUtility.GetAnimationEvents(clip).Length != 0)
                issues.Add(Path.GetFileName(path) + " 不得包含 AnimationEvent。");
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding binding = bindings[i];
                bool alpha = binding.type == typeof(CanvasGroup) && binding.propertyName == "m_Alpha";
                bool scale = binding.type == typeof(Transform)
                    && binding.propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal);
                if (!alpha && !scale)
                    issues.Add(Path.GetFileName(path) + " 含非表现属性：" + binding.propertyName);
            }
        }
    }

    static void CheckAnimator(GameObject target, RuntimeAnimatorController expected, string where,
        List<string> issues)
    {
        if (target == null) return;
        if (target.GetComponent<CanvasGroup>() == null) issues.Add(where + " 缺 CanvasGroup。");
        Animator animator = target.GetComponent<Animator>();
        if (animator == null)
        {
            issues.Add(where + " 缺 Animator。");
            return;
        }
        if (animator.runtimeAnimatorController == null) issues.Add(where + " 的 Animator 缺 controller。");
        else if (expected != null && animator.runtimeAnimatorController != expected)
            issues.Add(where + " 的 Animator controller 应为 " + expected.name + "。");
        if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
            issues.Add(where + " 的 Animator updateMode 应为 UnscaledTime。");
        if (animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            issues.Add(where + " 的 Animator cullingMode 应为 AlwaysAnimate。");
        if (animator.applyRootMotion) issues.Add(where + " 的 applyRootMotion 应为 false。");
    }

    static void Require<T>(GameObject page, string path, List<string> issues) where T : Component
    {
        GameObject node = FindPath(page, path);
        if (node == null) { issues.Add("缺少节点：" + path); return; }
        if (node.GetComponent<T>() == null) issues.Add(path + " 缺组件 " + typeof(T).Name + "。");
    }

    static void CheckTopLeft(GameObject page, string path, float x, float y, float width, float height,
        List<string> issues)
    {
        GameObject node = FindPath(page, path);
        if (node == null) return;
        RectTransform rect = node.transform as RectTransform;
        if (rect == null) { issues.Add(path + " 缺 RectTransform。"); return; }
        if (!Near(rect.anchorMin, new Vector2(0f, 1f))
            || !Near(rect.anchorMax, new Vector2(0f, 1f))
            || !Near(rect.pivot, new Vector2(0f, 1f))
            || !Near(rect.anchoredPosition, new Vector2(x, -y))
            || !Near(rect.sizeDelta, new Vector2(width, height)))
            issues.Add(path + " 布局应为 top-left (" + x + "," + y + ") size (" + width + "," + height + ")。");
    }

    static void CheckSize(RectTransform rect, string where, float width, float height, List<string> issues)
    {
        if (Mathf.Abs(rect.sizeDelta.x - width) > Tolerance || Mathf.Abs(rect.sizeDelta.y - height) > Tolerance)
            issues.Add(where + " 尺寸应为 " + width + "×" + height + "。");
    }

    static bool Near(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.x - b.x) <= Tolerance && Mathf.Abs(a.y - b.y) <= Tolerance;
    }

    static GameObject FindPath(GameObject page, string path)
    {
        Transform found = page.transform.Find(path);
        return found != null ? found.gameObject : null;
    }

    static void ConfigureAnimator(GameObject target, string controllerPath)
    {
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        Animator animator = target.GetComponent<Animator>();
        if (animator == null) animator = target.AddComponent<Animator>();
        animator.runtimeAnimatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
        if (animator.runtimeAnimatorController == null)
            throw new InvalidOperationException("缺少 UI controller：" + controllerPath);
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        animator.keepAnimatorControllerStateOnDisable = false;
    }

    public static void EnsureAnimationAssets()
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(AnimationFolder);

        AnimationClip pageEnter = EnsureClip(AnimationFolder + "/SettingsPageEnter.anim", 0.24f, 0.98f, true);
        AnimationClip pageVisible = EnsureClip(AnimationFolder + "/SettingsPageVisible.anim", 0.06f, 1f, false);
        AnimationClip panelEnter = EnsureClip(AnimationFolder + "/SettingsPanelEnter.anim", 0.30f, 0.96f, true);
        AnimationClip panelVisible = EnsureClip(AnimationFolder + "/SettingsPanelVisible.anim", 0.06f, 1f, false);

        EnsureController(PageControllerPath, pageEnter, pageVisible);
        EnsureController(PanelControllerPath, panelEnter, panelVisible);
        AssetDatabase.SaveAssets();
    }

    static AnimationClip EnsureClip(string path, float seconds, float fromScale, bool entering)
    {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) return existing;

        var clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(path), frameRate = 60f };
        AnimationCurve alpha = AnimationCurve.EaseInOut(0f, entering ? 0f : 1f, seconds, 1f);
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(CanvasGroup), "m_Alpha"), alpha);

        foreach (string axis in new[] { "x", "y", "z" })
        {
            float end = 1f;
            float start = entering && axis != "z" ? fromScale : 1f;
            AnimationCurve scale = AnimationCurve.EaseInOut(0f, start, seconds, end);
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale." + axis), scale);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void EnsureController(string path, AnimationClip enterClip, AnimationClip visibleClip)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) return;
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState enter = machine.AddState("Enter");
        enter.motion = enterClip;
        enter.writeDefaultValues = false;
        AnimatorState visible = machine.AddState("Visible");
        visible.motion = visibleClip;
        visible.writeDefaultValues = false;
        machine.defaultState = enter;
        AnimatorStateTransition transition = enter.AddTransition(visible);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.duration = 0f;
        EditorUtility.SetDirty(controller);
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    static Image CreateImage(Transform parent, string name, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Text CreateText(Transform parent, string name, string value, int size, TextAnchor anchor,
        Color color, float x, float y, float width, float height)
    {
        RectTransform rect = CreateRect(name, parent);
        SetTopLeft(rect, x, y, width, height);
        Text text = rect.gameObject.AddComponent<Text>();
        text.text = value;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        Font font = EditorFont();
        if (font != null) text.font = font;
        return text;
    }

    static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    static Font cachedEditorFont;
    static bool editorFontWarningLogged;

    static Font EditorFont()
    {
        if (cachedEditorFont != null) return cachedEditorFont;
        try { cachedEditorFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch (Exception) { cachedEditorFont = null; }
        if (cachedEditorFont == null)
        {
            try { cachedEditorFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch (Exception) { cachedEditorFont = null; }
        }
        if (cachedEditorFont == null && !editorFontWarningLogged)
        {
            editorFontWarningLogged = true;
            Debug.LogWarning("[MeowKitchen][M3 Settings] 读不到内置字体，模板文字在 Prefab Mode 中可能不可见。");
        }
        return cachedEditorFont;
    }

    static void ApplyFallbackFont(GameObject root)
    {
        Font font = EditorFont();
        if (font == null) return;
        Text[] texts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
            if (texts[i].font == null) texts[i].font = font;
    }

    static string PathOf(Transform transform)
    {
        var names = new List<string>();
        Transform cursor = transform;
        while (cursor != null)
        {
            names.Add(cursor.name);
            cursor = cursor.parent;
        }
        names.Reverse();
        return string.Join("/", names.ToArray());
    }

    static bool OpenInPrefabStage()
    {
        try
        {
            string absolute = Path.GetFullPath(PrefabPath);
            PrefabStage stage = PrefabStageUtility.OpenPrefab(absolute);
            return stage != null && stage.prefabContentsRoot != null;
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 Settings] 打开 Prefab Stage 失败：" + error);
            return false;
        }
    }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    public static void RunChecks()
    {
        var lines = new List<string>();
        int failures = 0;
        Action<string, bool> check = (id, ok) =>
        {
            lines.Add(id + "," + (ok ? "PASS" : "FAIL"));
            if (!ok) failures++;
        };

        GameObject page = CreateOrLoad();
        check("SETTINGS-PREFAB-CREATED", page != null);
        string[] issues;
        check("SETTINGS-STRUCTURE-ANIMATION", Validate(page, out issues));
        if (issues != null) for (int i = 0; i < issues.Length; i++) lines.Add("  " + issues[i]);

        foreach (string name in new[] { "SettingsPage.controller", "SettingsPanel.controller",
                     "SettingsPageEnter.anim", "SettingsPageVisible.anim",
                     "SettingsPanelEnter.anim", "SettingsPanelVisible.anim" })
        {
            string path = AnimationFolder + "/" + name;
            check(name + "-EXISTS", AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null);
        }

        Debug.Log("M3_SETTINGS_UI_CHECKS pass="
            + lines.FindAll(line => line.EndsWith(",PASS", StringComparison.Ordinal)).Count
            + " fail=" + failures + "\n" + string.Join("\n", lines.ToArray()));
        if (failures > 0) throw new InvalidOperationException(string.Join("\n", lines.ToArray()));
    }

    public static void RunChecksAndExit()
    {
        try
        {
            RunChecks();
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogError("M3_SETTINGS_UI_CHECKS_FAILED\n" + error);
            EditorApplication.Exit(1);
        }
    }
}
