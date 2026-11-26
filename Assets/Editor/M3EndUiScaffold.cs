using System;
using System.Collections.Generic;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// M3 结束页 UI 骨架。只在非正式模板上补 Animator、CanvasGroup 和可预览字体，
/// 不绑定业务回调，不改 Resources/M3/end-assets.json，也不触碰正式交付门。
/// 目标 prefab 已存在时只加载，不重写；创建新模板时才保存一次补齐后的结果。
/// </summary>
public static class M3EndUiScaffold
{
    public const string PrefabPath = M3EndAssetHandoff.DefaultTemplatePath;

    const string MenuPath = "Meow Kitchen/M3 接入/UI 预制体/打开结束页骨架";
    const string AwaitPanelName = "AwaitPanel";
    const string EndOptionsPanelName = "EndOptionsPanel";
    const string PreviewFontResource = "LegacyRuntime.ttf";
    const string ButtonAnimAssetPath = "Assets/Resources/UI/ButtonAnim.controller";

    /// <summary>
    /// 先确保共享动画资产存在，再加载既有模板或从 A2 模板工厂创建一次。
    /// 既有目标绝不覆盖；新模板补齐后通过同一路径保存，以保留原有 GUID。
    /// </summary>
    public static GameObject CreateOrLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[MeowKitchen][M3 UI] Play Mode 中不能创建或打开结束页骨架。");
            return null;
        }

        try
        {
            M3UiScaffoldAssets.EnsureAnimationAssets();
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 UI] 共用动画资产创建失败：" + error.GetType().Name
                + ": " + error.Message);
            return null;
        }

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        // 文件存在但尚未导入时也只尝试导入，绝不调用模板工厂覆盖。
        if (File.Exists(AssetPathToAbsolute(PrefabPath)))
        {
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing == null)
                Debug.LogError("[MeowKitchen][M3 UI] 结束页模板文件存在但无法作为 prefab 读取：" + PrefabPath);
            return existing;
        }

        string[] createIssues;
        if (!M3EndAssetHandoff.CreateEditableTemplate(PrefabPath, out createIssues))
        {
            Debug.LogError("[MeowKitchen][M3 UI] 结束页模板创建失败：\n" + JoinIssues(createIssues));
            return null;
        }

        string guidBefore = AssetDatabase.AssetPathToGUID(PrefabPath);
        GameObject contents = null;
        try
        {
            contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (contents == null)
                throw new InvalidOperationException("PrefabUtility.LoadPrefabContents 返回空。");

            string[] scaffoldIssues;
            if (!ConfigureNewSkeleton(contents, out scaffoldIssues))
                throw new InvalidOperationException("骨架补齐失败：\n" + JoinIssues(scaffoldIssues));

            bool saved;
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out saved);
            if (!saved)
                throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset 未能保存 " + PrefabPath + "。");
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 UI] 结束页骨架补齐异常：" + error.GetType().Name
                + ": " + error.Message);
            return null;
        }
        finally
        {
            if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
        string guidAfter = AssetDatabase.AssetPathToGUID(PrefabPath);
        if (!string.IsNullOrEmpty(guidBefore)
            && !string.Equals(guidBefore, guidAfter, StringComparison.Ordinal))
        {
            Debug.LogError("[MeowKitchen][M3 UI] 结束页骨架保存后 prefab GUID 发生变化："
                + guidBefore + " -> " + guidAfter);
            return null;
        }

        GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (loaded == null)
        {
            Debug.LogError("[MeowKitchen][M3 UI] 保存后无法重新读取结束页模板：" + PrefabPath);
            return null;
        }

        string[] validateIssues;
        if (!Validate(loaded, out validateIssues))
            Debug.LogWarning("[MeowKitchen][M3 UI] 结束页骨架已创建但校验未通过：\n"
                + JoinIssues(validateIssues));
        else
            Debug.Log("[MeowKitchen][M3 UI] 已创建结束页可编辑骨架：" + PrefabPath
                + "。该资产仍是非正式模板。");

        Selection.activeObject = loaded;
        EditorGUIUtility.PingObject(loaded);
        return loaded;
    }

    /// <summary>
    /// 同时检查共享的 A2 页面合同和本骨架补充的动画/预览条件。
    /// 只读检查，不修复、不保存，也不切换正式交付状态。
    /// </summary>
    public static bool Validate(GameObject page, out string[] issues)
    {
        var problems = new List<string>();
        if (page == null)
        {
            issues = new[] { "结束页骨架为空。" };
            return false;
        }

        string[] sharedIssues;
        if (!M3EndAssets.ValidateFormalPage(page, out sharedIssues))
            AddIssues(problems, sharedIssues, "M3EndAssets.ValidateFormalPage 返回 false。");

        RuntimeAnimatorController pageController = LoadExpectedController(
            M3UiScaffoldAssets.PageControllerPath, "PageController", problems);
        RuntimeAnimatorController buttonController = LoadExpectedController(
            ButtonAnimAssetPath, "ButtonAnim", problems);

        ValidatePageNode(page, "根节点", pageController, problems);

        Transform awaitPanel = FindUnique(page.transform, AwaitPanelName, problems);
        if (awaitPanel != null)
        {
            ValidatePageNode(awaitPanel.gameObject, AwaitPanelName, pageController, problems);
            ValidateAwaitDoesNotBlock(awaitPanel, problems);
        }

        Transform optionsPanel = FindUnique(page.transform, EndOptionsPanelName, problems);
        if (optionsPanel != null)
            ValidatePageNode(optionsPanel.gameObject, EndOptionsPanelName, pageController, problems);

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        if (buttons.Length == 0) problems.Add("结束页骨架没有 Button。");
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null) continue;
            string label = "按钮 " + button.name;
            ValidateAnimator(button.GetComponent<Animator>(), label, buttonController, problems);
        }

        Text[] texts = page.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font == null)
                problems.Add("节点 " + PathOf(texts[i].transform)
                    + " 的 Text.font 为空，Prefab Mode 中可能不可见。");
        }

        ValidateNoRaycastAnimation(page, problems);

        issues = problems.ToArray();
        return problems.Count == 0;
    }

    static bool ConfigureNewSkeleton(GameObject page, out string[] issues)
    {
        var problems = new List<string>();
        Transform awaitPanel = FindUnique(page.transform, AwaitPanelName, problems);
        Transform optionsPanel = FindUnique(page.transform, EndOptionsPanelName, problems);

        ConfigurePageNode(page, false, "根节点", problems);
        if (awaitPanel != null)
        {
            ConfigurePageNode(awaitPanel.gameObject, true, AwaitPanelName, problems);
            SetGraphicsRaycastTarget(awaitPanel, false);
            SetCanvasGroupInteraction(awaitPanel.gameObject, false, false);
        }
        if (optionsPanel != null)
            ConfigurePageNode(optionsPanel.gameObject, false, EndOptionsPanelName, problems);

        // 根背景横跨整页；Await 态下必须让出射线，EndOptions 的按钮仍由各自 Graphic 接收。
        SetGraphicsRaycastTarget(page.transform, false, true);

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        if (buttons.Length == 0) problems.Add("结束页模板没有 Button。");
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null) continue;
            Animator animator = button.GetComponent<Animator>();
            if (animator == null)
            {
                // 既有 UI/Button 自带 ButtonAnim；仅在缺失时补齐同一 controller。
                M3UiScaffoldAssets.AttachAnimator(button.gameObject, ButtonAnimAssetPath);
                animator = button.GetComponent<Animator>();
            }
            if (animator == null)
                problems.Add("按钮 " + button.name + " 挂 Animator 失败。");
            else
                SetAnimatorMode(animator, "按钮 " + button.name, problems);
        }

        ApplyPreviewFont(page, problems);

        issues = problems.ToArray();
        return problems.Count == 0;
    }

    static void ConfigurePageNode(GameObject node, bool isAwaitPanel, string label, List<string> problems)
    {
        CanvasGroup group = node.GetComponent<CanvasGroup>();
        if (group == null) group = node.AddComponent<CanvasGroup>();
        group.interactable = !isAwaitPanel;
        group.blocksRaycasts = !isAwaitPanel;

        M3UiScaffoldAssets.AttachAnimator(node, M3UiScaffoldAssets.PageControllerPath);
        Animator animator = node.GetComponent<Animator>();
        if (animator == null)
        {
            problems.Add(label + " 挂 PageController Animator 失败。");
            return;
        }
        SetAnimatorMode(animator, label, problems);
    }

    static void SetAnimatorMode(Animator animator, string label, List<string> problems)
    {
        if (animator == null)
        {
            problems.Add(label + " 缺少 Animator。");
            return;
        }
        if (animator.runtimeAnimatorController == null)
            problems.Add(label + " 的 Animator 没有 controller。");
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
    }

    static void ValidatePageNode(GameObject node, string label, RuntimeAnimatorController expected,
        List<string> problems)
    {
        if (node == null) return;
        if (node.GetComponent<CanvasGroup>() == null)
            problems.Add(label + " 缺少 CanvasGroup。");
        ValidateAnimator(node.GetComponent<Animator>(), label, expected, problems);
    }

    static void ValidateAnimator(Animator animator, string label, RuntimeAnimatorController expected,
        List<string> problems)
    {
        if (animator == null)
        {
            problems.Add(label + " 缺少 Animator。");
            return;
        }
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller == null)
        {
            problems.Add(label + " 的 Animator 没有 controller。");
        }
        else if (expected != null && controller != expected)
        {
            problems.Add(label + " 的 Animator controller 不是约定的共享资产。");
        }
        if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
            problems.Add(label + " 的 Animator UpdateMode 应为 UnscaledTime，实际为 "
                + animator.updateMode + "。");
        if (animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            problems.Add(label + " 的 Animator CullingMode 应为 AlwaysAnimate，实际为 "
                + animator.cullingMode + "。");
        if (animator.applyRootMotion)
            problems.Add(label + " 的 Animator applyRootMotion 应为 false。");
    }

    static void ValidateAwaitDoesNotBlock(Transform awaitPanel, List<string> problems)
    {
        CanvasGroup group = awaitPanel.GetComponent<CanvasGroup>();
        if (group != null && group.interactable)
            problems.Add("AwaitPanel 的 CanvasGroup.interactable 必须为 false。");
        if (group != null && group.blocksRaycasts)
            problems.Add("AwaitPanel 的 CanvasGroup.blocksRaycasts 必须为 false。");

        Graphic[] graphics = awaitPanel.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            if (graphics[i] != null && graphics[i].raycastTarget)
                problems.Add("AwaitPanel 子树中的 " + PathOf(graphics[i].transform)
                    + " 仍接收射线，将挡住厨房操作。");
    }

    static void ValidateNoRaycastAnimation(GameObject page, List<string> problems)
    {
        var reported = new List<string>();
        Animator[] animators = page.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            RuntimeAnimatorController controller = animators[i] == null
                ? null : animators[i].runtimeAnimatorController;
            AnimationClip[] clips = controller == null ? null : controller.animationClips;
            if (clips == null) continue;
            for (int c = 0; c < clips.Length; c++)
            {
                AnimationClip clip = clips[c];
                if (clip == null) continue;
                CheckForbiddenBindings(clip, clip.name, reported, problems);
            }
        }
    }

    static void CheckForbiddenBindings(AnimationClip clip, string clipLabel,
        List<string> reported, List<string> problems)
    {
        EditorCurveBinding[] curves = AnimationUtility.GetCurveBindings(clip);
        for (int i = 0; i < curves.Length; i++)
            RejectForbiddenBinding(clipLabel, curves[i].path, curves[i].propertyName, reported, problems);

        EditorCurveBinding[] objectCurves = AnimationUtility.GetObjectReferenceCurveBindings(clip);
        for (int i = 0; i < objectCurves.Length; i++)
            RejectForbiddenBinding(clipLabel, objectCurves[i].path, objectCurves[i].propertyName,
                reported, problems);
    }

    static void RejectForbiddenBinding(string clipLabel, string path, string property,
        List<string> reported, List<string> problems)
    {
        if (property != "m_Interactable" && property != "m_BlocksRaycasts"
            && property != "m_RaycastTarget") return;
        string key = clipLabel + "|" + path + "|" + property;
        if (reported.Contains(key)) return;
        reported.Add(key);
        problems.Add("动画裁剪 " + clipLabel + " 绑定了 " + path + "." + property
            + "；交互、射线或 CanvasGroup 拦挡不得动画化。");
    }

    static void ApplyPreviewFont(GameObject page, List<string> problems)
    {
        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>(PreviewFontResource); }
        catch (Exception error)
        {
            problems.Add("读取内置预览字体 " + PreviewFontResource + " 异常：" + error.Message);
            return;
        }
        if (font == null)
        {
            problems.Add("读不到内置预览字体 " + PreviewFontResource + "。");
            return;
        }

        Text[] texts = page.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
            if (texts[i] != null && texts[i].font == null) texts[i].font = font;
    }

    static void SetGraphicsRaycastTarget(Transform scope, bool value, bool directOnly = false)
    {
        if (scope == null) return;
        Graphic[] graphics = directOnly
            ? scope.GetComponents<Graphic>()
            : scope.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            if (graphics[i] != null) graphics[i].raycastTarget = value;
    }

    static void SetCanvasGroupInteraction(GameObject node, bool interactable, bool blocksRaycasts)
    {
        CanvasGroup group = node.GetComponent<CanvasGroup>();
        if (group == null) group = node.AddComponent<CanvasGroup>();
        group.interactable = interactable;
        group.blocksRaycasts = blocksRaycasts;
    }

    static RuntimeAnimatorController LoadExpectedController(string path, string label,
        List<string> problems)
    {
        if (string.IsNullOrEmpty(path))
        {
            problems.Add("共享动画常量 " + label + " 路径为空。");
            return null;
        }
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (controller == null)
            problems.Add("读不到共享 Animator controller " + label + "：" + path + "。");
        return controller;
    }

    static Transform FindUnique(Transform root, string name, List<string> problems)
    {
        var found = new List<Transform>();
        CollectDeep(root, name, found);
        if (found.Count == 0)
        {
            problems.Add("缺少唯一节点 " + name + "。");
            return null;
        }
        if (found.Count > 1)
        {
            problems.Add("节点 " + name + " 重名×" + found.Count + "，必须全页唯一。");
            return null;
        }
        return found[0];
    }

    static void CollectDeep(Transform root, string name, List<Transform> found)
    {
        if (root == null) return;
        if (root.name == name) found.Add(root);
        for (int i = 0; i < root.childCount; i++)
            CollectDeep(root.GetChild(i), name, found);
    }

    static string PathOf(Transform node)
    {
        if (node == null) return "<null>";
        var names = new List<string>();
        Transform current = node;
        while (current != null)
        {
            names.Add(current.name);
            current = current.parent;
        }
        names.Reverse();
        return string.Join("/", names.ToArray());
    }

    static string AssetPathToAbsolute(string assetPath)
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.GetFullPath(Path.Combine(projectRoot,
            assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    static void AddIssues(List<string> target, string[] source, string fallback)
    {
        if (source != null)
            for (int i = 0; i < source.Length; i++)
                if (!string.IsNullOrEmpty(source[i])) target.Add(source[i]);
        if (target.Count == 0 && !string.IsNullOrEmpty(fallback)) target.Add(fallback);
    }

    static string JoinIssues(string[] issues)
    {
        return issues == null || issues.Length == 0
            ? "没有更具体的诊断。"
            : string.Join("\n", issues);
    }

    [MenuItem(MenuPath, false, 40)]
    public static void OpenEndSkeletonFromMenu()
    {
        GameObject page = CreateOrLoad();
        if (page == null)
        {
            EditorUtility.DisplayDialog("M3 结束页 UI 骨架",
                "结束页骨架未能创建或读取。请查看 Console。", "好");
            return;
        }

        string[] issues;
        if (!Validate(page, out issues))
            Debug.LogWarning("[MeowKitchen][M3 UI] 结束页骨架校验未通过：\n" + JoinIssues(issues));

        PrefabStage stage = PrefabStageUtility.OpenPrefab(PrefabPath);
        if (stage == null)
        {
            EditorUtility.DisplayDialog("M3 结束页 UI 骨架",
                "无法在 Prefab Mode 打开：\n" + PrefabPath, "好");
            return;
        }

        GameObject root = stage.prefabContentsRoot;
        if (root != null)
        {
            Selection.activeGameObject = root;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                view.in2DMode = true;
                view.FrameSelected();
            }
        }
    }
}
