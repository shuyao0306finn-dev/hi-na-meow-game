using System;
using System.Collections.Generic;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// M3-D2 / A1 Editor handoff. Editor-only: it creates an editable uGUI template,
/// opens it in Prefab Stage for a local preview, copies it to a candidate path and
/// checks pages. It never marks previews or the page as delivered, never modifies
/// selection-assets.json and never starts a game scene or the formal resource gate.
///
/// The runtime contract stays in <see cref="CatSelectionView.ValidateFormalPage"/>
/// and <see cref="M3SelectionAssets"/>; this file only adds the button-animation,
/// Canvas and template-marker checks that need Editor APIs.
///
/// Generated templates live outside Resources and carry a visible
/// __M3_A1_TEMPLATE_ONLY__ node. A formal candidate must be edited in Prefab Mode,
/// have that marker removed and pass the same checks before anyone flips a flag.
/// </summary>
public static class M3SelectionAssetHandoff
{
    public const string TemplateFolder = "Assets/M3/SelectionPage";
    public const string TemplatePath = TemplateFolder + "/A1SelectionPageTemplate.prefab";
    public const string TemplateMarkerName = "__M3_A1_TEMPLATE_ONLY__";
    public const string ButtonAnimPath = "Assets/Resources/UI/ButtonAnim.controller";
    public const string ButtonPrefabResource = "UI/Button";

    /// <summary>统一菜单根；所有 A1 编辑入口都在 M3 接入 下。</summary>
    public const string MenuRoot = "Meow Kitchen/M3 接入/A1 选猫页/";

    const float PageWidth = 1440f;
    const float PageHeight = 900f;
    const float CardWidth = 310f;
    const float CardHeight = 430f;
    const float CardRowLeft = 46f;
    const float CardRowTop = 155f;
    const float CardGap = 15f;

