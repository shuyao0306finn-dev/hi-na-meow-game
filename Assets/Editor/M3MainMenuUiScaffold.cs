using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// M3 开始主界面 UI 骨架生成器。只为 MainMenu 生成可编辑模板，
/// 不绑定业务回调，不修改其他页面或运行时脚本。
/// </summary>
public static class M3MainMenuUiScaffold
{
    public const string Folder = "Assets/M3/UI/MainMenu";
    public const string PrefabPath = Folder + "/MainMenuPage_TEMPLATE.prefab";
    public const string AnimationFolder = "Assets/M3/UI/Animation";
    public const string EnterClipPath = AnimationFolder + "/MainMenuEnter.anim";
    public const string VisibleClipPath = AnimationFolder + "/MainMenuVisible.anim";
    public const string ControllerPath = AnimationFolder + "/MainMenuEnter.controller";
    public const string ButtonPrefabPath = "Assets/Resources/UI/Button.prefab";
    public const string ButtonControllerPath = "Assets/Resources/UI/ButtonAnim.controller";

    const string MenuPath = "Meow Kitchen/M3 接入/UI 预制体/打开开始主界面骨架";
    const string PageName = "MainMenuPage";
    const string PreviewFontResource = "LegacyRuntime.ttf";
    const float DesignWidth = 1440f;
    const float DesignHeight = 900f;

    static readonly Color WarmBackground = new Color(0.965f, 0.91f, 0.82f, 1f);
    static readonly Color PeachWash = new Color(1f, 0.86f, 0.69f, 0.42f);
    static readonly Color GreenWash = new Color(0.62f, 0.72f, 0.58f, 0.24f);
    static readonly Color PanelPaper = new Color(1f, 0.985f, 0.955f, 0.94f);
    static readonly Color DarkInk = new Color(0.18f, 0.24f, 0.19f, 1f);
    static readonly Color MutedInk = new Color(0.38f, 0.39f, 0.31f, 1f);
    static readonly Color Accent = new Color(0.84f, 0.45f, 0.23f, 1f);

    /// <summary>首次运行创建模板；已有模板只加载，不覆盖美术改动。</summary>
    public static GameObject CreateOrLoad()
    {
        EnsureAnimationAssets();

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        if (File.Exists(AssetPathToAbsolute(PrefabPath)))
        {
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;
            throw new InvalidOperationException("MainMenu 模板文件已存在但无法读取，拒绝覆盖：" + PrefabPath);
        }

        GameObject generated = BuildTemplateObject();
        try
        {
            bool saved;
            PrefabUtility.SaveAsPrefabAsset(generated, PrefabPath, out saved);
            if (!saved) throw new InvalidOperationException("Prefab 保存失败：" + PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(generated);
        }

        AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
        GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (loaded == null) throw new InvalidOperationException("Prefab 保存后无法重新读取：" + PrefabPath);
        Debug.Log("[MeowKitchen][M3 UI] 已创建开始主界面模板：" + PrefabPath);
        return loaded;
    }

    public static void GenerateAndValidate()
    {
        try
        {
            EnsureAnimationAssets();
            GameObject page = CreateOrLoad();
            string[] issues;
            if (!Validate(page, out issues))
                throw new InvalidOperationException("开始主界面模板校验失败：\n" + string.Join("\n", issues));

            Debug.Log("[MeowKitchen][M3 UI][PASS] MainMenu 模板结构与动画检查通过：" + PrefabPath);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 UI][FAIL] " + error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw;
        }
    }

    public static void EnsureAnimationAssets()
    {
        EnsureFolder(AnimationFolder);
        EnsureFolder(Folder);

        AnimationClip enter = EnsureEnterClip();
        AnimationClip visible = EnsureVisibleClip();

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null)
        {
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState first = machine.AddState("Enter");
            first.motion = enter;
            first.writeDefaultValues = false;
            AnimatorState hold = machine.AddState("Visible");
            hold.motion = visible;
            hold.writeDefaultValues = false;
            machine.defaultState = first;
            AnimatorStateTransition transition = first.AddTransition(hold);
            transition.hasExitTime = true;
            transition.exitTime = 1f;
            transition.duration = 0f;
            EditorUtility.SetDirty(controller);
        }

