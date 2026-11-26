using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M3-D1 content handoff window. It writes manifest metadata for one requirement row,
/// reuses M3AssetManifest.Validate for that row, and never creates, moves or copies art assets.
/// </summary>
public sealed class M3WorldAssetHandoff : EditorWindow
{
    public const string ManifestPath = "Assets/Resources/M3/asset-manifest.json";
    public const string FragmentFormat = "m3-world-asset-handoff/1";
    const string FixtureMarker = "FIXTURE_NON_FORMAL";
    const string SessionUndoName = "M3 Asset Handoff Save";

    [Serializable]
    sealed class HandoffFragment
    {
        public string format;
        public string createdUtc;
        public string unityVersion;
        public string notice;
        public M3AssetRecord asset;
    }

    sealed class SlotIssue
    {
        public string code;
        public string message;
        public string action;

        public SlotIssue(string code, string message, string action)
        {
            this.code = code;
            this.message = message;
            this.action = action;
        }
    }

    [SerializeField] string undoDiskText;
    [SerializeField] bool undoDiskTextIsValid;
    [NonSerialized] M3AssetManifest manifest;
    [NonSerialized] string loadedText;
    [NonSerialized] string lastWrittenDiskText;
    [NonSerialized] string manifestError;
    [NonSerialized] M3Requirement[] filtered;
    [NonSerialized] int selectedRequirement = -1;
    [NonSerialized] int categoryFilter;
    [NonSerialized] string search = string.Empty;
    [NonSerialized] GameObject pickedPrefab;
    [NonSerialized] M3AssetRecord draft;
    [NonSerialized] bool dirty;
    [NonSerialized] List<SlotIssue> previewIssues = new List<SlotIssue>();
    [NonSerialized] string status;
    [NonSerialized] MessageType statusType = MessageType.Info;
    [NonSerialized] Vector2 scroll;
    [NonSerialized] bool suppressUndoBridge;

    public const string MenuRoot = "Meow Kitchen/M3 接入/";

    [MenuItem(MenuRoot + "打开资源交接", false, 30)]
    public static void Open()
    {
        M3WorldAssetHandoff window = GetWindow<M3WorldAssetHandoff>("M3 资源交接");
        window.minSize = new Vector2(620f, 650f);
        window.Show();
    }

    [MenuItem(MenuRoot + "批量合并交接片段目录...", false, 31)]
    public static void BatchMergeFromMenu()
    {
        M3WorldAssetHandoff window = GetWindow<M3WorldAssetHandoff>("M3 资源交接");
        window.BatchMergeFragments();
    }

    [MenuItem(MenuRoot + "运行资源交接自检", false, 32)]
    public static void RunSelfChecksMenu()
    {
        bool pass = RunSelfChecks();
        if (Application.isBatchMode) return;
        EditorUtility.DisplayDialog(
            pass ? "M3 资源交接自检通过" : "M3 资源交接自检失败",
            pass
                ? "合同夹具通过。\n\n标记：" + FixtureMarker
                    + "\n只使用临时 JSON、内存对象和现有 requirements；未写正式 manifest、未创建 prefab。\nV1/V2 未执行。"
                : "详见 Console 的 " + FixtureMarker + " 失败项。",
            "好");
    }

    /// <summary>
    /// 读取指定 manifest（项目内 Assets/ 路径或绝对路径），只解析 JSON，不执行整表正式门。
    /// 返回原文便于调用方做写入前的目标槽位并发比较。
    /// </summary>
    public static bool ReadManifest(
        string manifestPath,
        out M3AssetManifest parsedManifest,
        out string text,
        out string error)
    {
        parsedManifest = null;
        text = null;
        error = null;
        string absolute = AbsolutePathForAssetPath(manifestPath);
        if (string.IsNullOrEmpty(absolute))
        {
            error = "manifest 路径为空。";
            return false;
        }
        if (!File.Exists(absolute))
        {
            error = "文件不存在：" + absolute;
            return false;
        }
        try { text = File.ReadAllText(absolute, Encoding.UTF8); }
        catch (Exception ex)
        {
            error = "读取失败 " + ex.GetType().Name + ": " + ex.Message;
            return false;
        }
        return TryParseManifest(text, out parsedManifest, out error);
    }

    /// <summary>读取正式 manifest，但不把其它 82 行缺件当作当前槽位写入失败。</summary>
    public static bool ReadManifest(
        out M3AssetManifest parsedManifest,
        out string text,
        out string error)
    {
        return ReadManifest(ManifestPath, out parsedManifest, out text, out error);
    }

    /// <summary>
    /// 从同一个已导入 prefab 原子填写 sourcePath、guid 与 Resources key。
    /// 只改传入记录的这三个字段；解析失败时记录保持不变。不会创建、移动或复制资源。
    /// </summary>
    public static bool AssignPrefab(M3AssetRecord record, GameObject prefab, out string error)
    {
        error = null;
        if (record == null)
        {
            error = "记录为空，无法填写 prefab locator。";
            return false;
        }

        GameObject resolvedPrefab;
        string sourcePath;
        string guid;
        string resourceKey;
        if (!TryResolvePrefab(prefab, out resolvedPrefab, out sourcePath, out guid, out resourceKey, out error))
            return false;

        record.sourcePath = sourcePath;
        record.guid = guid;
        record.prefabOrTexture = resourceKey;
        return true;
    }

    /// <summary>按项目内 prefab 路径执行与拖入完全相同的 locator 核对。</summary>
    public static bool AssignPrefab(M3AssetRecord record, string prefabAssetPath, out string error)
    {
        error = null;
        if (record == null)
        {
            error = "记录为空，无法填写 prefab locator。";
            return false;
        }

        GameObject prefab;
        string sourcePath;
        string guid;
        string resourceKey;
        if (!TryResolvePrefabFromPath(prefabAssetPath, out prefab, out sourcePath, out guid, out resourceKey, out error))
            return false;

        record.sourcePath = sourcePath;
        record.guid = guid;
        record.prefabOrTexture = resourceKey;
        return true;
    }

    /// <summary>
    /// 逐槽复用 M3AssetManifest.Validate。只返回目标 assetId/role 与 manifest 头结构问题；
    /// 其它槽位的 NOT_DELIVERED、缺行、工位问题不会阻止本槽位接入。
    /// loader 用于合同夹具注入 Resources 结果；不会修改 baseManifest 或 candidate。
    /// </summary>
    public static M3AssetIssue[] ValidateSlot(
        M3AssetManifest baseManifest,
        M3AssetRecord candidate,
        Func<string, GameObject> loadPrefab)
    {
        return ValidateSlotCore(baseManifest, candidate, loadPrefab, false);
    }

    /// <summary>默认使用 Resources.Load 的逐槽合同检查。</summary>
    public static M3AssetIssue[] ValidateSlot(M3AssetManifest baseManifest, M3AssetRecord candidate)
    {
        return ValidateSlotCore(baseManifest, candidate, DefaultLoadPrefab, false);
    }

    /// <summary>
    /// 安全写回单个槽位。会重新读取磁盘最新文件，只阻止目标槽位被外部改写的冲突；
    /// 其它槽位在此期间更新时，基于最新内容保存并全部保留。
    /// expectedManifestText 是调用方此前 ReadManifest 得到的原文。
    /// allowReplaceExisting=false 时，已有不同交付的槽位拒绝覆盖；编辑器窗口在确认后传 true。
    /// 本方法不弹确认框、不创建 prefab、也不提供跨会话版本控制。
    /// </summary>
    public static bool WriteSlot(
        string manifestPath,
        string expectedManifestText,
        M3AssetRecord candidate,
        bool allowReplaceExisting,
        Func<string, GameObject> loadPrefab,
        bool verifyProjectLocator,
        out M3AssetManifest writtenManifest,
        out string writtenText,
        out M3AssetIssue[] issues,
        out string error)
    {
        writtenManifest = null;
        writtenText = null;
        issues = new M3AssetIssue[0];
        error = null;

        if (candidate == null)
        {
            error = "候选记录为空，未写入 manifest。";
            return false;
        }
        string assetId = candidate.assetId;
        if (string.IsNullOrWhiteSpace(assetId))
        {
            error = "候选记录缺少 assetId，未写入 manifest。";
            return false;
        }
        if (string.IsNullOrWhiteSpace(expectedManifestText))
        {
            error = "写入前必须提供 expectedManifestText（由 ReadManifest 取得），以检测目标槽位并发修改。";
            return false;
        }

        M3AssetManifest expectedManifest;
        string parseError;
        if (!TryParseManifest(expectedManifestText, out expectedManifest, out parseError))
        {
            error = "expectedManifestText 无法解析：" + parseError;
            return false;
        }

        M3AssetManifest latest;
        string latestText;
        string readError;
        if (!ReadManifest(manifestPath, out latest, out latestText, out readError))
        {
            error = "写入前读取最新 manifest 失败：" + readError;
            return false;
        }

        M3AssetRecord expectedRow = expectedManifest.Find(assetId);
        if (expectedRow == null)
        {
            error = "expectedManifestText 中没有目标槽位 " + assetId + "；工具不会静默插入新行。";
            return false;
        }
        int latestIndex = FindRecordIndex(latest, assetId);
        if (latestIndex < 0)
        {
            error = "磁盘最新 manifest 缺少 requirement 行 " + assetId + "；请修复 manifest 后重新读取。";
            return false;
        }
        M3AssetRecord latestRow = latest.assets[latestIndex];
        if (!RecordsEqual(expectedRow, latestRow))
        {
            error = "SLOT_CHANGED_EXTERNALLY：槽位 " + assetId
                + " 已被其他人修改。请重新 ReadManifest、核对最新记录后再写入；没有覆盖该槽位。";
            return false;
        }

        M3AssetRecord next = CloneRecord(candidate);
        issues = ValidateSlotCore(latest, next, loadPrefab, verifyProjectLocator);
        if (issues.Length > 0)
        {
            error = "SLOT_VALIDATION_FAILED：当前槽位仍有阻断项，未写入。\n" + FormatIssues(issues);
            return false;
        }

        if (IsDelivered(latestRow) && !RecordsEqual(latestRow, next) && !allowReplaceExisting)
        {
            error = "SLOT_REPLACE_NOT_ALLOWED：槽位 " + assetId
                + " 已有不同交付。确认替换后以 allowReplaceExisting=true 重试；没有覆盖现有交付。";
            return false;
        }

        string json = JsonUtility.ToJson(CloneManifestWithSlot(latest, latestIndex, next), true)
            + Environment.NewLine;
        string absolute = AbsolutePathForAssetPath(manifestPath);
        if (string.IsNullOrEmpty(absolute))
        {
            error = "manifest 路径无效：" + manifestPath;
            return false;
        }

        try
        {
            string current = File.ReadAllText(absolute, Encoding.UTF8);
            if (!string.Equals(current, latestText, StringComparison.Ordinal))
            {
                error = "MANIFEST_CHANGED_DURING_WRITE：读取后文件又被修改，已取消写入。请重新读取后重试。";
                return false;
            }
            WriteAllTextAtomic(absolute, json);
            string projectAssetPath = AssetPathForAbsolutePath(absolute);
            if (!string.IsNullOrEmpty(projectAssetPath))
                AssetDatabase.ImportAsset(projectAssetPath, ImportAssetOptions.ForceSynchronousImport);
        }
        catch (Exception ex)
        {
            error = "写入 manifest 失败 " + ex.GetType().Name + ": " + ex.Message + "。未创建任何 prefab 或美术资源。";
            return false;
        }

        M3AssetManifest reparsed;
        string reparseError;
        if (TryParseManifest(json, out reparsed, out reparseError))
            writtenManifest = reparsed;
        else
            writtenManifest = CloneManifestWithSlot(latest, latestIndex, next);
        if (writtenManifest == null)
        {
            error = "写入后无法重新解析 manifest：" + reparseError;
            return false;
        }
        writtenText = json;
        return true;
    }