    static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 1f);
    static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f, 1f);
    static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f, 1f);
    static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f, 1f);
    static readonly Color Placeholder = new Color(0.84f, 0.86f, 0.79f, 0.72f);

    public sealed class CheckReport
    {
        public bool pass;
        public bool deliveryReady;
        public string summary = "";
        public readonly List<string> lines = new List<string>();

        public override string ToString()
        {
            return summary + "\n\n" + string.Join("\n", lines.ToArray());
        }
    }

    [MenuItem(MenuRoot + "创建/刷新可编辑模板...", false, 0)]
    public static void CreateEditableTemplateMenu()
    {
        string folder = Path.GetDirectoryName(TemplatePath).Replace('\\', '/');
        EnsureAssetFolder(folder);
        string picked = EditorUtility.SaveFilePanelInProject(
            "创建 A1 选猫页模板",
            "A1SelectionPageTemplate",
            "prefab",
            "模板只用于编辑和自检，不是正式交付。可另选路径以避免覆盖已有文件。",
            folder);
        if (string.IsNullOrEmpty(picked)) return;
        CreateOrReplaceTemplate(picked, true, false);
    }

    /// <summary>
    /// 生成并保存可编辑模板。纯 Editor 行为：不写 selection-assets.json、不改交付标记、
    /// 不生成正式 prefab。返回保存后的 prefab；取消或失败返回 null。
    /// assetPath 为空时用 TemplatePath，必须位于 Assets/ 下并以 .prefab 结尾。
    /// 非交互调用默认拒绝覆盖；批量合同测试请显式传 allowOverwrite。
    /// </summary>
    public static GameObject CreateOrReplaceTemplate()
    {
        return CreateOrReplaceTemplate(TemplatePath, false, false);
    }

    /// <summary>合同测试入口：指定模板路径，非交互，不覆盖已有文件。</summary>
    public static GameObject CreateOrReplaceTemplate(string assetPath)
    {
        return CreateOrReplaceTemplate(assetPath, false, false);
    }

    /// <summary>菜单/交互入口；interactive=false 时绝不弹出确认框，也不覆盖已有文件。</summary>
    public static GameObject CreateOrReplaceTemplate(string assetPath, bool interactive, bool allowOverwrite)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "请先退出 Play Mode 再生成模板。", "好");
            else Debug.LogError("[MeowKitchen][M3 A1] Play Mode 中不能生成模板。");
            return null;
        }

        string path = string.IsNullOrEmpty(assetPath) ? TemplatePath : NormalizePrefabPath(assetPath);
        if (path == null)
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "模板路径必须在 Assets/ 下并以 .prefab 结尾：" + assetPath, "好");
            else Debug.LogError("[MeowKitchen][M3 A1] 非法模板路径：" + assetPath);
            return null;
        }

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        if (exists && !allowOverwrite)
        {
            if (!interactive)
            {
                Debug.LogError("[MeowKitchen][M3 A1] 模板已存在且未允许覆盖：" + path);
                return null;
            }
            if (!EditorUtility.DisplayDialog("A1 选猫页",
                "模板已存在：\n" + path + "\n\n刷新会覆盖模板上的手动排版。继续？", "刷新模板", "取消"))
                return null;
        }

        GameObject page = null;
        try
        {
            page = BuildPage(true);
            EnsureAssetFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(page, path);
            if (saved == null) throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset 返回空。");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            GameObject reloaded = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (reloaded != null) saved = reloaded;
            Selection.activeObject = saved;
            Debug.Log("[MeowKitchen][M3 A1] 已生成可编辑模板：" + path
                + "；非正式交付，marker=" + TemplateMarkerName
                + "；formalPageDelivered 未修改。");
            if (interactive)
                EditorUtility.DisplayDialog("A1 选猫页",
                    "已生成可编辑模板：\n" + path + "\n\n它不在 Resources 中，带模板标记，formalPageDelivered 仍为 false。",
                    "好");
            return saved;
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 A1] 模板生成失败：" + error);
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "模板生成失败：\n" + error.Message, "好");
            return null;
        }
        finally
        {
            if (page != null) UnityEngine.Object.DestroyImmediate(page);
        }
    }

    [MenuItem(MenuRoot + "在 Prefab Mode 打开模板", false, 1)]
    public static void OpenTemplateMenu()
    {
        string path = SelectedPrefabPath();
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
            || !IsTemplateSource(path))
            path = TemplatePath;
        if (!OpenInPrefabStage(path))
            EditorUtility.DisplayDialog("A1 选猫页",
                "没有找到可打开的模板：" + path + "\n请先执行“创建/刷新可编辑模板”。", "好");
    }

    /// <summary>
    /// 在 Unity 原生 Prefab Stage 中打开指定 prefab（默认模板），用于不看正式场景的局部预览。
    /// 只切换编辑器视图，不实例化到任何运行场景，不写资源标记。资产不存在时返回 false。
    /// </summary>
    public static bool OpenInPrefabStage()
    {
        return OpenInPrefabStage(TemplatePath);
    }

    public static bool OpenInPrefabStage(string assetPath)
    {
        string path = string.IsNullOrEmpty(assetPath) ? TemplatePath : NormalizePrefabPath(assetPath);
        if (path == null || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
        PrefabStage stage = PrefabStageUtility.OpenPrefab(path);
        if (stage == null) return false;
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
        return true;
    }

    [MenuItem(MenuRoot + "复制到正式候选...", false, 2)]
    public static void DuplicateToFormalCandidateMenu()
    {
        string defaultPath;
        string defaultFolder;
        FormalCandidateDefaults(out defaultPath, out defaultFolder);
        EnsureAssetFolder(defaultFolder);
        string target = EditorUtility.SaveFilePanelInProject(
            "复制为 A1 正式候选",
            string.IsNullOrEmpty(defaultPath) ? "CatSelectionPage" : Path.GetFileNameWithoutExtension(defaultPath),
            "prefab",
            "只复制成待编辑候选，不会修改 selection-assets.json。默认地址来自 formalPageResource，可另选。",
            defaultFolder);
        if (string.IsNullOrEmpty(target)) return;

        string source = SelectedPrefabPath();
        if (!string.IsNullOrEmpty(source) && SamePath(source, target))
        {
            EditorUtility.DisplayDialog("A1 选猫页",
                "当前选中的就是目标候选，不能把它自己作为模板源。请选中模板，或改选另一个目标路径。", "好");
            return;
        }
        if (string.IsNullOrEmpty(source) || !source.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
            || !IsTemplateSource(source))
            source = TemplatePath;

        DuplicateToFormalCandidate(source, target, true, false);
    }

    /// <summary>合同测试入口：默认模板 -> formalPageResource 候选，非交互，不覆盖已有文件。</summary>
    public static string DuplicateToFormalCandidate()
    {
        return DuplicateToFormalCandidate(TemplatePath, null, false, false);
    }

    /// <summary>合同测试入口：默认模板 -> 指定候选路径，非交互，不覆盖已有文件。</summary>
    public static string DuplicateToFormalCandidate(string targetPath)
    {
        return DuplicateToFormalCandidate(TemplatePath, targetPath, false, false);
    }

    /// <summary>
    /// 把可编辑模板复制成正式候选。sourceTemplatePath 为空时取 TemplatePath；
    /// targetPath 为空时取 formalPageResource，即 Resources/M3/CatSelectionPage。
    /// 新候选用 CopyAsset；覆盖时保存到现有 prefab 路径，保留原 .meta GUID，不删除旧资源。
    /// 只复制 prefab，不修改 selection-assets.json 的 formalPageDelivered；候选仍带模板标记。
    /// 返回候选路径；取消或失败返回 null。interactive=false 时绝不覆盖。
    /// </summary>
    public static string DuplicateToFormalCandidate(string sourceTemplatePath, string targetPath,
        bool interactive, bool allowOverwrite)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "请先退出 Play Mode 再复制候选。", "好");
            else Debug.LogError("[MeowKitchen][M3 A1] Play Mode 中不能复制候选。");
            return null;
        }

        string source = string.IsNullOrEmpty(sourceTemplatePath)
            ? TemplatePath
            : NormalizePrefabPath(sourceTemplatePath);
        if (source == null)
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "模板源路径必须在 Assets/ 下并以 .prefab 结尾：" + sourceTemplatePath, "好");
            else Debug.LogError("[MeowKitchen][M3 A1] 非法模板源路径：" + sourceTemplatePath);
            return null;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(source) == null)
        {
            bool isDefaultTemplate = SamePath(source, TemplatePath);
            if (!interactive)
            {
                Debug.LogError("[MeowKitchen][M3 A1] 模板尚未生成，不能复制候选：" + source);
                return null;
            }
            if (!isDefaultTemplate)
            {
                EditorUtility.DisplayDialog("A1 选猫页", "选中的模板源不存在：\n" + source
                    + "\n\n请先在 Prefab Mode 中选中或保存一个模板 prefab。", "好");
                return null;
            }
            if (!EditorUtility.DisplayDialog("A1 选猫页",
                "模板尚未生成。现在生成？\n" + source, "生成模板", "取消"))
                return null;
            if (CreateOrReplaceTemplate(source, true, false) == null) return null;
        }

        string target = targetPath;
        if (string.IsNullOrEmpty(target))
        {
            M3SelectionAssets assets;
            string[] errors;
            if (!M3SelectionAssets.TryLoad(out assets, out errors))
            {
                if (interactive) ShowIssues("A1 配置不可用，不能确定正式候选路径。", errors);
                else Debug.LogError("[MeowKitchen][M3 A1] selection-assets.json 不可用，不能确定正式候选路径。");
                return null;
            }
            target = FormalCandidatePath(assets.formalPageResource);
        }
        target = NormalizePrefabPath(target);
        if (target == null)
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "候选路径必须在 Assets/ 下并以 .prefab 结尾。", "好");
            else Debug.LogError("[MeowKitchen][M3 A1] 非法候选路径。");
            return null;
        }

        if (SamePath(source, target))
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "模板源和候选路径相同，不能复制到自身：\n" + target, "好");
            else Debug.LogError("[MeowKitchen][M3 A1] 模板源和候选路径相同：" + target);
            return null;
        }

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(target) != null;
        if (exists && !allowOverwrite)
        {
            if (!interactive)
            {
                Debug.LogError("[MeowKitchen][M3 A1] 候选已存在且未允许覆盖：" + target);
                return null;
            }
            if (!EditorUtility.DisplayDialog("A1 选猫页",
                "正式候选已存在：\n" + target + "\n\n覆盖它不会修改 selection-assets.json，也不会把 formalPageDelivered 置 true。继续？",
                "覆盖候选", "取消"))
                return null;
        }

        EnsureAssetFolder(Path.GetDirectoryName(target).Replace('\\', '/'));
        if (exists)
        {
            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(source);
                bool savedSuccessfully;
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, target, out savedSuccessfully);
                if (!savedSuccessfully || saved == null)
                    throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset 保存候选失败：" + target);
            }
            catch (Exception error)
            {
                Debug.LogError("[MeowKitchen][M3 A1] 覆盖候选失败（未删除旧资源）：" + target + "\n" + error);
                if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "覆盖候选失败（未删除旧资源）：\n" + error.Message, "好");
                return null;
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        else if (!AssetDatabase.CopyAsset(source, target))
        {
            if (interactive) EditorUtility.DisplayDialog("A1 选猫页", "复制模板失败：" + target, "好");
            else Debug.LogError("[MeowKitchen][M3 A1] 复制模板失败：" + target);
            return null;
        }

        AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
        GameObject candidate = AssetDatabase.LoadAssetAtPath<GameObject>(target);
        if (candidate != null) Selection.activeObject = candidate;
        Debug.Log("[MeowKitchen][M3 A1] 已复制可编辑模板：" + source + " -> 正式候选：" + target
            + "；仍未设 formalPageDelivered=true。模板标记仍在，检查会提醒删除。");
        if (interactive)
        {
            EditorUtility.DisplayDialog("A1 选猫页",
                "已复制到：\n" + target + "\n\n这只是候选。请进入 Prefab Mode 编辑，移除 " + TemplateMarkerName
                + " 标记，完成自检后再由负责人决定是否交付。",
                "打开候选");
            if (candidate != null) OpenInPrefabStage(target);
        }
        return target;
    }

    [MenuItem(MenuRoot + "检查当前选中页面", false, 10)]
    public static void ValidateSelectedPageMenu()
    {
        GameObject page = SelectedPage();
        if (page == null)
        {
            EditorUtility.DisplayDialog("A1 选猫页", "请先在 Project 或 Hierarchy 中选中一个 prefab / 页面对象。", "好");
            return;
        }

        bool isTemplate = FindDeep(page.transform, TemplateMarkerName) != null;
        string[] problems;
        bool ok = ValidatePage(page, isTemplate, out problems);
        ShowIssues(ok
                ? (isTemplate ? "模板结构检查通过；它仍带模板标记，不是正式交付。" : "页面通过 A1 Editor 合同检查。")
                : (isTemplate ? "模板结构未通过 A1 Editor 合同检查。" : "页面未通过 A1 Editor 合同检查。"),
            problems);
    }

    /// <summary>
    /// A1 页面的 Editor 侧只读合同：复用 CatSelectionView.ValidateFormalPage
    /// 校验节点层级，再补 Canvas/CanvasScaler、模板标记和六个按钮的动效合同。
    /// 不实例化到场景、不绑定监听、不读 D1/A2、不看交付标记。strict 默认拒绝模板标记。
    /// </summary>
    public static bool ValidatePage(GameObject page, out string[] problems)
    {
        return ValidatePage(page, false, out problems);
    }

    /// <summary>同上；allowTemplateMarker=true 用于检查模板本身，正式候选必须为 false。</summary>
    public static bool ValidatePage(GameObject page, bool allowTemplateMarker, out string[] problems)
    {
        var list = new List<string>();
        if (page == null)
        {
            problems = new[] { "页面为空。" };
            return false;
        }

        string[] runtimeIssues;
        if (!CatSelectionView.ValidateFormalPage(page, out runtimeIssues))
            for (int i = 0; i < runtimeIssues.Length; i++) list.Add(runtimeIssues[i]);

        int canvases = page.GetComponentsInChildren<Canvas>(true).Length;
        if (canvases > 0) list.Add("页面自带 Canvas×" + canvases + "；必须装入现有唯一 Canvas。");
        int scalers = page.GetComponentsInChildren<CanvasScaler>(true).Length;
        if (scalers > 0) list.Add("页面自带 CanvasScaler×" + scalers + "；缩放沿用现有 1440×900 + Expand。");

        if (!allowTemplateMarker && FindDeep(page.transform, TemplateMarkerName) != null)
            list.Add("页面仍带模板标记 " + TemplateMarkerName + "；它只能作为待编辑模板，不能交付。");

        RuntimeAnimatorController expected = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ButtonAnimPath);
        if (expected == null) list.Add("缺少按钮动效资产：" + ButtonAnimPath);

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            string where = PathOf(button.transform);
            Image image = button.GetComponent<Image>();
            if (image == null) list.Add("按钮 " + where + " 缺同节点 Image（应沿用 UI/Button）。");
            else if (button.targetGraphic != image) list.Add("按钮 " + where + " 的 targetGraphic 必须指向同节点 Image。");

            if (button.transition != Selectable.Transition.Animation)
                list.Add("按钮 " + where + " 应使用 Animation 过渡（沿用 UI/Button）。");
            Animator animator = button.GetComponent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
                list.Add("按钮 " + where + " 缺 Animator controller（应引用 Resources/UI/ButtonAnim）。");
            else if (expected != null && animator.runtimeAnimatorController != expected)
                list.Add("按钮 " + where + " 的 Animator controller 必须引用 " + ButtonAnimPath + "。");

            AnimationTriggers triggers = button.animationTriggers;
            if (triggers == null || triggers.normalTrigger != "Normal" || triggers.highlightedTrigger != "Highlighted"
                || triggers.pressedTrigger != "Pressed" || triggers.selectedTrigger != "Selected"
                || triggers.disabledTrigger != "Disabled")
                list.Add("按钮 " + where + " 的五个动效触发名应为 Normal/Highlighted/Pressed/Selected/Disabled。");

            if (button.onClick.GetPersistentEventCount() != 0)
                list.Add("按钮 " + where + " 预绑了持久 OnClick 回调（×"
                    + button.onClick.GetPersistentEventCount() + "）；交互由 CatSelectionView 绑定时唯一接管。");
        }

        problems = list.ToArray();
        return problems.Length == 0;
    }

    /// <summary>
    /// 在内存中生成结构页供合同测试，调用方负责 DestroyImmediate。不写任何资产；
    /// includeTemplateMarker=true 时得到应被正式检查拒绝的模板夹具。
    /// </summary>
    public static GameObject BuildValidationFixture()
    {
        return BuildPage(false);
    }

    public static GameObject BuildValidationFixture(bool includeTemplateMarker)
    {
        return BuildPage(includeTemplateMarker);
    }

    [MenuItem(MenuRoot + "运行 A1 独立自检", false, 20)]
    public static void CheckHandoffInterfaceMenu()
    {
        CheckReport report = RunChecks(false);
        EditorUtility.DisplayDialog(report.pass ? "A1 自检通过" : "A1 自检失败", report.ToString(), "好");
    }

    [MenuItem(MenuRoot + "A1 交接窗口", false, 21)]
    public static void OpenHandoffWindow()
    {
        M3SelectionHandoffWindow.OpenWindow();
    }

    /// <summary>批量检查入口。只检查 A1 页面和 A1 映射，不读取 D1 manifest 或 A2 结束页。</summary>
    public static void RunSelfCheckAndExit()
    {
        CheckReport report = RunChecks(true);
        if (Application.isBatchMode) EditorApplication.Exit(report.pass ? 0 : 1);
    }

    public static CheckReport RunChecks()
    {
        return RunChecks(false);
    }

    public static CheckReport RunChecks(bool verbose)
    {
        var report = new CheckReport();
        report.pass = true;

        GameObject structural = null;
        GameObject marked = null;
        try
        {
            structural = BuildPage(false);
            string[] pageIssues;
            bool pageOk = ValidatePage(structural, false, out pageIssues);
            AddCheck(report, pageOk, "生成器产出的可编辑页面通过运行时节点合同与 Editor 按钮合同。", pageIssues);

            int buttonCount = structural.GetComponentsInChildren<Button>(true).Length;
            bool buttonCountOk = buttonCount == 6;
            AddCheck(report, buttonCountOk, "按钮数量应为 6（四卡 + 确认 + 退出），实际 " + buttonCount + "。", null);

            marked = BuildPage(true);
            string[] markerIssues;
            bool markerRejected = !ValidatePage(marked, false, out markerIssues);
            bool markerNamed = FindDeep(marked.transform, TemplateMarkerName) != null;
            AddCheck(report, markerRejected && markerNamed,
                "模板标记必须被正式页检查明确拒绝，避免占位模板被误报为正式交付。", markerIssues);
        }
        catch (Exception error)
        {
            report.pass = false;
            report.lines.Add("生成/检查异常：" + error.Message);
        }
        finally
        {
            if (structural != null) UnityEngine.Object.DestroyImmediate(structural);
            if (marked != null) UnityEngine.Object.DestroyImmediate(marked);
        }

        GameObject templateAsset = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);
        if (templateAsset != null)
        {
            string[] templateIssues;
            bool templateOk = ValidatePage(templateAsset, true, out templateIssues);
            AddCheck(report, templateOk, "已存在的模板 prefab 结构可用（允许模板标记）：" + TemplatePath, templateIssues);
        }
        else
        {
            report.lines.Add("模板尚未生成（可选）：" + TemplatePath);
        }

        M3SelectionAssets assets = null;
        string[] configIssues;
        bool configOk = M3SelectionAssets.TryLoad(out assets, out configIssues);
        AddCheck(report, configOk, "selection-assets.json 结构与四 PlayerId 映射可读，且不读取 D1/A2。", configIssues);

        bool allPreviewDelivered = false;
        bool formalDelivered = false;
        if (configOk && assets != null)
        {
            allPreviewDelivered = true;
            for (int i = 0; i < M3SelectionAssets.AllPlayerIds.Length; i++)
            {
                PlayerId id = M3SelectionAssets.AllPlayerIds[i];
                string issue;
                Sprite sprite = assets.LoadPreviewSprite(id, out issue);
                if (sprite != null) continue;

                allPreviewDelivered = false;
                M3SelectionPreview preview = assets.FindPreview(id);
                if (preview != null && preview.delivered) AddCheck(report, false, issue, null);
                else report.lines.Add("待交付：" + issue);
            }

            formalDelivered = assets.formalPageDelivered;
            if (formalDelivered)
            {
                string formalPath = FormalCandidatePath(assets.formalPageResource);
                GameObject formalPage = string.IsNullOrEmpty(formalPath)
                    ? null : AssetDatabase.LoadAssetAtPath<GameObject>(formalPath);
                string[] formalIssues = formalPage == null
                    ? new[] { "formalPageDelivered=true 但读不到正式候选：" + formalPath }
                    : Array.Empty<string>();
                bool formalOk = formalPage != null && ValidatePage(formalPage, false, out formalIssues);
                AddCheck(report, formalOk,
                    "formalPageDelivered=true 时，正式候选必须存在并通过页面合同：" + formalPath, formalIssues);
            }
            else
            {
                report.lines.Add("待交付：formalPageDelivered=false（起步状态，不能用于正式开局）。");
            }
        }

        report.deliveryReady = configOk && allPreviewDelivered && formalDelivered && report.pass;
        report.summary = report.pass
            ? "PASS：A1 Editor 接口可用；交付状态=" + (report.deliveryReady ? "READY" : "NOT_READY") + "；依赖=D1/A2 not read"
            : "FAIL：A1 Editor 接口存在结构或配置问题";

        string headline = "M3_D2_A1_HANDOFF_CHECK_" + (report.pass ? "PASS" : "FAIL")
            + " status=" + (report.pass ? "PASS" : "FAIL")
            + " checkType=A1_EDITOR_INTERFACE"
            + " deliveryReady=" + (report.deliveryReady ? "true" : "false")
            + " dependencies=none(d1/a2_not_read)"
            + " template=" + TemplatePath;
        if (report.pass) Debug.Log(headline);
        else Debug.LogError(headline);
        if (verbose)
        {
            for (int i = 0; i < report.lines.Count; i++) Debug.Log("[M3 A1 check] " + report.lines[i]);
        }
        return report;
    }

    static void AddCheck(CheckReport report, bool ok, string description, string[] issues)
    {
        report.lines.Add((ok ? "PASS " : "FAIL ") + description);
        if (issues != null)
            for (int i = 0; i < issues.Length; i++) report.lines.Add("  - " + issues[i]);
        if (!ok) report.pass = false;
    }

    static GameObject BuildPage(bool includeTemplateMarker)
    {
        if (Resources.Load<GameObject>(ButtonPrefabResource) == null)
            throw new InvalidOperationException("缺少 Resources/" + ButtonPrefabResource
                + ".prefab；不能生成符合按钮动效合同的模板。");

        var root = new GameObject("A1 Selection Page Template — NOT DELIVERY", typeof(RectTransform));
        RectTransform page = (RectTransform)root.transform;
        page.sizeDelta = new Vector2(PageWidth, PageHeight);
        page.anchorMin = new Vector2(0.5f, 0.5f);
        page.anchorMax = new Vector2(0.5f, 0.5f);
        page.pivot = new Vector2(0.5f, 0.5f);
        page.anchoredPosition = Vector2.zero;
        page.localScale = Vector3.one;
        root.layer = 5;

        Image background = AddImage(page, Paper);
        background.raycastTarget = true;

        CreateText(page, "Title", "选猫页模板（结构占位，不是正式交付）", 30, TextAnchor.MiddleLeft, Ink,
            48f, 32f, 900f, 48f);
        CreateText(page, "TemplateHint", "复制后在 Prefab Mode 编辑；四个 Preview 的图由 selection-assets.json 运行时映射，不要把假猫图烘进 prefab。",
            16, TextAnchor.MiddleLeft, Muted, 48f, 82f, 1320f, 28f);

        CreateText(page, "PlayerNameLabel", "老板名", 16, TextAnchor.MiddleLeft, Muted, 48f, 120f, 180f, 24f);
        Text playerName = CreateText(page, "PlayerName", "老板名（运行时写入）", 22, TextAnchor.MiddleLeft, Ink,
            48f, 146f, 360f, 34f);
        CreateText(page, "ShopNameLabel", "店名", 16, TextAnchor.MiddleLeft, Muted, 520f, 120f, 180f, 24f);
        Text shopName = CreateText(page, "ShopName", "店名（运行时写入）", 22, TextAnchor.MiddleLeft, Ink,
            520f, 146f, 360f, 34f);

        for (int i = 0; i < M3SelectionAssets.AllPlayerIds.Length; i++)
        {
            PlayerId id = M3SelectionAssets.AllPlayerIds[i];
            string cardName = id.ToString();
            float x = CardRowLeft + i * (CardWidth + CardGap);
            Button button = CreateButton(page, cardName, x, CardRowTop, CardWidth, CardHeight);
            Image cardImage = button.GetComponent<Image>();
            if (cardImage != null) cardImage.color = Color.white;

            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = (i + 1) + " · " + CatLabel(id);
                label.color = Ink;
                label.fontSize = 21;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                RectTransform labelRect = label.rectTransform;
                labelRect.anchorMin = new Vector2(0f, 0f);
                labelRect.anchorMax = new Vector2(1f, 0f);
                labelRect.pivot = new Vector2(0.5f, 0f);
                labelRect.anchoredPosition = new Vector2(0f, 10f);
                labelRect.sizeDelta = new Vector2(-24f, 38f);
            }

            Image preview = CreateImage(button.transform, "Preview", Placeholder);
            RectTransform previewRect = preview.rectTransform;
            previewRect.anchorMin = new Vector2(0f, 0f);
            previewRect.anchorMax = new Vector2(1f, 1f);
            previewRect.offsetMin = new Vector2(18f, 62f);
            previewRect.offsetMax = new Vector2(-18f, -18f);
            previewRect.SetSiblingIndex(0);
            preview.preserveAspect = true;

            RectTransform selected = CreateRect("Selected", button.transform);
            Stretch(selected, 6f);
            Image badge = CreateImage(selected, "Badge", Accent);
            RectTransform badgeRect = badge.rectTransform;
            badgeRect.anchorMin = new Vector2(1f, 1f);
            badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(1f, 1f);
            badgeRect.anchoredPosition = new Vector2(-10f, -10f);
            badgeRect.sizeDelta = new Vector2(64f, 34f);
            Text badgeLabel = CreateText(badge.transform, "BadgeLabel", "已选", 16,
                TextAnchor.MiddleCenter, Color.white, 0f, 0f, 0f, 0f);
            Stretch(badgeLabel.rectTransform, 2f);
            selected.gameObject.SetActive(id == PlayerId.OrangeWhite);
        }

        Text status = CreateText(page, "Status", "状态摘要（运行时写入）", 16, TextAnchor.UpperLeft, Ink,
            48f, 598f, 1320f, 92f);
        status.horizontalOverflow = HorizontalWrapMode.Wrap;
        status.verticalOverflow = VerticalWrapMode.Truncate;

        Button confirm = CreateButton(page, "ConfirmButton", 430f, 716f, 330f, 56f);
        SetButtonLabel(confirm, "确认并开始营业", 19, Paper);
        Button quit = CreateButton(page, "QuitButton", 782f, 716f, 230f, 56f);
        SetButtonLabel(quit, "退出", 19, Paper);

        if (includeTemplateMarker)
        {
            CreateText(page, TemplateMarkerName,
                "TEMPLATE ONLY — 删除此标记并完成检查后才可作为正式候选", 16,
                TextAnchor.MiddleLeft, Accent, 48f, 842f, 1320f, 28f);
        }
        else
        {
            CreateText(page, "EditorNote", "Editor structural fixture only; not delivery art.",
                16, TextAnchor.MiddleLeft, Muted, 48f, 842f, 1320f, 28f);
        }

        ApplyFallbackFont(root);
        return root;
    }

    static Button CreateButton(Transform parent, string name, float x, float y, float width, float height)
    {
        GameObject prefab = Resources.Load<GameObject>(ButtonPrefabResource);
        if (prefab == null)
            throw new InvalidOperationException("缺少 Resources/" + ButtonPrefabResource + ".prefab；不能生成符合按钮动效合同的模板。");

        GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
        go.name = name;
        go.layer = parent.gameObject.layer;
        SetTopLeft((RectTransform)go.transform, x, y, width, height);
        Button button = go.GetComponent<Button>();
        if (button == null) button = go.AddComponent<Button>();
        return button;
    }

    static void SetButtonLabel(Button button, string value, int size, Color color)
    {
        Text label = button.GetComponentInChildren<Text>(true);
        if (label == null)
        {
            label = CreateText(button.transform, "Label", "", size, TextAnchor.MiddleCenter, color, 0f, 0f, 0f, 0f);
            Stretch(label.rectTransform, 6f);
        }
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
    }

    static GameObject SelectedPage()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected != null)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null
                && selected.transform.IsChildOf(stage.prefabContentsRoot.transform))
                return stage.prefabContentsRoot;

            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(selected);
            return root != null ? root : selected;
        }
        string path = AssetDatabase.GetAssetPath(Selection.activeObject);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    static void ShowIssues(string title, string[] issues)
    {
        if (issues == null || issues.Length == 0)
        {
            EditorUtility.DisplayDialog("A1 选猫页", title + "\n\n没有发现结构问题。", "好");
            return;
        }
        var text = new System.Text.StringBuilder(title);
        text.Append("\n\n");
        int count = Math.Min(issues.Length, 12);
        for (int i = 0; i < count; i++)
        {
            if (i > 0) text.Append('\n');
            text.Append("• ").Append(issues[i]);
        }
        if (issues.Length > count) text.Append("\n…共 ").Append(issues.Length).Append(" 项");
        EditorUtility.DisplayDialog("A1 选猫页", text.ToString(), "好");
    }

    static string FormalCandidatePath(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        return "Assets/Resources/" + key.Replace('\\', '/') + ".prefab";
    }

    static string NormalizePrefabPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return null;
        string path = assetPath.Trim().Replace('\\', '/');
        if (!path.StartsWith("Assets/", StringComparison.Ordinal)) return null;
        if (path.Contains("..")) return null;
        if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) path += ".prefab";
        if (path.Length <= "Assets/.prefab".Length) return null;
        return path;
    }

    static void EnsureAssetFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return;
        string[] parts = folder.Replace('\\', '/').Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            if (string.IsNullOrEmpty(parts[i])) continue;
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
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

    static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    static string CatLabel(PlayerId id)
    {
        switch (id)
        {
            case PlayerId.Cow: return "奶牛猫";
            case PlayerId.Siamese: return "暹罗猫";
            case PlayerId.Tabby: return "狸花猫";
            case PlayerId.OrangeWhite: return "橘白猫";
            default: return id.ToString();
        }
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

    static Image AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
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

    static Font cachedEditorFont;
    static bool editorFontWarningLogged;

    /// <summary>
    /// Unity 2022.3 的内置字体是 LegacyRuntime.ttf（Arial.ttf 已废弃），
    /// 旧版本再用 Arial.ttf 兜底。字体只用于模板预览，正式页仍由运行时注入字体。
    /// </summary>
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
            Debug.LogWarning("[MeowKitchen][M3 A1] 读不到内置字体，模板文字在 Prefab Mode 中可能不可见；请手动指定项目字体。");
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

    /// <summary>当前选中的 prefab 资产路径；Prefab Stage 里选中子节点时取所在 prefab。不是 prefab 返回空。</summary>
    static string SelectedPrefabPath()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected != null)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null
                && selected.transform.IsChildOf(stage.prefabContentsRoot.transform))
                return stage.assetPath;
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(selected);
            return AssetDatabase.GetAssetPath(root != null ? root : selected);
        }
        return AssetDatabase.GetAssetPath(Selection.activeObject);
    }

    /// <summary>菜单复制只接受带模板标记的源；Prefab Stage 以当前编辑内容为准，避免误选正式候选。</summary>
    static bool IsTemplateSource(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.prefabContentsRoot != null && SamePath(stage.assetPath, path))
            return FindDeep(stage.prefabContentsRoot.transform, TemplateMarkerName) != null;
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return asset != null && FindDeep(asset.transform, TemplateMarkerName) != null;
    }

    static void FormalCandidateDefaults(out string path, out string folder)
    {
        path = null;
        folder = TemplateFolder;
        M3SelectionAssets assets;
        string[] errors;
        if (!M3SelectionAssets.TryLoad(out assets, out errors)) return;
        string candidate = FormalCandidatePath(assets.formalPageResource);
        if (string.IsNullOrEmpty(candidate)) return;
        path = candidate;
        folder = Path.GetDirectoryName(candidate).Replace('\\', '/');
    }

    static bool SamePath(string a, string b)
    {
        return string.Equals((a ?? "").Replace('\\', '/'), (b ?? "").Replace('\\', '/'),
            StringComparison.OrdinalIgnoreCase);
    }

    static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }
}

