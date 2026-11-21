using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tablet page handoff scaffold. Editor-only: copies the runtime Tablet prefab into an
/// editable template, adds presentation-only entry animation, and validates the copy.
/// It never writes to Assets/Resources/UI/Tablet.prefab or runtime code.
/// </summary>
public static class M3TabletUiScaffold
{
    public const string SourcePrefabPath = "Assets/Resources/UI/Tablet.prefab";
    public const string PrefabFolder = "Assets/M3/UI/Tablet";
    public const string PrefabPath = PrefabFolder + "/TabletPage_TEMPLATE.prefab";
    public const string AnimationFolder = "Assets/M3/UI/Animation";
    public const string ClipPath = AnimationFolder + "/TabletPageEnter.anim";
    public const string ControllerPath = AnimationFolder + "/TabletPageEnter.controller";
    public const string ButtonPrefabPath = "Assets/Resources/UI/Button.prefab";

    const string Menu = "Meow Kitchen/M3 接入/UI 预制体/";
    const float EnterSeconds = 0.24f;
    const float EnterScale = 0.98f;

    static readonly string[] AnimatedPaths =
    {
        "",
        "Frame/Desktop",
        "Frame/Settings",
        "Frame/Reviews",
        "Frame/Unlocks",
        "Frame/Supply",
        "Frame/Ranking",
    };

    static readonly string[] RequiredPaths =
    {
        "Scrim",
        "Frame",
        "Frame/Shell",
        "Frame/Title",
        "Frame/Hint",
        "Frame/Back",
        "Frame/Desktop",
        "Frame/Desktop/Tile0",
        "Frame/Desktop/Tile1",
        "Frame/Desktop/Tile2",
        "Frame/Desktop/Tile3",
        "Frame/Desktop/Tile4",
        "Frame/Settings",
        "Frame/Reviews",
        "Frame/Unlocks",
        "Frame/Supply",
        "Frame/Ranking",
    };

    static readonly string[] PagePaths =
    {
        "Frame/Settings",
        "Frame/Reviews",
        "Frame/Unlocks",
        "Frame/Supply",
        "Frame/Ranking",
    };

    [MenuItem(Menu + "创建平板页面骨架", false, 30)]
    public static void CreateMenu()
    {
        GameObject page = CreateOrLoad();
        if (page == null) return;
        Selection.activeObject = page;
        if (!OpenInPrefabStage())
            EditorUtility.DisplayDialog("M3 UI 预制体",
                "平板模板已加载，但 Prefab Stage 打开失败：\n" + PrefabPath, "好");
    }

    [MenuItem(Menu + "打开平板页面模板", false, 31)]
    public static void OpenMenu()
    {
        GameObject page = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (page == null)
        {
            page = CreateOrLoad();
            if (page == null) return;
        }
        Selection.activeObject = page;
        OpenInPrefabStage();
    }