    /// <summary>默认执行项目 locator 核对的单槽写入。</summary>
    public static bool WriteSlot(
        string manifestPath,
        string expectedManifestText,
        M3AssetRecord candidate,
        bool allowReplaceExisting,
        out M3AssetManifest writtenManifest,
        out string writtenText,
        out M3AssetIssue[] issues,
        out string error)
    {
        return WriteSlot(
            manifestPath,
            expectedManifestText,
            candidate,
            allowReplaceExisting,
            DefaultLoadPrefab,
            true,
            out writtenManifest,
            out writtenText,
            out issues,
            out error);
    }

    /// <summary>读取正式 manifest 后写回单槽；其它槽位记录保留。</summary>
    public static bool WriteSlot(
        M3AssetRecord candidate,
        bool allowReplaceExisting,
        out M3AssetManifest writtenManifest,
        out string writtenText,
        out M3AssetIssue[] issues,
        out string error)
    {
        M3AssetManifest current;
        string currentText;
        string readError;
        if (!ReadManifest(out current, out currentText, out readError))
        {
            writtenManifest = null;
            writtenText = null;
            issues = new M3AssetIssue[0];
            error = "写入前读取正式 manifest 失败：" + readError;
            return false;
        }
        return WriteSlot(
            ManifestPath,
            currentText,
            candidate,
            allowReplaceExisting,
            DefaultLoadPrefab,
            true,
            out writtenManifest,
            out writtenText,
            out issues,
            out error);
    }

    void OnEnable()
    {
        Undo.undoRedoPerformed -= OnUndoRedo;
        Undo.undoRedoPerformed += OnUndoRedo;
        if (manifest == null) LoadManifest(false);
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    void OnGUI()
    {
        titleContent = new GUIContent("M3 Asset Handoff");
        if (manifest == null)
        {
            EditorGUILayout.HelpBox("读取 manifest 失败。该窗口只修改元数据，不会创建资源。", MessageType.Error);
            if (!string.IsNullOrEmpty(manifestError)) EditorGUILayout.HelpBox(manifestError, MessageType.Error);
            if (GUILayout.Button("重新读取 " + ManifestPath)) LoadManifest(false);
            return;
        }

        DrawToolbar();
        DrawSlotPicker();
        if (draft == null)
        {
            EditorGUILayout.HelpBox("先选择一个 requirement 槽位。", MessageType.Info);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        M3Requirement requirement = CurrentRequirement;
        DrawRequirement(requirement);
        DrawPrefabPicker();
        DrawLocators();
        DrawMetadata(requirement);
        DrawValidation(requirement);
        EditorGUILayout.EndScrollView();
    }

    void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("重新读取", EditorStyles.toolbarButton, GUILayout.Width(72f)))
            LoadManifest(true);
        if (GUILayout.Button("校验整表文件", EditorStyles.toolbarButton, GUILayout.Width(96f)))
            ValidateManifestFileOnly();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Unity Undo 上次写入", EditorStyles.toolbarButton, GUILayout.Width(132f)))
            Undo.PerformUndo();
        EditorGUILayout.EndHorizontal();

        int delivered = CountDelivered(manifest);
        EditorGUILayout.HelpBox(
            ManifestPath + "\n已开始交付 " + delivered + "/" + M3AssetRequirements.All.Length
            + "；其余行仍为 NOT_DELIVERED。保存只替换当前槽位，整表缺件不会阻止其他槽位继续接入。",
            MessageType.None);

        if (!string.IsNullOrEmpty(status))
            EditorGUILayout.HelpBox(status, statusType);
    }

    void DrawSlotPicker()
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("筛选", GUILayout.Width(32f));
        string nextSearch = EditorGUILayout.TextField(search, GUILayout.MinWidth(150f));
        if (!string.Equals(nextSearch, search, StringComparison.Ordinal))
        {
            search = nextSearch ?? string.Empty;
            filtered = null;
        }

        string[] categories = new string[M3AssetRequirements.Categories.Length + 1];
        categories[0] = "全部分类";
        for (int i = 0; i < M3AssetRequirements.Categories.Length; i++)
            categories[i + 1] = M3AssetRequirements.Categories[i].ToString();
        int nextCategory = EditorGUILayout.Popup(categoryFilter, categories, GUILayout.Width(130f));
        if (nextCategory != categoryFilter)
        {
            categoryFilter = nextCategory;
            filtered = null;
        }
        EditorGUILayout.EndHorizontal();

        if (filtered == null) filtered = BuildFilteredRequirements(search, categoryFilter);
        if (filtered.Length == 0)
        {
            EditorGUILayout.HelpBox("筛选没有匹配槽位。", MessageType.Info);
            return;
        }

        var labels = new List<string>(filtered.Length + 1);
        labels.Add("— 选择 requirement 槽位 —");
        int popupIndex = 0;
        for (int i = 0; i < filtered.Length; i++)
        {
            M3Requirement row = filtered[i];
            labels.Add((IsDelivered(manifest, row.assetId) ? "已交付  " : "缺件    ")
                + row.assetId + "  |  " + row.roleOrState + "  [" + row.category + "]");
            if (string.Equals(row.assetId, CurrentAssetId, StringComparison.Ordinal)) popupIndex = i + 1;
        }

