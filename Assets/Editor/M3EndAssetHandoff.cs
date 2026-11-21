using System;
using System.Collections.Generic;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

/// <summary>
/// M3-D3 / A2 的 Editor 接入工具。内容同事可从这里创建或复制一张可编辑的结束页 prefab，
/// 再用 M3EndAssets.ValidateFormalPage 检查同一套运行时节点合同。
///
/// 本工具只生成中性布局骨架和动态文案槽，不生成贴图、不说自己已交付正式美术，
/// 也绝不修改 Resources/M3/end-assets.json 或 formalPageDelivered。A2 检查只依赖
/// M3EndAssets，不读取 D1/A1 的资产清单或构建门。
/// </summary>
public static class M3EndAssetHandoff
{
    public const string DefaultTemplatePath = "Assets/M3A2/EndShiftPage_TEMPLATE.prefab";
    public const string FormalPagePath = "Assets/Resources/M3/EndShiftPage.prefab";
    const string MenuRoot = "Meow Kitchen/M3 接入/A2 结束页/";
    const string ButtonResource = "UI/Button";
    const string TemplateRootName = "EndShiftPage_TEMPLATE";
    const float PageWidth = 1440f;
    const float PageHeight = 900f;
    const float PanelWidth = 1040f;
    const float ButtonWidth = 226f;
    const float ButtonHeight = 58f;
    const float ButtonGap = 12f;