    /// <summary>Only creates missing assets. Existing templates and artwork edits are never overwritten.</summary>
    public static GameObject CreateOrLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[MeowKitchen][M3 Tablet] Play Mode 中不能创建平板页面骨架。");
            return null;
        }

        try
        {
            EnsureAnimationAssets();
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 Tablet] 动画资产创建失败：" + error);
            return null;
        }

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        if (File.Exists(Path.GetFullPath(PrefabPath)))
        {
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;
            Debug.LogError("[MeowKitchen][M3 Tablet] prefab 文件已存在但无法加载，拒绝覆盖：" + PrefabPath);
            return null;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath) == null)
        {
            Debug.LogError("[MeowKitchen][M3 Tablet] 找不到正式平板 prefab：" + SourcePrefabPath);
            return null;
        }

        EnsureFolder(PrefabFolder);
        GameObject contents = null;
        try
        {
            contents = PrefabUtility.LoadPrefabContents(SourcePrefabPath);
            Configure(contents);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            if (saved == null) throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset 返回空。");
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject reloaded = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (reloaded == null) throw new InvalidOperationException("保存后无法重新加载 prefab：" + PrefabPath);
            Debug.Log("[MeowKitchen][M3 Tablet] 已生成平板页面模板：" + PrefabPath);
            return reloaded;
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 Tablet] 平板页面模板生成失败：" + error);
            return null;
        }
        finally
        {
            if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void Configure(GameObject root)
    {
        if (root == null) throw new ArgumentNullException("root");
        if (root.name != "Tablet") throw new InvalidOperationException("正式 Tablet 根节点名已变化，拒绝生成：" + root.name);

        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null) throw new InvalidOperationException("缺少平板 controller：" + ControllerPath);

        for (int i = 0; i < AnimatedPaths.Length; i++)
        {
            GameObject target = FindPath(root, AnimatedPaths[i]);
            if (target == null) throw new InvalidOperationException("模板缺少动画目标节点：" + AnimatedPaths[i]);
            ConfigureAnimator(target, controller);
        }

        ApplyFallbackFont(root);
        // Buttons animate while the tablet freezes the business clocks.
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            foreach (Text label in button.GetComponentsInChildren<Text>(true))
            {
                label.color = new Color(0.99f, 0.97f, 0.90f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(label);
            }
            Animator animator = button.GetComponent<Animator>();
            if (animator == null) continue;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorControllerStateOnDisable = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }
        for (int i = 0; i < 5; i++)
        {
            Transform tile = root.transform.Find("Frame/Desktop/Tile" + i);
            if (tile == null) continue;
            foreach (Text label in tile.GetComponentsInChildren<Text>(true))
                label.color = new Color(0.99f, 0.97f, 0.90f);
        }
        EditorUtility.SetDirty(root);
    }

    static void ConfigureAnimator(GameObject target, RuntimeAnimatorController controller)
    {
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        Animator animator = target.GetComponent<Animator>();
        if (animator == null) animator = target.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        animator.keepAnimatorControllerStateOnDisable = false;
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(group);
    }

    public static void EnsureAnimationAssets()
    {
        EnsureFolder(AnimationFolder);
        AnimationClip clip = EnsureClip();
        EnsureController(clip);
        AssetDatabase.SaveAssets();
    }

    static AnimationClip EnsureClip()
    {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (existing != null) return existing;

        var clip = new AnimationClip { name = "TabletPageEnter", frameRate = 60f };
        AnimationCurve alpha = AnimationCurve.EaseInOut(0f, 0f, EnterSeconds, 1f);
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(CanvasGroup), "m_Alpha"), alpha);

        foreach (string axis in new[] { "x", "y", "z" })
        {
            float start = axis == "z" ? 1f : EnterScale;
            AnimationCurve scale = AnimationCurve.EaseInOut(0f, start, EnterSeconds, 1f);
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale." + axis), scale);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, ClipPath);
        return clip;
    }

    static void EnsureController(AnimationClip clip)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) return;
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState enter = machine.AddState("Enter");
        enter.motion = clip;
        enter.writeDefaultValues = false;
        machine.defaultState = enter;
        EditorUtility.SetDirty(controller);
    }

    static void ApplyFallbackFont(GameObject root)
    {
        Font font = EditorFont();
        if (font == null) return;
        Text[] texts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].font != null) continue;
            texts[i].font = font;
            if (PrefabUtility.IsPartOfPrefabInstance(texts[i]))
                PrefabUtility.RecordPrefabInstancePropertyModifications(texts[i]);
            EditorUtility.SetDirty(texts[i]);
        }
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
            Debug.LogWarning("[MeowKitchen][M3 Tablet] 读不到内置字体，模板文字在 Prefab Mode 中可能不可见。");
        }
        return cachedEditorFont;
    }

    public static bool Validate(GameObject page, out string[] problems)
    {
        var issues = new List<string>();
        if (page == null)
        {
            problems = new[] { "平板页面模板为空。" };
            return false;
        }

        if (page.name != Path.GetFileNameWithoutExtension(PrefabPath))
            issues.Add("模板根节点名应与 Prefab 文件名一致。");
        if (PrefabUtility.GetPrefabAssetType(page) != PrefabAssetType.Regular)
            issues.Add("模板必须是普通 prefab，才能直接复制或解包使用。");
        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(page) != 0)
            issues.Add("模板存在 Missing Script。");
        if (page.GetComponentsInChildren<Collider>(true).Length != 0
            || page.GetComponentsInChildren<Collider2D>(true).Length != 0)
            issues.Add("模板不应包含 Collider / Collider2D。");

        for (int i = 0; i < RequiredPaths.Length; i++)
            if (FindPath(page, RequiredPaths[i]) == null) issues.Add("缺少运行时节点：" + RequiredPaths[i]);

        Require<Text>(page, "Frame/Title", issues);
        Require<Text>(page, "Frame/Hint", issues);
        Require<Button>(page, "Frame/Back", issues);

        bool hasTabletView = false;
        MonoBehaviour[] behaviours = page.GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if (behaviour != null && behaviour.GetType().Name == "TabletView") hasTabletView = true;
        }
        if (!hasTabletView) issues.Add("根节点缺 TabletView（运行时节点查找脚本）。");

        GameObject desktop = FindPath(page, "Frame/Desktop");
        if (desktop != null && !desktop.activeSelf) issues.Add("Desktop 默认应可见。");
        for (int i = 0; i < PagePaths.Length; i++)
        {
            GameObject pageNode = FindPath(page, PagePaths[i]);
            if (pageNode != null && pageNode.activeSelf) issues.Add(PagePaths[i] + " 默认应隐藏。");
            if (pageNode != null && FindPath(page, PagePaths[i] + "/Card") == null)
                issues.Add(PagePaths[i] + " 缺 Card 语义节点。");
        }

        for (int i = 0; i < 5; i++)
        {
            string tilePath = "Frame/Desktop/Tile" + i;
            GameObject tile = FindPath(page, tilePath);
            if (tile == null) continue;
            if (tile.GetComponentInChildren<Button>(true) == null)
                issues.Add(tilePath + " 缺软件入口 Button。");
            Require<Text>(page, tilePath + "/Name", issues);
            Require<Text>(page, tilePath + "/Badge", issues);
        }

        Button back = FindPath(page, "Frame/Back") != null
            ? FindPath(page, "Frame/Back").GetComponent<Button>() : null;
        if (back == null && FindPath(page, "Frame/Back") != null)
            issues.Add("Frame/Back 缺 Button。");

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].targetGraphic == null)
                issues.Add("按钮缺 targetGraphic：" + PathOf(buttons[i].transform));
        }

        Text[] texts = page.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].font == null)
                issues.Add("文字字体为空：" + PathOf(texts[i].transform));
        }

        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null) issues.Add("缺少 controller：" + ControllerPath);
        for (int i = 0; i < AnimatedPaths.Length; i++)
        {
            GameObject target = FindPath(page, AnimatedPaths[i]);
            if (target == null) continue;
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null) issues.Add(AnimatedPaths[i] + " 缺 CanvasGroup。");
            else if (group.alpha < 0.999f || !group.interactable || !group.blocksRaycasts)
                issues.Add(AnimatedPaths[i] + " 的 CanvasGroup 默认状态应为可见、可交互、可接收射线。");

            Animator animator = target.GetComponent<Animator>();
            if (animator == null)
            {
                issues.Add(AnimatedPaths[i] + " 缺 Animator。");
                continue;
            }
            if (animator.runtimeAnimatorController != controller)
                issues.Add(AnimatedPaths[i] + " 未引用 " + ControllerPath);
            if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
                issues.Add(AnimatedPaths[i] + " Animator 必须使用 UnscaledTime。");
            if (animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
                issues.Add(AnimatedPaths[i] + " Animator 必须使用 AlwaysAnimate。");
            if (animator.applyRootMotion)
                issues.Add(AnimatedPaths[i] + " Animator 不应启用 Root Motion。");
        }

        problems = issues.ToArray();
        return issues.Count == 0;
    }

    static void Require<T>(GameObject root, string path, List<string> issues) where T : Component
    {
        GameObject node = FindPath(root, path);
        if (node == null) { issues.Add("缺少节点：" + path); return; }
        if (node.GetComponent<T>() == null) issues.Add(path + " 缺 " + typeof(T).Name + "。");
    }

    static bool ValidateClip(AnimationClip clip, out string reason)
    {
        reason = "";
        if (clip == null) { reason = "clip 为空"; return false; }
        if (AnimationUtility.GetAnimationEvents(clip).Length != 0) { reason = "包含 AnimationEvent"; return false; }
        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        if (bindings.Length == 0) { reason = "没有曲线"; return false; }
        for (int i = 0; i < bindings.Length; i++)
        {
            EditorCurveBinding binding = bindings[i];
            bool alpha = binding.type == typeof(CanvasGroup) && binding.propertyName == "m_Alpha";
            bool scale = binding.type == typeof(Transform)
                && binding.propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal);
            if (!alpha && !scale)
            {
                reason = "含非 alpha/scale 曲线：" + binding.type.Name + "." + binding.propertyName;
                return false;
            }
        }
        return true;
    }

    static bool ValidateController(RuntimeAnimatorController runtime, AnimationClip clip, out string reason)
    {
        reason = "";
        AnimatorController controller = runtime as AnimatorController;
        if (controller == null) { reason = "controller 为空或不是 AnimatorController"; return false; }
        if (controller.layers.Length != 1) { reason = "应只有一个动画层"; return false; }
        ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
        if (states.Length != 1) { reason = "应只有一个入场状态"; return false; }
        AnimatorState state = states[0].state;
        if (state.motion != clip) { reason = "默认状态未引用 TabletPageEnter.anim"; return false; }
        if (state.writeDefaultValues) { reason = "状态不应回写默认值"; return false; }
        if (controller.layers[0].stateMachine.defaultState != state) { reason = "入场状态不是默认状态"; return false; }
        if (state.behaviours.Length != 0) { reason = "状态不应挂 StateMachineBehaviour"; return false; }
        return true;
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

        string sourceHashBefore = Hash(SourcePrefabPath);
        GameObject page = CreateOrLoad();
        check("TABLET-TEMPLATE-CREATED", page != null);
        string sourceHashAfter = Hash(SourcePrefabPath);
        check("RUNTIME-TABLET-UNCHANGED", sourceHashBefore == sourceHashAfter);

        string[] issues;
        check("TABLET-STRUCTURE-ANIMATION", Validate(page, out issues));
        if (issues != null)
            for (int i = 0; i < issues.Length; i++) lines.Add("  " + issues[i]);

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath);
        if (source != null && page != null)
        {
            List<string> sourcePaths = CollectPaths(source);
            List<string> templatePaths = CollectPaths(page);
            bool samePaths = SameList(sourcePaths, templatePaths);
            check("HIERARCHY-PATHS-PRESERVED", samePaths);
            if (!samePaths) lines.Add("  source=" + sourcePaths.Count + " template=" + templatePaths.Count);

            List<string> sourceButtons = NestedButtonPaths(source);
            List<string> templateButtons = NestedButtonPaths(page);
            bool sameButtons = SameList(sourceButtons, templateButtons);
            check("NESTED-BUTTON-REFERENCES-PRESERVED", sameButtons);
            if (!sameButtons) lines.Add("  source=" + sourceButtons.Count + " template=" + templateButtons.Count);
            else lines.Add("  nestedButtonCount=" + templateButtons.Count);
        }
        else
        {
            check("HIERARCHY-PATHS-PRESERVED", false);
            check("NESTED-BUTTON-REFERENCES-PRESERVED", false);
        }

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        string clipReason;
        check("CLIP-PRESENTATION-ONLY", ValidateClip(clip, out clipReason));
        if (!string.IsNullOrEmpty(clipReason)) lines.Add("  " + clipReason);

        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        string controllerReason;
        check("CONTROLLER-ENTER-ONLY", ValidateController(controller, clip, out controllerReason));
        if (!string.IsNullOrEmpty(controllerReason)) lines.Add("  " + controllerReason);

        check("ANIMATION-ASSETS-PRESENT",
            clip != null && controller != null
            && File.Exists(Path.GetFullPath(ClipPath + ".meta"))
            && File.Exists(Path.GetFullPath(ControllerPath + ".meta"))
            && page != null
            && File.Exists(Path.GetFullPath(PrefabPath + ".meta")));

        Debug.Log("M3_TABLET_UI_CHECKS pass="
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
            Debug.LogError("M3_TABLET_UI_CHECKS_FAILED\n" + error);
            EditorApplication.Exit(1);
        }
    }

    static List<string> CollectPaths(GameObject root)
    {
        var paths = new List<string>();
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            paths.Add(all[i] == root.transform ? "" : PathOf(all[i]));
        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    static List<string> NestedButtonPaths(GameObject root)
    {
        var paths = new List<string>();
        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            GameObject prefab = PrefabUtility.GetCorrespondingObjectFromSource(buttons[i].gameObject);
            if (prefab != null && AssetDatabase.GetAssetPath(prefab) == ButtonPrefabPath)
                paths.Add(PathOf(buttons[i].transform));
        }
        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    static bool SameList(List<string> a, List<string> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
        return true;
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

    static GameObject FindPath(GameObject root, string path)
    {
        if (root == null) return null;
        Transform found = string.IsNullOrEmpty(path) ? root.transform : root.transform.Find(path);
        return found != null ? found.gameObject : null;
    }

    static string Hash(string path)
    {
        using (SHA256 algorithm = SHA256.Create())
            return BitConverter.ToString(algorithm.ComputeHash(File.ReadAllBytes(Path.GetFullPath(path))));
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

    static bool OpenInPrefabStage()
    {
        try
        {
            PrefabStage stage = PrefabStageUtility.OpenPrefab(Path.GetFullPath(PrefabPath));
            return stage != null && stage.prefabContentsRoot != null;
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 Tablet] 打开 Prefab Stage 失败：" + error);
            return false;
        }
    }
}