        int choice = EditorGUILayout.Popup("槽位", popupIndex, labels.ToArray());
        if (choice > 0 && choice - 1 < filtered.Length)
            SelectRequirement(filtered[choice - 1], false);
    }

    void DrawRequirement(M3Requirement requirement)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField(requirement.assetId + "  ·  " + requirement.roleOrState, EditorStyles.boldLabel);
        string needed = "pivot: " + (requirement.requiresPivot ? "必填" : "可选")
            + "；colliderNotes: " + (requirement.requiresColliderNotes ? "必填" : "可选")
            + "；handBonePath: " + (requirement.requiresHandBone ? "必填" : "可选");
        EditorGUILayout.LabelField("分类 " + requirement.category + "；" + needed);
        if (IsDelivered(manifest, requirement.assetId))
            EditorGUILayout.HelpBox("该槽位已有 locator。保存不同 prefab 时会要求确认；不会静默覆盖现有交付。", MessageType.Warning);
    }

    void DrawPrefabPicker()
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("1. 项目已导入 prefab", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        GameObject next = (GameObject)EditorGUILayout.ObjectField("Prefab", pickedPrefab, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck()) UsePrefab(next, true);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("使用 Project 当前选择", GUILayout.Width(170f)))
            UsePrefab(Selection.activeObject as GameObject, true);
        if (GUILayout.Button("清空 prefab", GUILayout.Width(100f)))
        {
            pickedPrefab = null;
            draft.sourcePath = string.Empty;
            draft.guid = string.Empty;
            draft.prefabOrTexture = string.Empty;
            dirty = true;
            previewIssues.Clear();
            SetStatus("已清空 locator；保存会被阻止，直到重新选择 Resources 下的 prefab。", MessageType.Warning);
        }
        EditorGUILayout.EndHorizontal();

        Rect dropRect = GUILayoutUtility.GetRect(0f, 42f, GUILayout.ExpandWidth(true));
        GUI.Box(dropRect, "把 Project 中的 .prefab 拖到这里");
        HandleDragAndDrop(dropRect);
    }
    void DrawLocators()
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("2. 自动 locator（只读）", EditorStyles.boldLabel);
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.TextField("sourcePath", draft.sourcePath);
        EditorGUILayout.TextField("guid", draft.guid);
        EditorGUILayout.TextField("Resources key", draft.prefabOrTexture);
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.HelpBox(
            "三项均从同一 prefab 生成。prefab 必须已在 Assets/.../Resources/... 下；工具不会移动、复制或生成资源。",
            MessageType.None);
    }

    void DrawMetadata(M3Requirement requirement)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("3. 该槽位的交接字段", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        draft.localPosition = EditorGUILayout.Vector3Field("localPosition", draft.localPosition);
        draft.localEulerAngles = EditorGUILayout.Vector3Field("localEulerAngles", draft.localEulerAngles);
        draft.localScale = EditorGUILayout.Vector3Field("localScale", draft.localScale);
        draft.pivot = EditorGUILayout.TextField("pivot" + (requirement.requiresPivot ? " *" : " (可选)"), draft.pivot);
        EditorGUILayout.LabelField("colliderNotes" + (requirement.requiresColliderNotes ? " *" : " (可选)"));
        draft.colliderNotes = EditorGUILayout.TextArea(draft.colliderNotes ?? string.Empty, GUILayout.MinHeight(45f));
        draft.handBonePath = EditorGUILayout.TextField(
            "handBonePath" + (requirement.requiresHandBone ? " *" : " (可选)"), draft.handBonePath);
        if (EditorGUI.EndChangeCheck())
        {
            dirty = true;
            previewIssues.Clear();
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("校验当前槽位"))
        {
            previewIssues = ValidateDraft(manifest, draft);
            RefreshValidationStatus();
        }
        if (GUILayout.Button("写回 manifest")) SaveDraft();
        if (GUILayout.Button("撤销本地未保存修改")) LoadDraft(CurrentRequirement);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("复制交接片段 JSON")) CopyFragment();
        if (GUILayout.Button("导出交接片段...")) ExportFragment();
        if (GUILayout.Button("批量合并片段目录...")) BatchMergeFragments();
        EditorGUILayout.EndHorizontal();
    }

    void DrawValidation(M3Requirement requirement)
    {
        if (previewIssues == null || previewIssues.Count == 0) return;
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("当前槽位阻断项", EditorStyles.boldLabel);
        foreach (SlotIssue issue in previewIssues)
        {
            EditorGUILayout.HelpBox(issue.code + "\n" + issue.message + "\n处理：" + issue.action, MessageType.Error);
        }
    }

    M3Requirement CurrentRequirement
    {
        get
        {
            if (selectedRequirement < 0 || selectedRequirement >= M3AssetRequirements.All.Length) return default(M3Requirement);
            return M3AssetRequirements.All[selectedRequirement];
        }
    }

    string CurrentAssetId
    {
        get
        {
            if (selectedRequirement < 0 || selectedRequirement >= M3AssetRequirements.All.Length) return null;
            return M3AssetRequirements.All[selectedRequirement].assetId;
        }
    }

    void SelectRequirement(M3Requirement requirement, bool force)
    {
        if (!force && dirty && !EditorUtility.DisplayDialog(
            "放弃未保存字段？", "切换槽位会丢弃当前表单中尚未写回 manifest 的字段。", "继续切换", "取消"))
            return;

        int index = FindRequirementIndex(requirement.assetId);
        if (index < 0) return;
        selectedRequirement = index;
        LoadDraft(requirement);
    }

    void LoadManifest(bool askBeforeDiscard)
    {
        if (askBeforeDiscard && dirty && !EditorUtility.DisplayDialog(
            "放弃未保存字段？", "重新读取 manifest 会丢弃当前表单中尚未写回的字段。", "重新读取", "取消"))
            return;

        M3AssetManifest next;
        string text;
        string error;
        if (!TryReadManifest(out next, out text, out error))
        {
            manifest = null;
            loadedText = null;
            manifestError = error;
            SetStatus("manifest 读取失败：" + error, MessageType.Error);
            return;
        }

        string keepId = CurrentAssetId;
        manifest = next;
        loadedText = text;
        lastWrittenDiskText = text;
        undoDiskTextIsValid = false;
        Undo.ClearUndo(this);
        manifestError = null;
        filtered = null;
        dirty = false;
        int keepIndex = FindRequirementIndex(keepId);
        if (keepIndex < 0) keepIndex = FirstRequirementIndex();
        selectedRequirement = keepIndex;
        LoadDraft(M3AssetRequirements.All[keepIndex]);
        SetStatus("已读取 " + CountDelivered(manifest) + "/" + M3AssetRequirements.All.Length
            + " 个已开始交付行；其它行缺件不会阻塞当前槽位保存。", MessageType.Info);
    }

    void LoadDraft(M3Requirement requirement)
    {
        M3AssetRecord existing = manifest.Find(requirement.assetId);
        draft = existing == null ? NewRecord(requirement) : CloneRecord(existing);
        if (!string.Equals(draft.assetId, requirement.assetId, StringComparison.Ordinal))
            draft.assetId = requirement.assetId;
        if (!string.Equals(draft.roleOrState, requirement.roleOrState, StringComparison.Ordinal))
            draft.roleOrState = requirement.roleOrState;
        pickedPrefab = null;
        dirty = false;
        previewIssues.Clear();

        if (IsDelivered(draft))
        {
            GameObject prefab;
            string sourcePath;
            string guid;
            string resourceKey;
            string error;
            if (TryResolvePrefabFromPath(draft.sourcePath, out prefab, out sourcePath, out guid, out resourceKey, out error))
                pickedPrefab = prefab;
            else
                SetStatus("已有 locator 无法解析：" + error + "。请重新选择同一 prefab；保存会被阻止。", MessageType.Warning);
        }
    }

    void UsePrefab(GameObject candidate, bool confirmReplacement)
    {
        if (candidate == null) return;
        GameObject prefab;
        string sourcePath;
        string guid;
        string resourceKey;
        string error;
        if (!TryResolvePrefab(candidate, out prefab, out sourcePath, out guid, out resourceKey, out error))
        {
            pickedPrefab = candidate;
            previewIssues = new List<SlotIssue> { new SlotIssue("HANDOFF_PREFAB_INVALID", error, ActionFor("HANDOFF_PREFAB_INVALID")) };
            SetStatus(error, MessageType.Error);
            return;
        }

        if (confirmReplacement && IsDelivered(draft) && !string.Equals(draft.guid, guid, StringComparison.Ordinal))
        {
            if (!EditorUtility.DisplayDialog(
                "更换该槽位 prefab？",
                "当前槽位已记录另一个 prefab。\n\n" + draft.sourcePath + "\n→\n" + sourcePath
                + "\n\n只在确认这是正式替换时继续；写回 manifest 前不会再静默替换。",
                "替换表单", "取消"))
                return;
        }

        pickedPrefab = prefab;
        draft.sourcePath = sourcePath;
        draft.guid = guid;
        draft.prefabOrTexture = resourceKey;
        dirty = true;
        previewIssues.Clear();
        SetStatus("已从同一 prefab 自动填写 sourcePath / guid / Resources key：" + sourcePath, MessageType.Info);
    }

    void HandleDragAndDrop(Rect rect)
    {
        Event evt = Event.current;
        if (!rect.Contains(evt.mousePosition)) return;
        if (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform) return;

        GameObject candidate = FirstProjectPrefab(DragAndDrop.objectReferences);
        if (candidate == null)
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
        }
        else
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                UsePrefab(candidate, true);
            }
        }
        evt.Use();
    }

    void SaveDraft()
    {
        M3Requirement requirement = CurrentRequirement;
        if (string.IsNullOrEmpty(requirement.assetId))
        {
            SetStatus("没有选中槽位。", MessageType.Error);
            return;
        }

        GameObject prefab;
        string sourcePath;
        string guid;
        string resourceKey;
        string prefabError;
        if (!TryResolvePrefab(pickedPrefab, out prefab, out sourcePath, out guid, out resourceKey, out prefabError))
        {
            previewIssues = new List<SlotIssue>
            {
                new SlotIssue("HANDOFF_PREFAB_INVALID", prefabError, ActionFor("HANDOFF_PREFAB_INVALID"))
            };
            SetStatus(prefabError, MessageType.Error);
            return;
        }

        draft.assetId = requirement.assetId;
        draft.roleOrState = requirement.roleOrState;
        draft.sourcePath = sourcePath;
        draft.guid = guid;
        draft.prefabOrTexture = resourceKey;

        M3AssetManifest latest;
        string latestText;
        string readError;
        if (!TryReadManifest(out latest, out latestText, out readError))
        {
            SetStatus("写回前读取 manifest 失败：" + readError, MessageType.Error);
            return;
        }

        if (!string.Equals(latestText, loadedText, StringComparison.Ordinal))
        {
            M3AssetRecord loadedRow = manifest == null ? null : manifest.Find(draft.assetId);
            M3AssetRecord latestRow = latest.Find(draft.assetId);
            if (!RecordsEqual(loadedRow, latestRow))
            {
                SetStatus("同一槽位已被外部修改。为避免覆盖他人工作，请点“重新读取”，核对后再保存。", MessageType.Error);
                return;
            }
            SetStatus("检测到其他槽位已在磁盘更新；保存会基于最新 manifest，只替换当前槽位并保留其他记录。", MessageType.Warning);
        }

        M3AssetRecord existing = latest.Find(draft.assetId);
        if (existing == null)
        {
            SetStatus("manifest 缺少 requirement 行 " + draft.assetId + "。请先重新读取或修复 manifest；工具不会静默插入行。", MessageType.Error);
            return;
        }

        bool replacing = IsDelivered(existing) && !RecordsEqual(existing, draft);
        if (replacing && !EditorUtility.DisplayDialog(
            "确认替换该槽位记录？",
            "槽位 " + draft.assetId + " 已有交付。\n\n原记录：\n" + existing.sourcePath
            + "\n\n将写为：\n" + draft.sourcePath
            + "\n\n这会替换该槽位的 manifest 记录，但不会创建、移动或删除任何美术资源。",
            "确认写回", "取消"))
            return;

        int undoGroup = BeginSessionUndo(latestText);
        M3AssetManifest writtenManifest;
        string writtenJson;
        M3AssetIssue[] apiIssues;
        string writeError;
        bool written = WriteSlot(
            ManifestPath,
            loadedText,
            draft,
            true,
            DefaultLoadPrefab,
            true,
            out writtenManifest,
            out writtenJson,
            out apiIssues,
            out writeError);
        if (!written)
        {
            AbortSessionUndo(undoGroup);
            previewIssues = ToSlotIssues(apiIssues);
            if (previewIssues.Count == 0 && !string.IsNullOrEmpty(writeError))
                previewIssues.Add(new SlotIssue("HANDOFF_WRITE_FAILED", writeError, "按提示重新读取或修正字段；没有写入。"));
            SetStatus(writeError, MessageType.Error);
            return;
        }

        CompleteSessionUndo(undoGroup, writtenJson);
        manifest = writtenManifest;
        loadedText = writtenJson;
        filtered = null;
        M3AssetRecord writtenRow = manifest.Find(draft.assetId);
        draft = writtenRow == null ? null : CloneRecord(writtenRow);
        dirty = false;
        previewIssues.Clear();
        SetStatus("已写回 " + draft.assetId + "。其他 " + (M3AssetRequirements.All.Length - 1)
            + " 行保留磁盘最新记录；整表仍按正式缺件门判定。", MessageType.Info);
    }

    static List<SlotIssue> ToSlotIssues(M3AssetIssue[] issues)
    {
        var result = new List<SlotIssue>();
        if (issues == null) return result;
        foreach (M3AssetIssue issue in issues)
            if (issue != null) result.Add(new SlotIssue(issue.code, issue.message, ActionFor(issue.code)));
        return result;
    }
    void ExportFragment()
    {
        List<SlotIssue> issues = ValidateDraft(manifest, draft);
        previewIssues = issues;
        if (issues.Count > 0)
        {
            RefreshValidationStatus();
            return;
        }

        string defaultName = SafeFileName(draft.assetId) + ".handoff.json";
        string path = EditorUtility.SaveFilePanel("导出 M3 槽位交接片段", string.Empty, defaultName, "json");
        if (string.IsNullOrEmpty(path)) return;
        string json = JsonUtility.ToJson(CreateFragment(draft), true) + Environment.NewLine;
        File.WriteAllText(path, json, new UTF8Encoding(false));
        Debug.Log("M3_D1_HANDOFF_EXPORTED " + draft.assetId + " -> " + path);
        SetStatus("已导出单个槽位片段。片段是可合并的传输格式；正式真源仍是 " + ManifestPath + "。", MessageType.Info);
    }

    void CopyFragment()
    {
        List<SlotIssue> issues = ValidateDraft(manifest, draft);
        previewIssues = issues;
        if (issues.Count > 0)
        {
            RefreshValidationStatus();
            return;
        }
        EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(CreateFragment(draft), true);
        SetStatus("交接片段已复制到剪贴板。", MessageType.Info);
    }

    void BatchMergeFragments()
    {
        if (dirty && !EditorUtility.DisplayDialog(
            "批量合并会重新读取 manifest",
            "当前表单有未写回修改；批量合并会丢弃这些未保存字段并基于磁盘最新 manifest 合并。",
            "继续并重新读取", "取消"))
            return;

        M3AssetManifest latest;
        string latestText;
        string readError;
        if (!TryReadManifest(out latest, out latestText, out readError))
        {
            SetStatus("批量合并前读取 manifest 失败：" + readError, MessageType.Error);
            return;
        }

        string[] files = OpenHandoffFiles();
        if (files == null || files.Length == 0) return;

        var fragments = new List<M3AssetRecord>();
        var rejected = new List<string>();
        foreach (string file in files)
        {
            string text;
            string error;
            try { text = File.ReadAllText(file, Encoding.UTF8); }
            catch (Exception ex) { rejected.Add(Path.GetFileName(file) + ": " + ex.Message); continue; }
            M3AssetRecord fragment;
            if (!TryParseFragment(text, out fragment, out error))
            {
                rejected.Add(Path.GetFileName(file) + ": " + error);
                continue;
            }
            fragments.Add(fragment);
        }

        int conflictCount = 0;
        foreach (M3AssetRecord fragment in fragments)
        {
            M3AssetRecord target = latest.Find(fragment.assetId);
            if (target != null && IsDelivered(target) && !RecordsEqual(target, fragment)) conflictCount++;
        }

        bool overwrite = false;
        if (conflictCount > 0)
        {
            int choice = EditorUtility.DisplayDialogComplex(
                "批量合并发现冲突",
                "有 " + conflictCount + " 个槽位已有不同交付。默认跳过冲突，绝不隐式 last-write-wins。",
                "跳过冲突并合并", "取消全部", "覆盖冲突槽位");
            if (choice == 1) return;
            overwrite = choice == 2;
        }

        M3AssetManifest candidate = CloneManifest(latest);
        int merged = 0;
        int unchanged = 0;
        int conflicts = 0;
        var problems = new List<string>(rejected);
        foreach (M3AssetRecord fragment in fragments)
        {
            List<SlotIssue> issues = ValidateDraft(candidate, fragment);
            if (issues.Count > 0)
            {
                problems.Add(fragment.assetId + ": " + issues[0].code + " " + issues[0].message);
                continue;
            }

            string code;
            string message;
            bool applied = TryMergeRecord(candidate, fragment, overwrite, out code, out message);
            if (applied)
            {
                merged++;
                continue;
            }
            if (string.Equals(code, "UNCHANGED", StringComparison.Ordinal)) unchanged++;
            else if (string.Equals(code, "CONFLICT", StringComparison.Ordinal)) conflicts++;
            else problems.Add((fragment.assetId ?? "<unknown>") + ": " + code + " " + message);
        }

        if (merged == 0)
        {
            SetStatus("没有槽位被合并。未变 " + unchanged + "，冲突 " + conflicts + "，问题 " + problems.Count
                + (problems.Count == 0 ? "。" : "：\n" + string.Join("\n", problems.ToArray())), MessageType.Error);
            return;
        }

        string mergeWriteError;
        if (!WriteManifest(candidate, latestText, out mergeWriteError))
        {
            SetStatus(mergeWriteError, MessageType.Error);
            return;
        }
        selectedRequirement = FindRequirementIndex(draft == null ? null : draft.assetId);
        if (selectedRequirement < 0) selectedRequirement = FirstRequirementIndex();
        LoadDraft(M3AssetRequirements.All[selectedRequirement]);
        string summary = "批量合并 " + merged + " 个槽位；未变 " + unchanged + "，冲突 " + conflicts + "，问题 " + problems.Count + "。其他记录保留。";
        if (problems.Count > 0) summary += "\n" + string.Join("\n", problems.ToArray());
        SetStatus(summary, problems.Count == 0 ? MessageType.Info : MessageType.Warning);
        Debug.Log("M3_D1_HANDOFF_MERGED " + merged + " files=" + files.Length + " problems=" + problems.Count);
    }

    void ValidateManifestFileOnly()
    {
        M3AssetManifest latest;
        string text;
        string error;
        if (!TryReadManifest(out latest, out text, out error))
        {
            SetStatus("manifest 无法解析：" + error, MessageType.Error);
            return;
        }

        M3AssetIssue[] issues = latest.Validate(DefaultLoadPrefab);
        int notDelivered = 0;
        int other = 0;
        foreach (M3AssetIssue issue in issues)
        {
            if (issue != null && string.Equals(issue.code, M3AssetManifest.NotDeliveredCode, StringComparison.Ordinal)) notDelivered++;
            else other++;
        }
        if (other == 0)
            SetStatus("整表结构校验通过，但有 " + notDelivered + " 行 NOT_DELIVERED；正式门仍 BLOCKED，这不是 V1/V2 通过。", MessageType.Info);
        else
            SetStatus("整表有 " + notDelivered + " 行 NOT_DELIVERED，" + other + " 个结构/字段问题。请用 M3-D1 Run Gate Checks 查看完整明细。", MessageType.Error);
    }

    List<SlotIssue> ValidateDraft(M3AssetManifest baseManifest, M3AssetRecord record)
    {
        M3AssetIssue[] shared = ValidateSlotCore(baseManifest, record, DefaultLoadPrefab, true);
        var issues = new List<SlotIssue>(shared.Length);
        foreach (M3AssetIssue issue in shared)
            issues.Add(new SlotIssue(issue.code, issue.message, ActionFor(issue.code)));
        return issues;
    }

    static M3AssetIssue[] ValidateSlotCore(
        M3AssetManifest baseManifest,
        M3AssetRecord candidate,
        Func<string, GameObject> loadPrefab,
        bool verifyProjectLocator)
    {
        var issues = new List<M3AssetIssue>();
        if (baseManifest == null)
        {
            AddIssueOnce(issues, null, "HANDOFF_MANIFEST_MISSING", "manifest 为空；请先 ReadManifest。");
            return issues.ToArray();
        }
        if (candidate == null)
        {
            AddIssueOnce(issues, null, "HANDOFF_CANDIDATE_NULL", "候选记录为空；请选择一个 requirement 槽位。");
            return issues.ToArray();
        }

        M3Requirement requirement;
        if (!FindRequirement(candidate.assetId, out requirement))
        {
            AddIssueOnce(issues, candidate.assetId, "HANDOFF_ASSET_UNKNOWN",
                "assetId 不在 M3AssetRequirements.All 中；只能交接 requirements 表中的槽位。");
            return issues.ToArray();
        }
        if (!string.Equals(candidate.roleOrState, requirement.roleOrState, StringComparison.Ordinal))
        {
            AddIssueOnce(issues, candidate.assetId, "HANDOFF_ROLE_MISMATCH",
                "roleOrState 必须为 \"" + requirement.roleOrState + "\"；请重新选择槽位，不要手工改绑定。");
        }

        int index = FindRecordIndex(baseManifest, candidate.assetId);
        if (index < 0)
        {
            AddIssueOnce(issues, candidate.assetId, "HANDOFF_ROW_MISSING",
                "manifest 缺少该 requirement 行；请重新读取或修复 manifest。工具不会静默插入新行。");
            return issues.ToArray();
        }

        if (verifyProjectLocator)
        {
            foreach (SlotIssue editorIssue in ValidateEditorRecord(candidate, requirement))
                AddIssueOnce(issues, candidate.assetId, editorIssue.code, editorIssue.message);
        }

        M3AssetIssue[] raw;
        try
        {
            M3AssetManifest candidateManifest = CloneManifestWithSlot(baseManifest, index, candidate);
            raw = candidateManifest.Validate(loadPrefab ?? DefaultLoadPrefab);
        }
        catch (Exception ex)
        {
            AddIssueOnce(issues, candidate.assetId, "HANDOFF_VALIDATE_THREW",
                "共享合同校验抛出 " + ex.GetType().Name + ": " + ex.Message + "；请先修复 manifest JSON/结构。");
            return issues.ToArray();
        }

        foreach (M3AssetIssue rawIssue in raw)
        {
            if (rawIssue == null || !IsRelevantIssue(rawIssue, candidate)) continue;
            AddIssueOnce(issues, rawIssue.assetId, rawIssue.code, rawIssue.message);
        }
        return issues.ToArray();
    }

    static M3AssetManifest CloneManifestWithSlot(M3AssetManifest source, int index, M3AssetRecord record)
    {
        M3AssetManifest copy = CloneManifest(source);
        if (copy == null || copy.assets == null || index < 0 || index >= copy.assets.Length)
            return copy;
        copy.assets[index] = CloneRecord(record);
        return copy;
    }

    static string FormatIssues(M3AssetIssue[] issues)
    {
        if (issues == null || issues.Length == 0) return "(none)";
        var text = new StringBuilder();
        for (int i = 0; i < issues.Length; i++)
        {
            if (i > 0) text.Append('\n');
            text.Append(issues[i] == null ? "UNKNOWN" : issues[i].ToString());
        }
        return text.ToString();
    }

    static void AddIssueOnce(List<M3AssetIssue> issues, string assetId, string code, string message)
    {
        foreach (M3AssetIssue existing in issues)
            if (string.Equals(existing.code, code, StringComparison.Ordinal)
                && string.Equals(existing.message, message, StringComparison.Ordinal)) return;
        issues.Add(new M3AssetIssue(assetId, code, message));
    }

    static IEnumerable<SlotIssue> ValidateEditorRecord(M3AssetRecord record, M3Requirement requirement)
    {
        var issues = new List<SlotIssue>();
        if (!IsDelivered(record)) return issues;

        if (requirement.category == M3RequirementCategory.Player && IsUnverifiedSample(record))
            issues.Add(new SlotIssue("HANDOFF_UNVERIFIED_SAMPLE", "当前是已知未认证 BiscuitCat 样例，不能登记为正式 player。", "由 T1 提供正式骨骼、手骨和 pose 交件；不要改名或换路径冒充。"));

        GameObject prefab;
        string sourcePath;
        string guid;
        string resourceKey;
        string error;
        if (!TryResolvePrefabFromPath(record.sourcePath, out prefab, out sourcePath, out guid, out resourceKey, out error))
        {
            issues.Add(new SlotIssue("HANDOFF_PREFAB_INVALID", error, ActionFor("HANDOFF_PREFAB_INVALID")));
            return issues;
        }

        if (!string.Equals(record.guid, guid, StringComparison.Ordinal))
            issues.Add(new SlotIssue("HANDOFF_GUID_PATH_MISMATCH", "manifest guid 与 sourcePath 当前 GUID 不一致。", "重新选择同一 prefab，让工具从资产数据库重新填写。"));
        if (!string.Equals(record.prefabOrTexture, resourceKey, StringComparison.Ordinal))
            issues.Add(new SlotIssue("HANDOFF_RESOURCE_KEY_MISMATCH", "Resources key 不能从该 prefab 的同源路径得到。", "重新选择同一 prefab；若路径刚调整，等待导入完成后重选。"));
        return issues;
    }

    static bool IsRelevantIssue(M3AssetIssue issue, M3AssetRecord record)
    {
        if (issue == null || record == null) return false;
        if (string.IsNullOrEmpty(issue.assetId))
        {
            return string.Equals(issue.code, "VERSION_INVALID", StringComparison.Ordinal)
                || string.Equals(issue.code, "UNITS_INVALID", StringComparison.Ordinal)
                || string.Equals(issue.code, "UP_AXIS_INVALID", StringComparison.Ordinal)
                || string.Equals(issue.code, "ASSETS_ARRAY_MISSING", StringComparison.Ordinal);
        }
        return string.Equals(issue.assetId, record.assetId, StringComparison.Ordinal)
            || string.Equals(issue.assetId, record.roleOrState, StringComparison.Ordinal);
    }

    static void AddUnique(List<SlotIssue> issues, SlotIssue issue)
    {
        foreach (SlotIssue existing in issues)
            if (string.Equals(existing.code, issue.code, StringComparison.Ordinal)
                && string.Equals(existing.message, issue.message, StringComparison.Ordinal)) return;
        issues.Add(issue);
    }
    static string ActionFor(string code)
    {
        switch (code)
        {
            case "NOT_DELIVERED": return "从 Project 选择该槽位的正式 prefab，自动填三项 locator，再补齐适用字段。";
            case "SOURCE_PATH_MISSING":
            case "SOURCE_PATH_INVALID":
            case "GUID_MISSING":
            case "GUID_INVALID":
            case "PREFAB_OR_TEXTURE_PATH_MISSING":
            case "PREFAB_OR_TEXTURE_PATH_INVALID":
            case "HANDOFF_PREFAB_INVALID":
            case "HANDOFF_GUID_PATH_MISMATCH":
            case "HANDOFF_RESOURCE_KEY_MISMATCH":
                return "重新选择 Project 中同一个已导入 prefab；prefab 必须在 Assets/.../Resources/ 下。工具不会自动搬移或复制。";
            case "PREFAB_LOAD_FAILED":
            case "PREFAB_LOAD_THREW":
                return "检查 Unity Console/Import 错误并 Refresh；确认 Resources key 指向同一个 prefab。";
            case "PIVOT_REQUIRED": return "写明模型原点/轴心约定（米、Y up），例如根在脚底中心、朝向 +Z。";
            case "COLLIDER_NOTES_REQUIRED": return "写明实体/选中/碰撞如何拆分，或为什么不需要碰撞。";
            case "HAND_BONE_PATH_REQUIRED": return "填写 motion root 下的手骨路径；这不会替代 T1 的 pose/动画验收。";
            case "LOCAL_SCALE_NOT_POSITIVE": return "三个 scale 分量都必须大于 0。";
            case "TRANSFORM_NON_FINITE": return "把 NaN/Infinity 改为有限数值。";
            case "HANDOFF_UNVERIFIED_SAMPLE": return "换成 T1 正式交件；样例不能作为 V1/V2 或正式 player 记录。";
            case "HANDOFF_ASSET_UNKNOWN": return "从窗口的 requirement 列表重新选择槽位，不要手工改 assetId。";
            case "HANDOFF_ROLE_MISMATCH": return "重新选择槽位，让 roleOrState 从 M3AssetRequirements 自动带入。";
            case "HANDOFF_ROW_MISSING": return "重新读取 manifest；若确实缺行，先由 manifest 负责人修复，工具不会静默插入。";
            case "HANDOFF_MANIFEST_MISSING": return "先点“重新读取”，确认 manifest 可解析。";
            case "HANDOFF_CANDIDATE_NULL": return "先在窗口选择一个 requirement 槽位。";
            default: return "按检查码修正该槽位字段；其他槽位缺件不会阻塞本次接入。";
        }
    }

    void RefreshValidationStatus()
    {
        if (previewIssues.Count == 0)
            SetStatus("当前槽位通过逐槽合同校验。整表仍按剩余缺件判定；本次不宣称正式资产或 V1/V2 通过。", MessageType.Info);
        else
            SetStatus("当前槽位有 " + previewIssues.Count + " 个阻断项；已在下方列出可操作处理。", MessageType.Error);
    }

    void SetStatus(string message, MessageType type)
    {
        status = message;
        statusType = type;
        Repaint();
    }

    int BeginSessionUndo(string previousDiskText)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(SessionUndoName);
        undoDiskText = previousDiskText;
        undoDiskTextIsValid = true;
        Undo.RegisterCompleteObjectUndo(this, SessionUndoName);
        return group;
    }

    void CompleteSessionUndo(int group, string currentDiskText)
    {
        undoDiskText = currentDiskText;
        lastWrittenDiskText = currentDiskText;
        undoDiskTextIsValid = true;
        EditorUtility.SetDirty(this);
        Undo.CollapseUndoOperations(group);
    }

    void AbortSessionUndo(int group)
    {
        undoDiskTextIsValid = false;
        Undo.CollapseUndoOperations(group);
    }

    bool WriteManifest(M3AssetManifest candidate, string previousDiskText, out string error)
    {
        error = null;
        string json = JsonUtility.ToJson(candidate, true) + Environment.NewLine;
        string absolute = ManifestAbsolutePath;
        try
        {
            string current = File.ReadAllText(absolute, Encoding.UTF8);
            if (!string.Equals(current, previousDiskText, StringComparison.Ordinal))
            {
                error = "MANIFEST_CHANGED_BEFORE_MERGE：读取片段后 manifest 又被修改，已取消批量写入。请重新读取最新 manifest 后再合并；没有写入。";
                return false;
            }
        }
        catch (Exception ex)
        {
            error = "批量合并前核对 manifest 失败 " + ex.GetType().Name + ": " + ex.Message + "；没有写入。";
            return false;
        }

        int group = BeginSessionUndo(previousDiskText);
        try
        {
            WriteAllTextAtomic(absolute, json);
            AssetDatabase.ImportAsset(ManifestPath, ImportAssetOptions.ForceSynchronousImport);
            CompleteSessionUndo(group, json);
        }
        catch (Exception ex)
        {
            AbortSessionUndo(group);
            error = "批量合并写入失败 " + ex.GetType().Name + ": " + ex.Message + "。请重新读取 manifest，确认是否已有部分写入后再重试。";
            return false;
        }

        manifest = candidate;
        loadedText = json;
        filtered = null;
        previewIssues.Clear();
        return true;
    }

    void OnUndoRedo()
    {
        if (suppressUndoBridge || !undoDiskTextIsValid || string.IsNullOrEmpty(undoDiskText)) return;
        string absolute = ManifestAbsolutePath;
        if (!File.Exists(absolute)) return;

        try
        {
            string disk = File.ReadAllText(absolute, Encoding.UTF8);
            if (string.Equals(disk, undoDiskText, StringComparison.Ordinal)) return;
            if (dirty)
            {
                SetStatus("当前表单有未保存修改，未把 Unity Undo 写回磁盘。先写回或撤销表单修改。", MessageType.Warning);
                return;
            }

            suppressUndoBridge = true;
            string restoreError;
            if (!TryRestoreManifestSnapshot(absolute, lastWrittenDiskText, undoDiskText, out restoreError))
            {
                undoDiskTextIsValid = false;
                SetStatus(restoreError + " 请重新读取 manifest 后继续。", MessageType.Error);
                return;
            }
            lastWrittenDiskText = undoDiskText;
            AssetDatabase.ImportAsset(ManifestPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.SaveAssets();
            M3AssetManifest restored;
            string error;
            if (TryParseManifest(undoDiskText, out restored, out error))
            {
                manifest = restored;
                loadedText = undoDiskText;
                filtered = null;
                int index = FindRequirementIndex(CurrentAssetId);
                if (index < 0) index = FirstRequirementIndex();
                selectedRequirement = index;
                LoadDraft(M3AssetRequirements.All[index]);
                SetStatus("Unity Undo/Redo 已把 manifest 恢复到对应保存快照（当前窗口会话）。", MessageType.Info);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("M3_D1_HANDOFF_UNDO_FAILED " + ex);
            SetStatus("Unity Undo 写回失败：" + ex.Message, MessageType.Error);
        }
        finally
        {
            suppressUndoBridge = false;
        }
    }

    // Shared by the Unity Undo bridge and its file-level conflict regression.
    internal static bool TryRestoreManifestSnapshot(string path, string expectedDiskText, string snapshot, out string error)
    {
        error = null;
        try
        {
            if (string.IsNullOrEmpty(expectedDiskText)
                || !string.Equals(File.ReadAllText(path, Encoding.UTF8), expectedDiskText, StringComparison.Ordinal))
            {
                error = "MANIFEST_CHANGED_BEFORE_UNDO：manifest 已被外部修改，撤销未写回磁盘。";
                return false;
            }
            M3AssetManifest ignored;
            if (!TryParseManifest(snapshot, out ignored, out error)) return false;
            WriteAllTextAtomic(path, snapshot);
            return true;
        }
        catch (Exception ex)
        {
            error = "撤销 manifest 失败：" + ex.Message;
            return false;
        }
    }

    static bool TryReadManifest(out M3AssetManifest parsed, out string text, out string error)
    {
        return ReadManifest(ManifestPath, out parsed, out text, out error);
    }

    static bool TryParseManifest(string text, out M3AssetManifest parsed, out string error)
    {
        parsed = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "manifest 为空。";
            return false;
        }
        try { parsed = JsonUtility.FromJson<M3AssetManifest>(text); }
        catch (Exception ex)
        {
            error = "JSON 无效 " + ex.GetType().Name + ": " + ex.Message;
            return false;
        }
        if (parsed == null || parsed.assets == null)
        {
            error = "JSON 根缺少 assets 数组。";
            parsed = null;
            return false;
        }
        return true;
    }

    static bool TryResolvePrefabFromPath(string sourcePath, out GameObject prefab, out string resolvedPath,
        out string guid, out string resourceKey, out string error)
    {
        prefab = null;
        resolvedPath = null;
        guid = null;
        resourceKey = null;
        error = null;
        if (string.IsNullOrWhiteSpace(sourcePath) || !sourcePath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            error = "sourcePath 为空或不是 .prefab。";
            return false;
        }
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (asset == null)
        {
            error = "sourcePath 找不到已导入 GameObject prefab：" + sourcePath;
            return false;
        }
        return TryResolvePrefab(asset, out prefab, out resolvedPath, out guid, out resourceKey, out error);
    }

    static bool TryResolvePrefab(GameObject candidate, out GameObject prefab, out string sourcePath,
        out string guid, out string resourceKey, out string error)
    {
        prefab = null;
        sourcePath = null;
        guid = null;
        resourceKey = null;
        error = null;
        if (candidate == null)
        {
            error = "未选择 prefab。";
            return false;
        }

        sourcePath = AssetDatabase.GetAssetPath(candidate);
        if (string.IsNullOrEmpty(sourcePath))
        {
            error = "所选对象不是 Project 中已导入的资产；请拖入 .prefab 文件。";
            return false;
        }
        if (!sourcePath.StartsWith("Assets/", StringComparison.Ordinal)
            || !sourcePath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            error = "只接受 Assets/ 下导入的 .prefab：" + sourcePath;
            return false;
        }

        PrefabAssetType type = PrefabUtility.GetPrefabAssetType(candidate);
        if (type == PrefabAssetType.NotAPrefab || type == PrefabAssetType.MissingAsset)
        {
            error = "所选资产不是有效 prefab：" + sourcePath;
            return false;
        }

        GameObject loadedPath = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (loadedPath == null)
        {
            error = "AssetDatabase 无法加载该 prefab：" + sourcePath;
            return false;
        }

        guid = AssetDatabase.AssetPathToGUID(sourcePath);
        if (string.IsNullOrEmpty(guid) || guid.Length != 32 || guid != guid.ToLowerInvariant())
        {
            error = "AssetDatabase 没有返回 32 位小写 GUID：" + sourcePath;
            return false;
        }

        if (!TryDeriveResourceKey(sourcePath, out resourceKey, out error)) return false;
        GameObject byResources = Resources.Load<GameObject>(resourceKey);
        if (byResources == null)
        {
            error = "Resources.Load<GameObject>(\"" + resourceKey + "\") 返回 null；检查导入错误并 Refresh。";
            return false;
        }
        string loadedResourcePath = AssetDatabase.GetAssetPath(byResources);
        if (!string.Equals(loadedResourcePath, sourcePath, StringComparison.Ordinal))
        {
            error = "Resources key 指向了另一个资产：" + loadedResourcePath + "，不是 " + sourcePath;
            return false;
        }

        prefab = candidate;
        return true;
    }
    static bool TryDeriveResourceKey(string sourcePath, out string resourceKey, out string error)
    {
        resourceKey = null;
        error = null;
        if (string.IsNullOrWhiteSpace(sourcePath) || !sourcePath.StartsWith("Assets/", StringComparison.Ordinal))
        {
            error = "prefab 必须在 Assets/ 下。";
            return false;
        }
        if (sourcePath.IndexOf('\\') >= 0 || sourcePath.IndexOf("//", StringComparison.Ordinal) >= 0)
        {
            error = "sourcePath 必须使用单个正斜杠。";
            return false;
        }
        if (!sourcePath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            error = "只接受 .prefab 文件。";
            return false;
        }

        string noExtension = sourcePath.Substring(0, sourcePath.Length - ".prefab".Length);
        const string marker = "/Resources/";
        int index = noExtension.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            error = "prefab 不在 Resources 目录下：" + sourcePath
                + "。请由美术/主程序把正式 prefab 放到 Assets/.../Resources/...；本工具不会复制或移动。";
            return false;
        }
        string key = noExtension.Substring(index + marker.Length);
        if (string.IsNullOrWhiteSpace(key) || key[0] == '/' || key.IndexOf('.') >= 0)
        {
            error = "无法从路径生成合法的 Resources key：" + sourcePath;
            return false;
        }
        resourceKey = key;
        return true;
    }

    static M3AssetRecord NewRecord(M3Requirement requirement)
    {
        return new M3AssetRecord
        {
            assetId = requirement.assetId,
            roleOrState = requirement.roleOrState,
            sourcePath = string.Empty,
            guid = string.Empty,
            prefabOrTexture = string.Empty,
            pivot = string.Empty,
            colliderNotes = string.Empty,
            handBonePath = string.Empty,
            localPosition = Vector3.zero,
            localEulerAngles = Vector3.zero,
            localScale = Vector3.one
        };
    }

    static M3AssetRecord CloneRecord(M3AssetRecord record)
    {
        if (record == null) return null;
        return JsonUtility.FromJson<M3AssetRecord>(JsonUtility.ToJson(record));
    }

    static M3AssetManifest CloneManifest(M3AssetManifest source)
    {
        return JsonUtility.FromJson<M3AssetManifest>(JsonUtility.ToJson(source));
    }

    static bool RecordsEqual(M3AssetRecord a, M3AssetRecord b)
    {
        if (a == null || b == null) return a == b;
        return string.Equals(JsonUtility.ToJson(a), JsonUtility.ToJson(b), StringComparison.Ordinal);
    }

    static bool IsDelivered(M3AssetManifest current, string assetId)
    {
        return current != null && IsDelivered(current.Find(assetId));
    }

    static bool IsDelivered(M3AssetRecord record)
    {
        return record != null && (!string.IsNullOrWhiteSpace(record.sourcePath)
            || !string.IsNullOrWhiteSpace(record.guid)
            || !string.IsNullOrWhiteSpace(record.prefabOrTexture));
    }

    static int CountDelivered(M3AssetManifest current)
    {
        if (current == null || current.assets == null) return 0;
        int count = 0;
        foreach (M3AssetRecord record in current.assets) if (IsDelivered(record)) count++;
        return count;
    }

    static bool IsUnverifiedSample(M3AssetRecord record)
    {
        return string.Equals(record.sourcePath, "Assets/Resources/Cat/BiscuitCat.prefab", StringComparison.Ordinal)
            || string.Equals(record.prefabOrTexture, "Cat/BiscuitCat", StringComparison.Ordinal);
    }

    static int FindRecordIndex(M3AssetManifest current, string assetId)
    {
        if (current == null || current.assets == null || string.IsNullOrEmpty(assetId)) return -1;
        for (int i = 0; i < current.assets.Length; i++)
            if (current.assets[i] != null && string.Equals(current.assets[i].assetId, assetId, StringComparison.Ordinal)) return i;
        return -1;
    }

    static int FindRequirementIndex(string assetId)
    {
        if (string.IsNullOrEmpty(assetId)) return -1;
        for (int i = 0; i < M3AssetRequirements.All.Length; i++)
            if (string.Equals(M3AssetRequirements.All[i].assetId, assetId, StringComparison.Ordinal)) return i;
        return -1;
    }

    static bool FindRequirement(string assetId, out M3Requirement requirement)
    {
        int index = FindRequirementIndex(assetId);
        if (index < 0)
        {
            requirement = default(M3Requirement);
            return false;
        }
        requirement = M3AssetRequirements.All[index];
        return true;
    }

    static int FirstRequirementIndex()
    {
        return M3AssetRequirements.All.Length == 0 ? -1 : 0;
    }

    static M3Requirement[] BuildFilteredRequirements(string query, int category)
    {
        string needle = (query ?? string.Empty).Trim();
        var rows = new List<M3Requirement>();
        foreach (M3Requirement row in M3AssetRequirements.All)
        {
            if (category > 0 && row.category != M3AssetRequirements.Categories[category - 1]) continue;
            if (needle.Length > 0
                && row.assetId.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0
                && row.roleOrState.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) continue;
            rows.Add(row);
        }
        return rows.ToArray();
    }

    static GameObject FirstProjectPrefab(UnityEngine.Object[] objects)
    {
        if (objects == null) return null;
        foreach (UnityEngine.Object obj in objects)
        {
            GameObject candidate = obj as GameObject;
            if (candidate == null) continue;
            string path = AssetDatabase.GetAssetPath(candidate);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return null;
    }

    static Func<string, GameObject> DefaultLoadPrefab
    {
        get { return key => Resources.Load<GameObject>(key); }
    }

    static HandoffFragment CreateFragment(M3AssetRecord record)
    {
        return new HandoffFragment
        {
            format = FragmentFormat,
            createdUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            unityVersion = Application.unityVersion,
            notice = "Metadata handoff only; not formal asset certification or V1/V2 evidence.",
            asset = CloneRecord(record)
        };
    }

    static bool TryParseFragment(string text, out M3AssetRecord record, out string error)
    {
        record = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "片段为空。";
            return false;
        }

        HandoffFragment wrapper = null;
        try { wrapper = JsonUtility.FromJson<HandoffFragment>(text); }
        catch { }
        if (wrapper != null && wrapper.asset != null)
        {
            if (!string.IsNullOrEmpty(wrapper.format) && !string.Equals(wrapper.format, FragmentFormat, StringComparison.Ordinal))
            {
                error = "不支持的交接格式：" + wrapper.format;
                return false;
            }
            record = wrapper.asset;
        }
        else
        {
            try { record = JsonUtility.FromJson<M3AssetRecord>(text); }
            catch (Exception ex)
            {
                error = "JSON 无效：" + ex.Message;
                return false;
            }
        }

        if (record == null || string.IsNullOrWhiteSpace(record.assetId))
        {
            error = "片段缺少 assetId。";
            record = null;
            return false;
        }
        return true;
    }

    static bool TryMergeRecord(M3AssetManifest target, M3AssetRecord fragment, bool overwrite, out string code, out string message)
    {
        code = null;
        message = null;
        M3Requirement requirement;
        if (!FindRequirement(fragment.assetId, out requirement))
        {
            code = "UNKNOWN_ASSET";
            message = "assetId 不在 requirements 表中。";
            return false;
        }
        if (!string.Equals(fragment.roleOrState, requirement.roleOrState, StringComparison.Ordinal))
        {
            code = "ROLE_MISMATCH";
            message = "roleOrState 与 requirements 不一致。";
            return false;
        }

        int index = FindRecordIndex(target, fragment.assetId);
        if (index < 0)
        {
            code = "ROW_MISSING";
            message = "manifest 缺少 requirement 行，需先修复 manifest。";
            return false;
        }

        M3AssetRecord existing = target.assets[index];
        if (IsDelivered(existing) && !RecordsEqual(existing, fragment) && !overwrite)
        {
            code = "CONFLICT";
            message = "已有不同交付，按冲突跳过。";
            return false;
        }
        if (RecordsEqual(existing, fragment))
        {
            code = "UNCHANGED";
            message = "记录已一致。";
            return false;
        }

        target.assets[index] = CloneRecord(fragment);
        code = "MERGED";
        message = "已替换该槽位。";
        return true;
    }

    static string[] OpenHandoffFiles()
    {
        string directory = EditorUtility.OpenFolderPanel("选择包含 M3 交接片段的目录", string.Empty, string.Empty);
        if (string.IsNullOrEmpty(directory)) return null;
        string[] files = Directory.GetFiles(directory, "*.handoff.json", SearchOption.TopDirectoryOnly);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        return files;
    }

    static void WriteAllTextAtomic(string absolutePath, string text)
    {
        string directory = Path.GetDirectoryName(absolutePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        string temp = absolutePath + ".m3handoff.tmp";
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        if (File.Exists(absolutePath))
        {
            string backup = absolutePath + ".m3handoff.bak";
            if (File.Exists(backup)) File.Delete(backup);
            File.Replace(temp, absolutePath, backup);
            if (File.Exists(backup)) File.Delete(backup);
        }
        else
        {
            File.Move(temp, absolutePath);
        }
    }

    static string ManifestAbsolutePath
    {
        get
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", ManifestPath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    static string AbsolutePathForAssetPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath)) return null;
        if (Path.IsPathRooted(assetPath)) return Path.GetFullPath(assetPath);
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    static string AssetPathForAbsolutePath(string absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath)) return null;
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string full = Path.GetFullPath(absolutePath);
        StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        string prefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, comparison)) return null;
        string relative = full.Substring(prefix.Length).Replace('\\', '/');
        return relative.StartsWith("Assets/", StringComparison.Ordinal) ? relative : null;
    }

    static string SafeFileName(string value)
    {
        if (string.IsNullOrEmpty(value)) return "handoff";
        char[] invalid = Path.GetInvalidFileNameChars();
        foreach (char c in invalid) value = value.Replace(c, '_');
        value = value.Replace('.', '_');
        return value;
    }

    /// <summary>
    /// 合同夹具入口。FIXTURE_NON_FORMAL：只使用临时 JSON、内存 GameObject 和既有 requirements；
    /// 不读取或写入正式交付结论，不写 Assets/Resources/M3/asset-manifest.json，不创建/复制 prefab。
    /// 通过不等于 V1/V2，也不等于正式资源已交付。
    /// </summary>
    public static bool RunSelfChecks()
    {
        var failures = new List<string>();
        string tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "M3_D1_WorldAssetHandoffFixture_" + Guid.NewGuid().ToString("N"));
        GameObject memoryResource = null;
        try
        {
            Directory.CreateDirectory(tempDirectory);
            memoryResource = new GameObject(FixtureMarker + "_MemoryResource");
            Func<string, GameObject> loader = key => memoryResource;

            AddFixtureCheck(failures, M3AssetRequirements.All.Length > 0,
                "requirements 表为空，无法验证槽位合同。");
            M3AssetRecord[] templates = M3AssetRequirements.CreateTemplateRecords();
            AddFixtureCheck(failures, templates.Length == M3AssetRequirements.All.Length,
                "CreateTemplateRecords 数量与 requirements 不一致。");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var roles = new HashSet<string>(StringComparer.Ordinal);
            foreach (M3Requirement row in M3AssetRequirements.All)
            {
                AddFixtureCheck(failures, ids.Add(row.assetId), "requirements 有重复 assetId：" + row.assetId);
                AddFixtureCheck(failures, roles.Add(row.roleOrState), "requirements 有重复 roleOrState：" + row.roleOrState);
            }

            string resourceKey;
            string deriveError;
            AddFixtureCheck(failures,
                TryDeriveResourceKey("Assets/Art/Resources/M3/Props/Fixture.prefab", out resourceKey, out deriveError)
                    && string.Equals(resourceKey, "M3/Props/Fixture", StringComparison.Ordinal),
                "Resources key 推导错误：" + (deriveError ?? resourceKey));
            AddFixtureCheck(failures,
                !TryDeriveResourceKey("Assets/Art/Fixture.prefab", out resourceKey, out deriveError),
                "不在 Resources 下的 prefab 不应生成 key。");

            M3AssetManifest fixture = CreateFixtureManifest();
            M3AssetRecord emptyTarget = NewRecord(Requirement("effect.smoke"));
            M3AssetIssue[] emptyIssues = ValidateSlot(fixture, emptyTarget, loader);
            AddFixtureCheck(failures, HasIssue(emptyIssues, M3AssetManifest.NotDeliveredCode),
                "空槽位必须返回 NOT_DELIVERED。");
            AddFixtureCheck(failures, OnlyTargetIssues(emptyIssues, emptyTarget),
                "ValidateSlot 混入了其它槽位的缺件，违反单槽接入要求。");

            M3AssetRecord candidate = MakeFixtureRecord("effect.smoke");
            M3AssetIssue[] candidateIssues = ValidateSlot(fixture, candidate, loader);
            AddFixtureCheck(failures, candidateIssues.Length == 0,
                "完整 fixture 槽位未通过逐槽合同：" + FormatIssues(candidateIssues));

            M3Requirement playerRequirement = Requirement("CAT-P01");
            M3AssetRecord sample = MakeFixtureRecord("CAT-P01");
            sample.sourcePath = "Assets/Resources/Cat/BiscuitCat.prefab";
            sample.prefabOrTexture = "Cat/BiscuitCat";
            bool sampleRejected = false;
            foreach (SlotIssue issue in ValidateEditorRecord(sample, playerRequirement))
                if (string.Equals(issue.code, "HANDOFF_UNVERIFIED_SAMPLE", StringComparison.Ordinal))
                    sampleRejected = true;
            AddFixtureCheck(failures, sampleRejected,
                "BiscuitCat 作为 player 槽位时没有被明确拒绝。");

            M3AssetRecord assigned = NewRecord(Requirement("effect.smoke"));
            string assignError;
            bool assignedNull = AssignPrefab(assigned, (GameObject)null, out assignError);
            AddFixtureCheck(failures,
                !assignedNull && !string.IsNullOrEmpty(assignError)
                    && string.IsNullOrEmpty(assigned.sourcePath)
                    && string.IsNullOrEmpty(assigned.guid)
                    && string.IsNullOrEmpty(assigned.prefabOrTexture),
                "AssignPrefab 失败时必须返回可操作错误且不改记录。");

            string fragmentJson = JsonUtility.ToJson(CreateFragment(candidate), true);
            M3AssetRecord roundTrip;
            string fragmentError;
            AddFixtureCheck(failures,
                TryParseFragment(fragmentJson, out roundTrip, out fragmentError)
                    && RecordsEqual(candidate, roundTrip),
                "交接片段 JSON 无法 round-trip：" + fragmentError);

            string fixturePath = Path.Combine(tempDirectory, "fixture-manifest.handoff-fixture.json");
            string initialJson = JsonUtility.ToJson(fixture, true) + Environment.NewLine;
            File.WriteAllText(fixturePath, initialJson, new UTF8Encoding(false));

            string readText;
            string readError;
            M3AssetManifest readManifest;
            AddFixtureCheck(failures, ReadManifest(fixturePath, out readManifest, out readText, out readError),
                "ReadManifest 读取 fixture 失败：" + readError);
            AddFixtureCheck(failures,
                readManifest != null && readManifest.assets != null
                    && readManifest.assets.Length == fixture.assets.Length,
                "ReadManifest 未保留 fixture 行数。");

            M3AssetRecord otherRow = readManifest == null ? null : readManifest.Find("world.room");
            if (otherRow != null) otherRow.pivot = FixtureMarker + "_OTHER_AGENT";
            string latestWithOtherUpdate = JsonUtility.ToJson(readManifest, true) + Environment.NewLine;
            File.WriteAllText(fixturePath, latestWithOtherUpdate, new UTF8Encoding(false));

            M3AssetManifest written;
            string writtenJson;
            M3AssetIssue[] writeIssues;
            string writeError;
            bool wrote = WriteSlot(
                fixturePath,
                readText,
                candidate,
                false,
                loader,
                false,
                out written,
                out writtenJson,
                out writeIssues,
                out writeError);
            AddFixtureCheck(failures, wrote, "WriteSlot 未写入单一 fixture 槽位：" + writeError);
            AddFixtureCheck(failures,
                written != null && written.Find("effect.smoke") != null
                    && string.Equals(written.Find("effect.smoke").pivot, candidate.pivot, StringComparison.Ordinal),
                "WriteSlot 没有写回目标记录。");
            AddFixtureCheck(failures,
                written != null && written.Find("world.room") != null
                    && string.Equals(written.Find("world.room").pivot, FixtureMarker + "_OTHER_AGENT", StringComparison.Ordinal),
                "WriteSlot 丢弃了其它槽位在磁盘上的最新修改。");
            AddFixtureCheck(failures, writeIssues != null && writeIssues.Length == 0,
                "WriteSlot 成功时仍返回阻断项：" + FormatIssues(writeIssues));

            string expectedBeforeReplace = writtenJson;
            M3AssetRecord replacement = CloneRecord(candidate);
            replacement.pivot = "fixture replacement pivot";
            bool denied = WriteSlot(
                fixturePath,
                expectedBeforeReplace,
                replacement,
                false,
                loader,
                false,
                out written,
                out writtenJson,
                out writeIssues,
                out writeError);
            AddFixtureCheck(failures,
                !denied && !string.IsNullOrEmpty(writeError)
                    && writeError.IndexOf("SLOT_REPLACE_NOT_ALLOWED", StringComparison.Ordinal) >= 0,
                "已有交付在未允许时没有被明确拒绝。");
            AddFixtureCheck(failures,
                string.Equals(File.ReadAllText(fixturePath, Encoding.UTF8), expectedBeforeReplace, StringComparison.Ordinal),
                "被拒绝的替换仍改写了 manifest 文件。");

            M3AssetRecord concurrent = CloneRecord(candidate);
            concurrent.pivot = "fixture concurrent update";
            bool stale = WriteSlot(
                fixturePath,
                readText,
                concurrent,
                true,
                loader,
                false,
                out written,
                out writtenJson,
                out writeIssues,
                out writeError);
            AddFixtureCheck(failures,
                !stale && !string.IsNullOrEmpty(writeError)
                    && writeError.IndexOf("SLOT_CHANGED_EXTERNALLY", StringComparison.Ordinal) >= 0,
                "目标槽位被外部修改时没有阻止覆盖。");
            AddFixtureCheck(failures,
                string.Equals(File.ReadAllText(fixturePath, Encoding.UTF8), expectedBeforeReplace, StringComparison.Ordinal),
                "并发冲突被识别后仍改写了文件。");

            bool replaced = WriteSlot(
                fixturePath,
                expectedBeforeReplace,
                replacement,
                true,
                loader,
                false,
                out written,
                out writtenJson,
                out writeIssues,
                out writeError);
            AddFixtureCheck(failures, replaced,
                "确认允许的替换仍未写入：" + writeError);
            AddFixtureCheck(failures,
                written != null
                    && string.Equals(written.Find("effect.smoke").pivot, replacement.pivot, StringComparison.Ordinal)
                    && string.Equals(written.Find("world.room").pivot, FixtureMarker + "_OTHER_AGENT", StringComparison.Ordinal),
                "确认替换后目标或其它槽位内容不正确。");
        }
        catch (Exception ex)
        {
            failures.Add("自检异常 " + ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            if (memoryResource != null) UnityEngine.Object.DestroyImmediate(memoryResource);
            try
            {
                string tempRoot = Path.GetFullPath(Path.GetTempPath());
                string target = Path.GetFullPath(tempDirectory);
                if (Directory.Exists(target)
                    && target.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)
                    && Path.GetFileName(target).StartsWith("M3_D1_WorldAssetHandoffFixture_", StringComparison.Ordinal))
                    Directory.Delete(target, true);
            }
            catch (Exception cleanupError)
            {
                Debug.LogWarning("M3_D1_HANDOFF_FIXTURE_CLEANUP " + cleanupError.Message);
            }
        }

        if (failures.Count == 0)
        {
            Debug.Log("M3_D1_HANDOFF_SELF_CHECK " + FixtureMarker + " PASS formal=false V1/NOT_EXECUTED V2/NOT_EXECUTED requirements="
                + M3AssetRequirements.All.Length + " menu=" + MenuRoot + "运行资源交接自检");
            return true;
        }

        foreach (string failure in failures)
            Debug.LogError("M3_D1_HANDOFF_SELF_CHECK " + FixtureMarker + " FAIL " + failure);
        return false;
    }

    /// <summary>命令行入口；BatchMode 下以 0/1 退出。本方法不启动 Unity。</summary>
    public static void RunSelfChecksAndExit()
    {
        bool pass = RunSelfChecks();
        if (Application.isBatchMode) EditorApplication.Exit(pass ? 0 : 1);
    }

    static M3AssetManifest CreateFixtureManifest()
    {
        return new M3AssetManifest
        {
            version = M3AssetManifest.RequiredVersion,
            units = M3AssetManifest.RequiredUnits,
            upAxis = M3AssetManifest.RequiredUpAxis,
            assets = M3AssetRequirements.CreateTemplateRecords(),
            stations = M3StationCatalog.All
        };
    }

    static M3Requirement Requirement(string assetId)
    {
        M3Requirement requirement;
        if (!FindRequirement(assetId, out requirement))
            throw new InvalidOperationException("requirements 缺少 fixture 槽位 " + assetId);
        return requirement;
    }

    static M3AssetRecord MakeFixtureRecord(string assetId)
    {
        M3Requirement requirement = Requirement(assetId);
        M3AssetRecord record = NewRecord(requirement);
        string safeKey = assetId.Replace('.', '_');
        record.sourcePath = "Assets/Resources/M3/Fixture/" + safeKey + ".prefab";
        record.guid = "0123456789abcdef0123456789abcdef";
        record.prefabOrTexture = "M3/Fixture/" + safeKey;
        record.pivot = FixtureMarker + " pivot: root at ground, +Z forward";
        record.colliderNotes = FixtureMarker + " collider note";
        record.handBonePath = "MotionRoot/Hips/Spine/Shoulder_R/Hand_R";
        record.localScale = Vector3.one;
        return record;
    }

    static bool HasIssue(M3AssetIssue[] issues, string code)
    {
        if (issues == null) return false;
        foreach (M3AssetIssue issue in issues)
            if (issue != null && string.Equals(issue.code, code, StringComparison.Ordinal)) return true;
        return false;
    }

    static bool OnlyTargetIssues(M3AssetIssue[] issues, M3AssetRecord target)
    {
        if (issues == null) return true;
        foreach (M3AssetIssue issue in issues)
        {
            if (issue == null || string.IsNullOrEmpty(issue.assetId)) continue;
            if (!string.Equals(issue.assetId, target.assetId, StringComparison.Ordinal)
                && !string.Equals(issue.assetId, target.roleOrState, StringComparison.Ordinal)) return false;
        }
        return true;
    }

    static void AddFixtureCheck(List<string> failures, bool pass, string failure)
    {
        if (!pass) failures.Add(failure);
    }
}