        AssetDatabase.SaveAssets();
    }

    static AnimationClip EnsureEnterClip()
    {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(EnterClipPath);
        if (existing != null) return existing;

        var clip = new AnimationClip { name = "MainMenuEnter", frameRate = 60f };
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(CanvasGroup), "m_Alpha"),
            AnimationCurve.EaseInOut(0f, 0f, 0.24f, 1f));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.x"),
            AnimationCurve.EaseInOut(0f, 0.98f, 0.24f, 1f));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.y"),
            AnimationCurve.EaseInOut(0f, 0.98f, 0.24f, 1f));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.z"),
            AnimationCurve.EaseInOut(0f, 1f, 0.24f, 1f));
        ApplyClipSettings(clip, 0.24f, false);
        AssetDatabase.CreateAsset(clip, EnterClipPath);
        return clip;
    }

    static AnimationClip EnsureVisibleClip()
    {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(VisibleClipPath);
        if (existing != null) return existing;

        var clip = new AnimationClip { name = "MainMenuVisible", frameRate = 60f };
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(CanvasGroup), "m_Alpha"),
            AnimationCurve.Constant(0f, 0.06f, 1f));
        foreach (string axis in new[] { "x", "y", "z" })
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale." + axis),
                AnimationCurve.Constant(0f, 0.06f, 1f));
        ApplyClipSettings(clip, 0.06f, false);
        AssetDatabase.CreateAsset(clip, VisibleClipPath);
        return clip;
    }

    static void ApplyClipSettings(AnimationClip clip, float stopTime, bool loop)
    {
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0f;
        settings.stopTime = stopTime;
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }

    static GameObject BuildTemplateObject()
    {
        var root = new GameObject(PageName, typeof(RectTransform), typeof(CanvasGroup));
        root.layer = UiLayer();
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.sizeDelta = new Vector2(DesignWidth, DesignHeight);

        CanvasGroup pageGroup = root.GetComponent<CanvasGroup>();
        pageGroup.alpha = 1f;
        pageGroup.interactable = true;
        pageGroup.blocksRaycasts = true;

        // Background 是整页背景层；装饰子节点保持可独立换图，不影响契约节点。
        RectTransform background = CreateRect("Background", root.transform);
        SetTopLeft(background, 0f, 0f, DesignWidth, DesignHeight);
        Image backgroundImage = AddImage(background, WarmBackground, true);
        backgroundImage.type = Image.Type.Simple;

        RectTransform topWash = CreateImageRect("TopWash", background, 0f, 0f, DesignWidth, 190f, PeachWash, false);
        RectTransform bottomWash = CreateImageRect("BottomWash", background, 0f, DesignHeight - 150f, DesignWidth, 150f, GreenWash, false);
        RectTransform topRule = CreateImageRect("TopRule", background, 600f, 190f, 240f, 3f, Accent, false);
        topRule.GetComponent<Image>().raycastTarget = false;

        RectTransform logo = CreateRect("Logo", root.transform);
        SetTopLeft(logo, 320f, 112f, 800f, 170f);

        RectTransform titleRect = CreateRect("Title", logo);
        SetTopLeft(titleRect, 0f, 0f, 800f, 122f);
        Text title = AddText(titleRect, "喵不是蛋烘糕手吗！", 54, TextAnchor.MiddleCenter, DarkInk);
        title.fontStyle = FontStyle.Bold;

        RectTransform subtitle = CreateRect("Subtitle", root.transform);
        SetTopLeft(subtitle, 300f, 300f, 840f, 58f);
        Text subtitleText = AddText(subtitle, "MEOW KITCHEN · 第一份订单", 22, TextAnchor.MiddleCenter, MutedInk);

        RectTransform rule = CreateImageRect("LogoRule", root.transform, 670f, 382f, 100f, 3f, Accent, false);

        RectTransform panel = CreateRect("MenuPanel", root.transform);
        SetTopLeft(panel, 440f, 414f, 560f, 326f);
        Image panelImage = AddImage(panel, PanelPaper, false);
        panelImage.type = Image.Type.Simple;
        var panelShadow = panel.gameObject.AddComponent<Shadow>();
        panelShadow.effectColor = new Color(0.15f, 0.11f, 0.07f, 0.12f);
        panelShadow.effectDistance = new Vector2(0f, -8f);

        // 按钮全部实例化共享 Button.prefab，保留其 ButtonAnim 五态 controller。
        Button start = CreateButton(root.transform, "StartButton", "开始游戏", 535f, 454f, 370f, 60f);
        Button settings = CreateButton(root.transform, "SettingsButton", "设置", 535f, 538f, 370f, 60f);
        Button quit = CreateButton(root.transform, "QuitButton", "退出", 535f, 622f, 370f, 60f);

        RectTransform footer = CreateRect("Footer", root.transform);
        SetTopLeft(footer, 360f, 824f, 720f, 38f);
        Text footerText = AddText(footer, "Hi-na-meow", 14, TextAnchor.MiddleCenter, MutedInk);

        ApplyPreviewFont(root);
        SetLayerRecursive(root, UiLayer());
        // 页面根和按钮均按项目 UI 规范配置；共享按钮的 controller 来自 Button.prefab。
        AttachPageAnimator(root);
        ConfigureButton(start);
        ConfigureButton(settings);
        ConfigureButton(quit);
        return root;
    }

    static Button CreateButton(Transform parent, string name, string label, float x, float y, float width, float height)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
        if (prefab == null)
            throw new InvalidOperationException("缺少共享按钮 prefab：" + ButtonPrefabPath);

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.layer = parent.gameObject.layer;
        SetTopLeft((RectTransform)go.transform, x, y, width, height);

        Button button = go.GetComponent<Button>();
        if (button == null) button = go.AddComponent<Button>();
        Image image = go.GetComponent<Image>();
        if (image == null) image = go.AddComponent<Image>();
        button.targetGraphic = image;

        Text text = go.GetComponentInChildren<Text>(true);
        if (text == null)
        {
            RectTransform textRect = CreateRect("Label", go.transform);
            Stretch(textRect, 8f);
            text = AddText(textRect, label, 21, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.9f, 1f));
        }
        else
        {
            text.text = label;
            text.fontSize = 21;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1f, 0.97f, 0.9f, 1f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        ConfigureButton(button);
        return button;
    }

    static void ConfigureButton(Button button)
    {
        if (button == null) return;
        Animator animator = button.GetComponent<Animator>();
        if (animator == null) animator = button.gameObject.AddComponent<Animator>();
        RuntimeAnimatorController expected = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ButtonControllerPath);
        if (expected == null)
            throw new InvalidOperationException("缺少共享按钮 controller：" + ButtonControllerPath);
        animator.runtimeAnimatorController = expected;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        animator.keepAnimatorControllerStateOnDisable = false;

        if (button.onClick.GetPersistentEventCount() != 0)
            throw new InvalidOperationException("共享按钮有持久 OnClick，拒绝继承业务回调：" + button.name);
    }

    static void AttachPageAnimator(GameObject page)
    {
        M3UiScaffoldAssets.AttachAnimator(page, ControllerPath);
        Animator animator = page.GetComponent<Animator>();
        if (animator == null) throw new InvalidOperationException("页面根 Animator 挂接失败。");
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
    }

    public static bool Validate(GameObject page, out string[] issues)
    {
        var problems = new List<string>();
        if (page == null)
        {
            issues = new[] { "MainMenu 模板为空。" };
            return false;
        }

        // Unity names the imported prefab root after the asset file.
        if (page.name != Path.GetFileNameWithoutExtension(PrefabPath))
            problems.Add("根节点名应与 Prefab 文件名一致，实际为 " + page.name + "。");
        RectTransform rootRect = page.transform as RectTransform;
        if (rootRect == null) problems.Add("根节点缺少 RectTransform。");
        else
        {
            if (!Approximately(rootRect.sizeDelta, new Vector2(DesignWidth, DesignHeight)))
                problems.Add("页面尺寸应为 1440×900，实际为 " + rootRect.sizeDelta + "。");
            if (!Approximately(rootRect.anchorMin, new Vector2(0.5f, 0.5f)) ||
                !Approximately(rootRect.anchorMax, new Vector2(0.5f, 0.5f)))
                problems.Add("页面根锚点应为屏幕中心。");
        }

        if (page.GetComponent<CanvasGroup>() == null) problems.Add("页面根缺少 CanvasGroup。");
        Animator pageAnimator = page.GetComponent<Animator>();
        if (pageAnimator == null) problems.Add("页面根缺少 Animator。");
        else
        {
            ValidateAnimator(pageAnimator, "页面根", ControllerPath, problems);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null || pageAnimator.runtimeAnimatorController != controller)
                problems.Add("页面根 Animator 未使用 MainMenuEnter.controller。");
        }

        string[] required = { "Background", "Logo", "Subtitle", "StartButton", "SettingsButton", "QuitButton", "Footer" };
        foreach (string name in required)
            FindUnique(page.transform, name, problems);

        Transform logo = FindUnique(page.transform, "Logo", problems);
        if (logo != null)
        {
            Transform title = FindUnique(logo, "Title", problems);
            if (title != null && !title.IsChildOf(logo))
                problems.Add("Title 必须是 Logo 的子节点。");
        }

        Button startButton = FindUniqueComponent<Button>(page.transform, "StartButton", problems);
        Button settingsButton = FindUniqueComponent<Button>(page.transform, "SettingsButton", problems);
        Button quitButton = FindUniqueComponent<Button>(page.transform, "QuitButton", problems);
        foreach (Button button in new[] { startButton, settingsButton, quitButton })
        {
            if (button == null) continue;
            ValidateButton(button, problems);
            RectTransform rect = (RectTransform)button.transform;
            if (!RectInside(rootRect, rect)) problems.Add(button.name + " 超出 1440×900 页面。");
        }

        if (startButton != null && settingsButton != null && quitButton != null)
        {
            RectTransform a = (RectTransform)startButton.transform;
            RectTransform b = (RectTransform)settingsButton.transform;
            RectTransform c = (RectTransform)quitButton.transform;
            if (!(a.anchoredPosition.y > b.anchoredPosition.y && b.anchoredPosition.y > c.anchoredPosition.y))
                problems.Add("三个主菜单按钮必须按 开始 → 设置 → 退出 纵向排列。");
            if (!Approximately(a.sizeDelta, new Vector2(370f, 60f)) ||
                !Approximately(b.sizeDelta, new Vector2(370f, 60f)) ||
                !Approximately(c.sizeDelta, new Vector2(370f, 60f)))
                problems.Add("三个主菜单按钮应保持统一的 370×60 设计尺寸。");
        }

        if (page.GetComponentsInChildren<Collider>(true).Length != 0 ||
            page.GetComponentsInChildren<Collider2D>(true).Length != 0)
            problems.Add("页面包含 Collider，UI 页面不得带碰撞体。");

        foreach (Transform child in page.GetComponentsInChildren<Transform>(true))
            if (child.gameObject.layer != UiLayer())
                problems.Add("节点 " + PathOf(child) + " 不在 UI Layer(5)。");

        foreach (Text text in page.GetComponentsInChildren<Text>(true))
            if (text.font == null) problems.Add("文本节点 " + PathOf(text.transform) + " 缺少字体引用。");

        ValidateClips(problems);
        ValidateController(problems);
        issues = problems.ToArray();
        return problems.Count == 0;
    }

    static void ValidateButton(Button button, List<string> problems)
    {
        if (button.onClick.GetPersistentEventCount() != 0)
            problems.Add(button.name + " 不应包含持久 OnClick 业务回调。");
        if (button.targetGraphic == null)
            problems.Add(button.name + " 缺少 targetGraphic。");
        if (button.transition != Selectable.Transition.Animation)
            problems.Add(button.name + " 应使用 Animation 过渡。");

        Animator animator = button.GetComponent<Animator>();
        ValidateAnimator(animator, button.name, ButtonControllerPath, problems);
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            // Persistent prefab Animators have no initialized runtime parameter table.
            var controller = animator.runtimeAnimatorController as AnimatorController;
            string[] names = controller != null
                ? controller.parameters.Where(p => p.type == AnimatorControllerParameterType.Trigger).Select(p => p.name).ToArray()
                : new string[0];
            foreach (string required in new[] { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" })
                if (!names.Contains(required)) problems.Add(button.name + " 的 controller 缺少参数 " + required + "。");
        }

        var source = PrefabUtility.GetCorrespondingObjectFromSource(button.gameObject);
        if (source == null || AssetDatabase.GetAssetPath(source) != ButtonPrefabPath)
            problems.Add(button.name + " 不是共享 Button.prefab 的嵌套实例。");
    }

    static void ValidateAnimator(Animator animator, string label, string expectedController, List<string> problems)
    {
        if (animator == null)
        {
            problems.Add(label + " 缺少 Animator。");
            return;
        }
        if (animator.runtimeAnimatorController == null)
            problems.Add(label + " 缺少 controller。");
        else if (AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) != expectedController)
            problems.Add(label + " 的 controller 路径应为 " + expectedController + "。");
        if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
            problems.Add(label + " 的 updateMode 应为 UnscaledTime。");
        if (animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            problems.Add(label + " 的 cullingMode 应为 AlwaysAnimate。");
        if (animator.applyRootMotion) problems.Add(label + " 的 applyRootMotion 应为 false。");
    }

    static void ValidateClips(List<string> problems)
    {
        AnimationClip enter = AssetDatabase.LoadAssetAtPath<AnimationClip>(EnterClipPath);
        AnimationClip visible = AssetDatabase.LoadAssetAtPath<AnimationClip>(VisibleClipPath);
        if (enter == null) problems.Add("缺少 MainMenuEnter.anim。");
        if (visible == null) problems.Add("缺少 MainMenuVisible.anim。");
        if (enter != null)
        {
            ValidatePresentationOnly(enter, "MainMenuEnter", problems);
            if (AnimationUtility.GetCurveBindings(enter).Length != 4)
                problems.Add("MainMenuEnter 应只有 alpha 与三条 scale 曲线。");
            AssertCurve(enter, typeof(CanvasGroup), "m_Alpha", 0f, 0f, problems, "alpha 起始值");
            AssertCurve(enter, typeof(CanvasGroup), "m_Alpha", 0.24f, 1f, problems, "alpha 结束值");
            AssertCurve(enter, typeof(Transform), "m_LocalScale.x", 0f, 0.98f, problems, "scale.x 起始值");
            AssertCurve(enter, typeof(Transform), "m_LocalScale.y", 0f, 0.98f, problems, "scale.y 起始值");
        }
        if (visible != null)
            ValidatePresentationOnly(visible, "MainMenuVisible", problems);
    }

    static void ValidatePresentationOnly(AnimationClip clip, string label, List<string> problems)
    {
        if (AnimationUtility.GetAnimationEvents(clip).Length != 0)
            problems.Add(label + " 不应包含 AnimationEvent。");
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            bool alpha = binding.type == typeof(CanvasGroup) && binding.propertyName == "m_Alpha" && binding.path == "";
            bool scale = binding.type == typeof(Transform) && binding.path == "" &&
                binding.propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal);
            if (!alpha && !scale) problems.Add(label + " 含非 alpha/scale 动画绑定：" + binding.propertyName);
        }
    }

    static void AssertCurve(AnimationClip clip, Type type, string property, float time, float expected,
        List<string> problems, string label)
    {
        EditorCurveBinding binding = EditorCurveBinding.FloatCurve("", type, property);
        AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
        if (curve == null)
        {
            problems.Add(label + " 曲线缺失：" + property);
            return;
        }
        if (Mathf.Abs(curve.Evaluate(time) - expected) > 0.001f)
            problems.Add(label + " 在 " + time + " 秒应为 " + expected + "。");
    }

    static void ValidateController(List<string> problems)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            problems.Add("缺少 MainMenuEnter.controller。");
            return;
        }
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState enter = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Enter");
        AnimatorState visible = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Visible");
        if (enter == null) problems.Add("MainMenuEnter.controller 缺少 Enter 状态。");
        if (visible == null) problems.Add("MainMenuEnter.controller 缺少 Visible 状态。");
        if (machine.defaultState == null || machine.defaultState.name != "Enter")
            problems.Add("MainMenuEnter.controller 的默认状态应为 Enter。");
        if (enter != null && enter.motion != AssetDatabase.LoadAssetAtPath<AnimationClip>(EnterClipPath))
            problems.Add("Enter 状态未引用 MainMenuEnter.anim。");
        if (visible != null && visible.motion != AssetDatabase.LoadAssetAtPath<AnimationClip>(VisibleClipPath))
            problems.Add("Visible 状态未引用 MainMenuVisible.anim。");
    }

    static T FindUniqueComponent<T>(Transform root, string name, List<string> problems) where T : Component
    {
        Transform found = FindUnique(root, name, problems);
        if (found == null) return null;
        T component = found.GetComponent<T>();
        if (component == null) problems.Add(found.name + " 缺少组件 " + typeof(T).Name + "。");
        return component;
    }

    static Transform FindUnique(Transform root, string name, List<string> problems)
    {
        if (root == null) return null;
        var matches = new List<Transform>();
        Collect(root, name, matches);
        if (matches.Count == 1) return matches[0];
        if (matches.Count == 0) problems.Add("缺少唯一节点 " + name + "。");
        else problems.Add("节点 " + name + " 重名×" + matches.Count + "。");
        return null;
    }

    static void Collect(Transform root, string name, List<Transform> matches)
    {
        if (root == null) return;
        if (root.name == name) matches.Add(root);
        for (int i = 0; i < root.childCount; i++) Collect(root.GetChild(i), name, matches);
    }

    static bool RectInside(RectTransform outer, RectTransform inner)
    {
        if (outer == null || inner == null) return false;
        Vector2 pos = inner.anchoredPosition;
        Vector2 size = inner.sizeDelta;
        if (inner.anchorMin.x == 0f && inner.anchorMax.x == 0f && inner.anchorMin.y == 1f && inner.anchorMax.y == 1f)
            return pos.x >= 0f && pos.y <= 0f && pos.x + size.x <= outer.sizeDelta.x && -pos.y + size.y <= outer.sizeDelta.y;
        return true;
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent != null ? parent.gameObject.layer : UiLayer();
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    static RectTransform CreateImageRect(string name, Transform parent, float x, float y, float width, float height,
        Color color, bool raycast)
    {
        RectTransform rect = CreateRect(name, parent);
        SetTopLeft(rect, x, y, width, height);
        AddImage(rect, color, raycast);
        return rect;
    }

    static Image AddImage(RectTransform rect, Color color, bool raycast)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    static Text AddText(RectTransform rect, string value, int size, TextAnchor alignment, Color color)
    {
        Text text = rect.gameObject.AddComponent<Text>();
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.font = Resources.GetBuiltinResource<Font>(PreviewFontResource);
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return text;
    }

    static void ApplyPreviewFont(GameObject root)
    {
        Font font = Resources.GetBuiltinResource<Font>(PreviewFontResource);
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) throw new InvalidOperationException("读不到模板预览字体。");
        foreach (Text text in root.GetComponentsInChildren<Text>(true))
            text.font = font;
    }

    static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(-padding * 2f, -padding * 2f);
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null) return;
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++) SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }

    static int UiLayer()
    {
        int layer = LayerMask.NameToLayer("UI");
        return layer >= 0 ? layer : 5;
    }

    static bool Approximately(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.x - b.x) < 0.01f && Mathf.Abs(a.y - b.y) < 0.01f;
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

    static string AssetPathToAbsolute(string assetPath)
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.GetFullPath(Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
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

    [MenuItem(MenuPath, false, 41)]
    public static void OpenFromMenu()
    {
        GameObject page = null;
        try { page = CreateOrLoad(); }
        catch (Exception error) { Debug.LogError("[MeowKitchen][M3 UI] " + error); }
        if (page == null)
        {
            EditorUtility.DisplayDialog("M3 开始主界面", "模板未能创建或读取，请查看 Console。", "好");
            return;
        }
        string[] issues;
        if (!Validate(page, out issues)) Debug.LogWarning("[MeowKitchen][M3 UI] 开始主界面模板校验未通过：\n" + string.Join("\n", issues));
        PrefabStage stage = PrefabStageUtility.OpenPrefab(PrefabPath);
        if (stage == null)
        {
            EditorUtility.DisplayDialog("M3 开始主界面", "无法在 Prefab Mode 打开：" + PrefabPath, "好");
            return;
        }
        Selection.activeGameObject = stage.prefabContentsRoot;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.in2DMode = true;
            view.FrameSelected();
        }
    }
}