    static readonly Color Backdrop = new Color(0.08f, 0.12f, 0.10f, 0.62f);
    static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.98f);
    static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f, 1f);
    static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f, 1f);
    static readonly Color Rule = new Color(0.74f, 0.70f, 0.58f, 0.55f);

    /// <summary>
    /// 在指定 prefab 路径创建可编辑的两态结束页模板。目标已存在时拒绝覆盖。
    /// 保存后会用共享 validator 重新读取资产校验；失败时删除本次新建的资产。
    /// 本方法不修改 A2 JSON，也不设置正式交付。
    /// </summary>
    public static bool CreateEditableTemplate(string assetPath, out string[] issues)
    {
        var problems = new List<string>();
        assetPath = NormalizeAssetPath(assetPath);
        ValidateNewPrefabPath(assetPath, problems);
        if (problems.Count > 0)
        {
            issues = problems.ToArray();
            return false;
        }

        GameObject root = null;
        bool createdAsset = false;
        try
        {
            EnsureFolder(assetPath);
            root = BuildTemplateObject();
            root.name = Path.GetFileNameWithoutExtension(assetPath);

            string[] structureIssues;
            if (!M3EndAssets.ValidateFormalPage(root, out structureIssues))
                AddIssues(problems, structureIssues, "生成对象未通过共享结构校验。");

            if (problems.Count > 0)
            {
                issues = problems.ToArray();
                return false;
            }

            bool saved;
            PrefabUtility.SaveAsPrefabAsset(root, assetPath, out saved);
            createdAsset = saved;
            if (!saved)
            {
                problems.Add("Unity 未保存 prefab：" + assetPath + "。");
                issues = problems.ToArray();
                return false;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (loaded == null)
            {
                problems.Add("保存后无法重新读取 prefab：" + assetPath + "。");
                AssetDatabase.DeleteAsset(assetPath);
                createdAsset = false;
                issues = problems.ToArray();
                return false;
            }

            string[] savedIssues;
            if (!M3EndAssets.ValidateFormalPage(loaded, out savedIssues))
                AddIssues(problems, savedIssues, "保存后的 prefab 未通过共享结构校验。");

            if (problems.Count == 0)
            {
                Selection.activeObject = loaded;
                EditorGUIUtility.PingObject(loaded);
                Debug.Log("[MeowKitchen][M3 A2] 已创建非正式可编辑结束页模板：" + assetPath
                    + "。它不会自动成为正式交付。");
            }
            else if (createdAsset)
            {
                AssetDatabase.DeleteAsset(assetPath);
                createdAsset = false;
            }

            issues = problems.ToArray();
            return problems.Count == 0;
        }
        catch (Exception error)
        {
            if (createdAsset) AssetDatabase.DeleteAsset(assetPath);
            problems.Add("创建结束页模板异常：" + error.GetType().Name + ": " + error.Message);
            issues = problems.ToArray();
            return false;
        }
        finally
        {
            if (root != null) UObject.DestroyImmediate(root);
        }
    }

    /// <summary>
    /// 读取一个 prefab 资产的真实序列化内容，并只通过 M3EndAssets.ValidateFormalPage 检查。
    /// 不依赖 D1/A1，不修改 prefab，也不读取或写入正式交付标记。
    /// </summary>
    public static bool ValidateEndPagePrefab(string assetPath, out string[] issues)
    {
        assetPath = NormalizeAssetPath(assetPath);
        var problems = new List<string>();
        if (string.IsNullOrEmpty(assetPath))
        {
            issues = new[] { "没有指定结束页 prefab 路径。" };
            return false;
        }
        if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal) ||
            !assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            issues = new[] { "结束页路径必须是 Assets/ 下的 .prefab：" + assetPath + "。" };
            return false;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            issues = new[] { "读不到结束页 prefab：" + assetPath + "。" };
            return false;
        }

        GameObject contents = null;
        try
        {
            contents = PrefabUtility.LoadPrefabContents(assetPath);
            string[] sharedIssues;
            bool valid = M3EndAssets.ValidateFormalPage(contents, out sharedIssues);
            if (!valid) AddIssues(problems, sharedIssues, "M3EndAssets.ValidateFormalPage returned false.");
            issues = problems.ToArray();
            return valid && problems.Count == 0;
        }
        catch (Exception error)
        {
            problems.Add("检查结束页 prefab 异常：" + error.GetType().Name + ": " + error.Message);
            issues = problems.ToArray();
            return false;
        }
        finally
        {
            if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    [MenuItem(MenuRoot + "Create Editable Template...", false, 20)]
    public static void CreateTemplateFromMenu()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "创建 M3 A2 结束页可编辑模板",
            Path.GetFileNameWithoutExtension(DefaultTemplatePath),
            "prefab",
            "选择非正式模板位置。创建后仍需接入 Resources/M3/EndShiftPage.prefab 并人工验收；工具不会自动设正式交付。");
        if (string.IsNullOrEmpty(path)) return;

        string[] issues;
        bool ok = CreateEditableTemplate(path, out issues);
        if (ok)
        {
            EditorUtility.DisplayDialog(
                "M3 A2 结束页模板",
                "已创建可编辑模板：\n" + path
                + "\n\n两态节点已符合当前结束页合同。请继续替换视觉、编辑按钮样式，并运行“Validate Selected End Page”。"
                + "\n\n正式接入目标仍是：" + FormalPagePath
                + "\n此操作没有修改 end-assets.json，也不是正式交付。",
                "好");
            return;
        }

        EditorUtility.DisplayDialog("M3 A2 结束页模板创建失败", JoinIssues(issues), "好");
    }

    [MenuItem(MenuRoot + "Duplicate Selected as Editable Copy...", false, 21)]
    public static void DuplicateSelectedFromMenu()
    {
        string source = SelectedPrefabPath();
        if (string.IsNullOrEmpty(source))
        {
            EditorUtility.DisplayDialog(
                "M3 A2 复制结束页",
                "请先在 Project 或 Hierarchy 中选中一个 prefab 资产（或其场景实例）。",
                "好");
            return;
        }
        string name = Path.GetFileNameWithoutExtension(source) + "_EDIT";
        string destination = EditorUtility.SaveFilePanelInProject(
            "复制为可编辑结束页",
            name,
            "prefab",
            "复制一个新 prefab 用于编辑。原文件不会被改动；工具不会自动设正式交付。");
        if (string.IsNullOrEmpty(destination)) return;

        destination = NormalizeAssetPath(destination);
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("M3 A2 复制结束页", "目标路径不能与原 prefab 相同。", "好");
            return;
        }

        var problems = new List<string>();
        ValidateNewPrefabPath(destination, problems);
        if (problems.Count > 0)
        {
            EditorUtility.DisplayDialog("M3 A2 复制结束页", string.Join("\n", problems.ToArray()), "好");
            return;
        }

        try
        {
            EnsureFolder(destination);
            if (!AssetDatabase.CopyAsset(source, destination))
            {
                EditorUtility.DisplayDialog("M3 A2 复制结束页", "Unity 未能复制 prefab：\n" + destination, "好");
                return;
            }

            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            GameObject copied = AssetDatabase.LoadAssetAtPath<GameObject>(destination);
            Selection.activeObject = copied;
            EditorGUIUtility.PingObject(copied);

            string[] issues;
            bool valid = ValidateEndPagePrefab(destination, out issues);
            if (!valid)
            {
                EditorUtility.DisplayDialog(
                    "M3 A2 已复制，但结构尚未通过",
                    "已创建副本：\n" + destination + "\n\n" + JoinIssues(issues)
                    + "\n\n请继续编辑；这不是正式交付。",
                    "好");
                return;
            }

            EditorUtility.DisplayDialog(
                "M3 A2 复制完成",
                "已创建可编辑副本：\n" + destination
                + "\n\n共享结构校验通过。工具没有修改 end-assets.json，也不是正式交付。",
                "好");
        }
        catch (Exception error)
        {
            EditorUtility.DisplayDialog(
                "M3 A2 复制结束页异常",
                error.GetType().Name + ": " + error.Message,
                "好");
        }
    }

    [MenuItem(MenuRoot + "Preview Selected in Prefab Mode", false, 22)]
    public static void PreviewSelectedInPrefabMode()
    {
        string path = SelectedPrefabPath();
        if (string.IsNullOrEmpty(path))
        {
            EditorUtility.DisplayDialog(
                "M3 A2 预览结束页",
                "请先在 Project 或 Hierarchy 中选中一个结束页 prefab（或其场景实例）。",
                "好");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("M3 A2 预览结束页", "读不到 prefab：\n" + path, "好");
            return;
        }

        // Unity 在独立预览舞台打开 prefab；本方法不改场景、不运行 EndShiftView，
        // 也不切换或保存两态。局部改动只有内容同事在 Prefab Mode 主动保存时才写回资产。
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        AssetDatabase.OpenAsset(prefab);
    }

    [MenuItem(MenuRoot + "Validate Selected Page", false, 23)]
    public static void ValidateSelectedFromMenu()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog(
                "M3 A2 检查结束页",
                "请先选中结束页 prefab 资产，或选中场景中的结束页根对象。",
                "好");
            return;
        }

        string assetPath = SelectedPrefabPath();
        string[] issues;
        bool valid;
        string subject;
        if (!string.IsNullOrEmpty(assetPath))
        {
            subject = assetPath;
            valid = ValidateEndPagePrefab(assetPath, out issues);
        }
        else
        {
            subject = selected.name + "（场景对象）";
            valid = M3EndAssets.ValidateFormalPage(selected, out issues);
        }

        if (valid)
        {
            Debug.Log("[MeowKitchen][M3 A2][PASS] " + subject + " 通过 M3EndAssets.ValidateFormalPage。未修改正式交付标记。");
            EditorUtility.DisplayDialog(
                "M3 A2 结构检查通过",
                subject + "\n\n已通过 M3EndAssets.ValidateFormalPage。"
                + "\n\n本检查只验证节点与按钮合同，不代表美术或两态实机验收。end-assets.json 未改变。",
                "好");
            return;
        }

        string details = JoinIssues(issues);
        Debug.LogWarning("[MeowKitchen][M3 A2][FAIL] " + subject + "\n" + details);
        EditorUtility.DisplayDialog("M3 A2 结构检查未通过", subject + "\n\n" + details, "好");
    }

    [MenuItem(MenuRoot + "Open Configured Page", false, 24)]
    public static void OpenConfiguredFromMenu()
    {
        string[] loadIssues;
        M3EndAssets assets;
        if (!M3EndAssets.TryLoad(out assets, out loadIssues) || assets == null)
        {
            EditorUtility.DisplayDialog("M3 A2 配置不可用", JoinIssues(loadIssues), "好");
            return;
        }

        string path = "Assets/Resources/" + assets.formalPageResource + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog(
                "M3 A2 结束页尚未创建",
                "当前配置指向：\n" + path
                + "\n\n但文件不存在。formalPageDelivered=" + assets.formalPageDelivered
                + "。可先创建或复制模板，再放到该路径。",
                "好");
            return;
        }

        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        AssetDatabase.OpenAsset(prefab);
    }

    /// <summary>
    /// 无 D1/A1 依赖的 A2 工厂自检。每次在 Assets 根下创建唯一临时目录，生成并检查后
    /// 只删除本次新建的目录，绝不预删或触碰既有文件。临时目录不在 Resources 下。
    /// 批处理入口：Unity.exe -batchmode -quit -projectPath &lt;工程&gt; -executeMethod M3EndAssetHandoff.RunTemplateSelfCheck
    /// </summary>
    [MenuItem(MenuRoot + "Run Template Self-check", false, 30)]
    public static void RunTemplateSelfCheck()
    {
        string configPath = Path.Combine(Application.dataPath, "Resources", M3EndAssets.ResourcePath + ".json");
        byte[] before = File.Exists(configPath) ? File.ReadAllBytes(configPath) : new byte[0];
        string selfCheckFolder = string.Empty;
        string selfCheckPath = string.Empty;
        bool createdSelfCheckFolder = false;
        var problems = new List<string>();
        bool ok = false;
        try
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            for (int attempt = 0; attempt < 8; attempt++)
            {
                string folderName = "__M3EndAssetHandoffSelfCheck_" + Guid.NewGuid().ToString("N");
                string candidateFolder = "Assets/" + folderName;
                string absoluteFolder = Path.Combine(projectRoot,
                    candidateFolder.Replace('/', Path.DirectorySeparatorChar));
                if (Directory.Exists(absoluteFolder) || File.Exists(absoluteFolder) ||
                    AssetDatabase.IsValidFolder(candidateFolder) ||
                    AssetDatabase.LoadMainAssetAtPath(candidateFolder) != null)
                    continue;

                string folderGuid = AssetDatabase.CreateFolder("Assets", folderName);
                if (string.IsNullOrEmpty(folderGuid))
                    break;

                // 路径在上方已确认不存在；从这一刻起该目录只属于本次自检。
                selfCheckFolder = candidateFolder;
                createdSelfCheckFolder = true;
                selfCheckPath = candidateFolder + "/EndShiftPageTemplate.prefab";
                break;
            }

            if (string.IsNullOrEmpty(selfCheckPath))
            {
                problems.Add("无法创建本次自检专用的唯一临时目录；未触碰任何既有文件。");
            }
            else
            {
                string[] createIssues;
                ok = CreateEditableTemplate(selfCheckPath, out createIssues);
                if (!ok) AddIssues(problems, createIssues, "模板工厂返回失败。");

                if (ok)
                {
                    string[] validateIssues;
                    ok = ValidateEndPagePrefab(selfCheckPath, out validateIssues);
                    if (!ok) AddIssues(problems, validateIssues, "工厂产物的独立复核失败。");
                }

                if (ok)
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(selfCheckPath);
                    Button[] buttons = prefab == null
                        ? new Button[0]
                        : prefab.GetComponentsInChildren<Button>(true);
                    if (buttons.Length != 4)
                    {
                        ok = false;
                        problems.Add("自检预期四个按钮，实际为 " + buttons.Length + "。");
                    }
                    for (int i = 0; i < buttons.Length; i++)
                    {
                        if (buttons[i].onClick.GetPersistentEventCount() != 0)
                        {
                            ok = false;
                            problems.Add("自检按钮 " + buttons[i].name + " 带持久 OnClick，模板不应预绑回调。");
                        }
                    }
                }
            }

            byte[] after = File.Exists(configPath) ? File.ReadAllBytes(configPath) : new byte[0];
            if (!BytesEqual(before, after))
            {
                ok = false;
                problems.Add("自检发现 end-assets.json 被改动；A2 工厂不得自动设正式交付。");
            }
        }
        catch (Exception error)
        {
            ok = false;
            problems.Add("A2 工厂自检异常：" + error.GetType().Name + ": " + error.Message);
        }
        finally
        {
            if (createdSelfCheckFolder && !string.IsNullOrEmpty(selfCheckFolder))
            {
                try
                {
                    if (!AssetDatabase.DeleteAsset(selfCheckFolder))
                    {
                        ok = false;
                        problems.Add("本次自检临时目录未能删除，请手动检查：" + selfCheckFolder + "。");
                    }
                }
                catch (Exception cleanupError)
                {
                    ok = false;
                    problems.Add("清理本次自检临时目录异常：" + cleanupError.GetType().Name
                        + ": " + cleanupError.Message + "；目录：" + selfCheckFolder + "。");
                }
            }
        }

        if (ok)
        {
            Debug.Log("[MeowKitchen][M3 A2][PASS] 模板工厂自检：共享结构校验通过，四个按钮无持久回调，正式 JSON 未变。");
        }
        else
        {
            Debug.LogError("[MeowKitchen][M3 A2][FAIL] 模板工厂自检：\n" + string.Join("\n", problems.ToArray()));
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(ok ? 0 : 1);
    }

    static GameObject BuildTemplateObject()
    {
        var root = new GameObject(TemplateRootName, typeof(RectTransform), typeof(CanvasGroup));
        root.layer = UiLayer();
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.localScale = Vector3.one;
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.sizeDelta = new Vector2(PageWidth, PageHeight);

        Image backdrop = root.AddComponent<Image>();
        backdrop.color = Backdrop;
        backdrop.raycastTarget = true;

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        RectTransform awaitPanel = NewRect("AwaitPanel", root.transform);
        Center(awaitPanel, PanelWidth, 260f, 0f, -170f);
        AddPanelImage(awaitPanel, Paper);
        CreateText(awaitPanel, "AwaitMessage", "AwaitMessage · 运行时写入", 24,
            TextAnchor.MiddleCenter, Ink, 44f, 42f, 952f, 82f);
        CreateText(awaitPanel, "AwaitRank", "AwaitRank · 运行时写入", 18,
            TextAnchor.MiddleCenter, Muted, 44f, 134f, 952f, 62f);
        AddRule(awaitPanel, 44f, 118f, 952f);

        RectTransform optionsPanel = NewRect("EndOptionsPanel", root.transform);
        Center(optionsPanel, PanelWidth, 620f, 0f, 0f);
        AddPanelImage(optionsPanel, Paper);
        CreateText(optionsPanel, "DayMessage", "DayMessage · 运行时写入", 25,
            TextAnchor.MiddleCenter, Ink, 44f, 38f, 952f, 88f);
        CreateText(optionsPanel, "ShopLabel", "店名", 14,
            TextAnchor.MiddleLeft, Muted, 44f, 138f, 64f, 30f);
        CreateText(optionsPanel, "ShopName", "ShopName · 运行时写入", 18,
            TextAnchor.MiddleLeft, Ink, 116f, 138f, 880f, 32f);
        CreateText(optionsPanel, "RankMessage", "RankMessage · 运行时写入", 17,
            TextAnchor.MiddleCenter, Muted, 44f, 188f, 952f, 74f);
        AddRule(optionsPanel, 44f, 408f, 952f);

        CreateButton(optionsPanel, "ReviewsButton", "查看评价", 44f, 466f);
        CreateButton(optionsPanel, "RankingButton", "店铺排行",
            44f + ButtonWidth + ButtonGap, 466f);
        CreateButton(optionsPanel, "ReplayButton", "重新体验",
            44f + (ButtonWidth + ButtonGap) * 2f, 466f);
        CreateButton(optionsPanel, "QuitButton", "退出",
            44f + (ButtonWidth + ButtonGap) * 3f, 466f);

        // 默认只显示未收款态，方便在 Prefab 模式下编辑；已收末款态可在 Hierarchy 中临时启用。
        optionsPanel.gameObject.SetActive(false);
        SetLayerRecursive(root, UiLayer());
        return root;
    }

    static Button CreateButton(Transform parent, string name, string label, float x, float y)
    {
        GameObject prefab = Resources.Load<GameObject>(ButtonResource);
        if (prefab == null)
            throw new InvalidOperationException("缺少 Resources/" + ButtonResource + ".prefab，无法生成符合 UI/Button 的结束页按钮。");

        GameObject go = (GameObject)UObject.Instantiate(prefab, parent, false);
        go.name = name;
        RectTransform rect = (RectTransform)go.transform;
        SetTopLeft(rect, x, y, ButtonWidth, ButtonHeight);

        Button button = go.GetComponent<Button>();
        if (button == null) button = go.AddComponent<Button>();
        Image image = go.GetComponent<Image>();
        if (image == null) image = go.AddComponent<Image>();
        button.targetGraphic = image;

        Animator animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        if (animator.runtimeAnimatorController == null)
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("UI/ButtonAnim");

        Text text = go.GetComponentInChildren<Text>(true);
        if (text != null)
        {
            text.text = label;
            text.color = Paper;
            text.fontSize = 19;
            text.supportRichText = false;
            text.raycastTarget = false;
        }

        if (button.onClick.GetPersistentEventCount() != 0)
            throw new InvalidOperationException("UI/Button 源 prefab 含持久 OnClick，结束页模板拒绝继承预绑回调。");

        return button;
    }

    static Text CreateText(Transform parent, string name, string value, int size,
        TextAnchor alignment, Color color, float x, float y, float width, float height)
    {
        RectTransform rect = NewRect(name, parent);
        SetTopLeft(rect, x, y, width, height);
        Text text = rect.gameObject.AddComponent<Text>();
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    static void AddPanelImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
    }

    static void AddRule(Transform parent, float x, float y, float width)
    {
        RectTransform rect = NewRect("Rule", parent);
        SetTopLeft(rect, x, y, width, 2f);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Rule;
        image.raycastTarget = false;
    }

    static void Center(RectTransform rect, float width, float height, float x, float y)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null) return;
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
            SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }

    static int UiLayer()
    {
        int layer = LayerMask.NameToLayer("UI");
        return layer >= 0 ? layer : 5;
    }

    static string SelectedPrefabPath()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null) return string.Empty;

        string path = AssetDatabase.GetAssetPath(selected);
        if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            return NormalizeAssetPath(path);

        if (PrefabUtility.IsPartOfPrefabInstance(selected))
        {
            GameObject root = PrefabUtility.GetNearestPrefabInstanceRoot(selected);
            path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return NormalizeAssetPath(path);
        }

        return string.Empty;
    }

    static string NormalizeAssetPath(string path)
    {
        return string.IsNullOrEmpty(path) ? string.Empty : path.Replace('\\', '/');
    }

    static void ValidateNewPrefabPath(string assetPath, List<string> problems)
    {
        if (string.IsNullOrEmpty(assetPath))
        {
            problems.Add("必须指定新 prefab 的 Assets/ 路径。");
            return;
        }
        if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal))
            problems.Add("prefab 必须保存在 Assets/ 下：" + assetPath + "。");
        if (!assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            problems.Add("目标文件必须使用 .prefab 扩展名：" + assetPath + "。");
        bool exists = AssetDatabase.LoadMainAssetAtPath(assetPath) != null;
        if (!exists && assetPath.StartsWith("Assets/", StringComparison.Ordinal))
        {
            string absolutePath = AssetPathToAbsolute(assetPath);
            exists = File.Exists(absolutePath) || Directory.Exists(absolutePath);
        }
        if (exists)
            problems.Add("目标已存在，工具不会覆盖：" + assetPath + "。");
    }

    static string AssetPathToAbsolute(string assetPath)
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.GetFullPath(Path.Combine(projectRoot,
            assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    static void EnsureFolder(string assetPath)
    {
        int lastSlash = assetPath.LastIndexOf('/');
        if (lastSlash < 0) return;
        string folder = assetPath.Substring(0, lastSlash);
        string[] parts = folder.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    static void AddIssues(List<string> target, string[] source, string fallback)
    {
        if (source != null && source.Length > 0)
        {
            for (int i = 0; i < source.Length; i++)
                if (!string.IsNullOrEmpty(source[i])) target.Add(source[i]);
            return;
        }
        if (!string.IsNullOrEmpty(fallback)) target.Add(fallback);
    }

    static bool BytesEqual(byte[] left, byte[] right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left == null || right == null || left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
            if (left[i] != right[i]) return false;
        return true;
    }

    static string JoinIssues(string[] issues)
    {
        return issues == null || issues.Length == 0
            ? "没有返回更具体的诊断。"
            : string.Join("\n", issues);
    }
}