/// <summary>Small Editor window for the same handoff actions; no Runtime component is added.</summary>
public sealed class M3SelectionHandoffWindow : EditorWindow
{
    Vector2 scroll;
    string lastResult = "尚未运行自检。";

    public static void OpenWindow()
    {
        M3SelectionHandoffWindow window = GetWindow<M3SelectionHandoffWindow>("A1 选猫页交接");
        window.minSize = new Vector2(560f, 470f);
        window.Show();
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("M3 接入 / A1 选猫页交接", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "模板只用于复制、排版和自检，不是正式交付；生成/复制不会修改 selection-assets.json 的 formalPageDelivered。\n" +
            "四个 Preview 的图只从 Resources/M3/selection-assets.json 映射读取，不要用假猫图代替 A1 美术。",
            MessageType.Info);

        if (GUILayout.Button("1. 创建 / 刷新可编辑模板...（可选路径，防误覆盖）"))
            M3SelectionAssetHandoff.CreateEditableTemplateMenu();
        if (GUILayout.Button("2. 在 Prefab Mode 打开模板（独立预览）"))
            M3SelectionAssetHandoff.OpenTemplateMenu();
        if (GUILayout.Button("3. 复制到正式候选路径..."))
            M3SelectionAssetHandoff.DuplicateToFormalCandidateMenu();
        if (GUILayout.Button("4. 检查当前选中页面"))
            M3SelectionAssetHandoff.ValidateSelectedPageMenu();
        if (GUILayout.Button("5. 运行 A1 独立自检"))
        {
            var report = M3SelectionAssetHandoff.RunChecks(false);
            lastResult = report.ToString();
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("最近一次自检", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(lastResult, GUILayout.MinHeight(130f));
        EditorGUILayout.EndScrollView();
    }
}
