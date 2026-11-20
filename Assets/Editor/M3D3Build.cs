using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// M3-D3 的正式 Windows 构建入口。
///
/// 用法：
///   Unity.exe -batchmode -quit -projectPath &lt;工程&gt; -executeMethod M3D3Build.BuildWindows -evidence-dir &lt;目录&gt;
///
/// 先跑 D1 的只读构建门（M3D1Checks.EvaluateBuildGate，不调用带 EditorApplication.Exit 的 Run 入口），
/// 再严格预检 A1 选猫契约与 A2 结束页共享节点合同。任一缺件都不调用 BuildPlayer，
/// 写 blocked-report.json 与 build-manifest.json，exit 2（预期缺件）或 1（内部异常）。
/// 只有全部就绪时才用唯一 M3Main 场景构建 Windows64；不 Prepare、不 SaveScene、
/// 不改 EditorBuildSettings、不碰 PrototypeBuild。
/// </summary>
public static class M3D3Build
{
    public const string ScenePath = M3D1Checks.M3MainScenePath;
    public const string BlockedReportFile = "blocked-report.json";
    public const string BuildManifestFile = "build-manifest.json";
    public const string BuildReportFile = "build-report.json";
    public const string FileShaReportFile = "file-sha256.json";
    public const string SourceFingerprintFile = "source-fingerprint.json";

    const string BuildFolder = "Windows";
    const string ExecutableName = "MeowKitchen.exe";
    const string BuildKind = "M3-D3-formal";

    sealed class BuildIssue
    {
        public string source;
        public string code;
        public string assetId;
        public string message;
    }

    sealed class A1Facts
    {
        public bool loaded;
        public bool ready;
        public bool formalPageDelivered;
        public string formalPagePath = "";
        public bool structureChecked;
        public bool structurePassed;
        public string structureIssue = "";
        public int previewsReady;
        public string status = "BLOCKED";
        public readonly List<string> previewPaths = new List<string>();
    }

    sealed class A2Facts
    {
        public bool loaded;
        public bool ready;
        public bool formalPageDelivered;
        public bool validatePassed;
        public string formalPagePath = "";
        public string status = "BLOCKED";
    }

    sealed class SourceFileRow
    {
        public string path;
        public long bytes;
        public string sha256Hex;
    }

    sealed class SourceFacts
    {
        public string fingerprint;
        public readonly List<SourceFileRow> files = new List<SourceFileRow>();
        public readonly List<string> missing = new List<string>();
    }

    sealed class PackageFileRow
    {
        public string path;
        public long bytes;
        public string sha256Hex;
    }

    sealed class PackageFacts
    {
        public long totalBytes;
        public string packageSha256;
        public readonly List<PackageFileRow> files = new List<PackageFileRow>();
    }

    sealed class RunState
    {
        public string root;
        public string startedAt;
        public string status = "BLOCKED";
        public string exception;
        public bool internalFailure;
        public bool buildPlayerInvoked;
        public M3D1Checks.GateResult gate;
        public SourceFacts source;
        public PackageFacts package;
        public BuildReport report;
        public readonly A1Facts a1 = new A1Facts();
        public readonly A2Facts a2 = new A2Facts();
        public readonly List<BuildIssue> issues = new List<BuildIssue>();
    }

    [MenuItem("Meow Kitchen/M3-D3/Build Formal Windows")]
    public static void BuildWindows()
    {
        string root = OutputRoot;
        Directory.CreateDirectory(root);
        DeletePriorReports(root);

        RunState run = new RunState
        {
            root = root,
            startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
        };

        try
        {
            run.gate = M3D1Checks.EvaluateBuildGate(root);
        }
        catch (Exception error)
        {
            MarkInternal(run, "D1_GATE_EXCEPTION", error);
        }

        if (run.gate != null)
        {
            foreach (M3D1Checks.CheckIssue issue in run.gate.issues)
                AddIssue(run, "D1_GATE", issue.code, issue.assetId, issue.message);
            if (run.gate.InternalFailure)
            {
                run.internalFailure = true;
                AddIssue(run, "D1_GATE", "D1_INTERNAL_FAILURE", "", "M3D1Checks.EvaluateBuildGate reported InternalFailure=true.");
            }
        }

        try
        {
            InspectA1(run);
        }
        catch (Exception error)
        {
            MarkInternal(run, "A1_PREFLIGHT_EXCEPTION", error);
        }

        try
        {
            InspectA2(run);
        }
        catch (Exception error)
        {
            MarkInternal(run, "A2_PREFLIGHT_EXCEPTION", error);
        }

        try
        {
            run.source = CollectSourceFacts(run);
        }
        catch (Exception error)
        {
            MarkInternal(run, "SOURCE_FINGERPRINT_EXCEPTION", error);
        }

        if (run.source != null)
            foreach (string missing in run.source.missing)
                AddIssue(run, "SOURCE", "SOURCE_FILE_MISSING", "", missing);

        bool blocked = run.internalFailure || run.gate == null || run.gate.Blocked || run.issues.Count > 0;
        if (blocked)
        {
            run.status = run.internalFailure ? "INTERNAL_FAILURE" : "BLOCKED";
            WriteSourceFingerprint(run);
            WriteBuildManifest(run, null);
            WriteBlockedReport(run);
            Debug.LogError("M3_D3_BUILD_" + run.status
                + " gate=" + (run.gate == null ? "NOT_RUN" : run.gate.status)
                + " requiredAssets=" + M3AssetRequirements.All.Length
                + " a1=" + run.a1.status
                + " a2=" + run.a2.status
                + " issues=" + run.issues.Count
                + " buildPlayerInvoked=false -> " + root);
            Finish(run.internalFailure ? 1 : 2);
            return;
        }

        string windowsDir = Path.Combine(root, BuildFolder);
        string executable = Path.Combine(windowsDir, ExecutableName);

        string outputPreparationError;
        if (!PrepareBuildOutputDir(root, windowsDir, out outputPreparationError))
        {
            run.internalFailure = true;
            run.status = "BUILD_OUTPUT_PREPARATION_FAILED";
            AddIssue(run, "BUILD", "BUILD_OUTPUT_PREPARATION_FAILED", windowsDir, outputPreparationError);
            if (string.IsNullOrEmpty(run.exception)) run.exception = "BUILD_OUTPUT_PREPARATION_FAILED: " + outputPreparationError;
            WriteSourceFingerprint(run);
            WriteBuildManifest(run, executable);
            WriteBlockedReport(run);
            Debug.LogError("M3_D3_BUILD_OUTPUT_PREPARATION_FAILED " + outputPreparationError
                + " buildPlayerInvoked=false -> " + root);
            Finish(1);
            return;
        }

        run.status = "BUILD_INVOKED";
        run.buildPlayerInvoked = true;
        WriteSourceFingerprint(run);
        WriteBuildManifest(run, executable);

        BuildReport report = null;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = executable,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
        }
        catch (Exception error)
        {
            MarkInternal(run, "BUILD_PLAYER_EXCEPTION", error);
            run.status = "BUILD_EXCEPTION";
            WriteBuildReport(run, executable);
            WriteBuildManifest(run, executable);
            Debug.LogError("M3_D3_BUILD_EXCEPTION " + error);
            Finish(1);
            return;
        }

        if (report == null)
        {
            run.internalFailure = true;
            run.status = "BUILD_EXCEPTION";
            AddIssue(run, "BUILD", "BUILD_PLAYER_NULL_REPORT", "", "BuildPipeline.BuildPlayer returned null.");
            WriteBuildReport(run, executable);
            WriteBuildManifest(run, executable);
            Debug.LogError("M3_D3_BUILD_EXCEPTION BuildPipeline.BuildPlayer returned null.");
            Finish(1);
            return;
        }

        run.report = report;
        if (report.summary.result != BuildResult.Succeeded)
        {
            run.status = "BUILD_FAILED";
            WriteBuildReport(run, executable);
            WriteBuildManifest(run, executable);
            Debug.LogError("M3_D3_BUILD_FAILED result=" + report.summary.result
                + " errors=" + report.summary.totalErrors
                + " -> " + executable);
            Finish(2);
            return;
        }

        if (!File.Exists(executable))
        {
            run.internalFailure = true;
            run.status = "BUILD_HASH_FAILURE";
            AddIssue(run, "BUILD", "EXECUTABLE_MISSING_AFTER_BUILD", "", executable);
            WriteBuildReport(run, executable);
            WriteBuildManifest(run, executable);
            Debug.LogError("M3_D3_BUILD_HASH_FAILURE executable missing after successful build: " + executable);
            Finish(1);
            return;
        }

        try
        {
            run.package = CollectPackageFacts(windowsDir);
        }
        catch (Exception error)
        {
            MarkInternal(run, "PACKAGE_HASH_EXCEPTION", error);
            run.status = "BUILD_HASH_FAILURE";
            WriteBuildReport(run, executable);
            WriteBuildManifest(run, executable);
            Debug.LogError("M3_D3_BUILD_HASH_FAILURE " + error);
            Finish(1);
            return;
        }

        run.status = "BUILT";
        WriteBuildReport(run, executable);
        WriteFileShaReport(run, windowsDir, executable);
        WriteBuildManifest(run, executable);
        Debug.Log("M3_D3_BUILD_PASS result=" + report.summary.result
            + " bytes=" + report.summary.totalSize
            + " files=" + run.package.files.Count
            + " package=" + run.package.packageSha256
            + " source=" + (run.source == null ? "NOT_COMPUTED" : run.source.fingerprint)
            + " -> " + executable);
        Finish(0);
    }

    static string OutputRoot
    {
        get
        {
            string custom = ArgValue("-evidence-dir");
            if (!string.IsNullOrEmpty(custom)) return Path.GetFullPath(custom);
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-D3"));
        }
    }

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static string ProjectRoot
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
    }

    static string ToAbsolute(string assetPath)
    {
        return Path.GetFullPath(Path.Combine(ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    static void DeletePriorReports(string root)
    {
        string[] names = { BlockedReportFile, BuildManifestFile, BuildReportFile, FileShaReportFile, SourceFingerprintFile };
        foreach (string name in names)
        {
            string path = Path.Combine(root, name);
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception error)
            {
                Debug.LogWarning("M3_D3_STALE_REPORT_DELETE_FAILED " + path + " " + error.Message);
            }
        }
    }

    static bool PrepareBuildOutputDir(string evidenceRoot, string windowsDir, out string error)
    {
        error = null;
        // 只清本次正式构建的输出子树，避免旧产物混入包哈希；路径必须严格落在证据目录的 Windows 下。
        string absoluteWindows = Path.GetFullPath(windowsDir);
        string expected = Path.GetFullPath(Path.Combine(Path.GetFullPath(evidenceRoot), BuildFolder));
        if (!string.Equals(absoluteWindows, expected, StringComparison.OrdinalIgnoreCase))
        {
            error = "输出目录不在证据目录的 Windows 子路径下：" + absoluteWindows + " != " + expected;
            return false;
        }
        try
        {
            if (Directory.Exists(absoluteWindows)) Directory.Delete(absoluteWindows, true);
        }
        catch (Exception deleteError)
        {
            error = "清理旧 Windows 输出目录失败（可能存在仍被占用的陈旧文件）：" + deleteError.GetType().Name + ": " + deleteError.Message;
            return false;
        }
        try
        {
            Directory.CreateDirectory(absoluteWindows);
        }
        catch (Exception createError)
        {
            error = "创建 Windows 输出目录失败：" + createError.GetType().Name + ": " + createError.Message;
            return false;
        }
        return true;
    }

    static void MarkInternal(RunState run, string code, Exception error)
    {
        run.internalFailure = true;
        AddIssue(run, "BUILD", code, "", error.GetType().Name + ": " + error.Message);
        if (string.IsNullOrEmpty(run.exception)) run.exception = error.ToString();
    }

    static void AddIssue(RunState run, string source, string code, string assetId, string message)
    {
        string id = assetId ?? "";
        string detail = message ?? "";
        foreach (BuildIssue existing in run.issues)
        {
            if (string.Equals(existing.source, source, StringComparison.Ordinal)
                && string.Equals(existing.code, code, StringComparison.Ordinal)
                && string.Equals(existing.assetId, id, StringComparison.Ordinal)
                && string.Equals(existing.message, detail, StringComparison.Ordinal))
                return;
        }
        run.issues.Add(new BuildIssue { source = source, code = code, assetId = id, message = detail });
    }

    static void AddLoadErrors(RunState run, string source, string code, string[] errors, string fallback)
    {
        if (errors == null || errors.Length == 0)
        {
            AddIssue(run, source, code, "", fallback);
            return;
        }
        foreach (string error in errors)
            AddIssue(run, source, code, "", error);
    }

    static void InspectA1(RunState run)
    {
        A1Facts facts = run.a1;
        string[] errors;
        M3SelectionAssets assets;
        bool loaded = M3SelectionAssets.TryLoad(out assets, out errors);
        facts.loaded = loaded;
        if (!loaded || assets == null)
        {
            facts.ready = false;
            facts.status = "BLOCKED";
            AddLoadErrors(run, "A1", "A1_LOAD_FAILED", errors, "M3SelectionAssets.TryLoad returned false without an explanation.");
            return;
        }

        bool ready = true;
        facts.formalPageDelivered = assets.formalPageDelivered;

        string pageIssue;
        GameObject page = assets.LoadFormalPage(out pageIssue);
        if (page == null)
        {
            ready = false;
            AddIssue(run, "A1", assets.formalPageDelivered ? "A1_PAGE_LOAD_FAILED" : "A1_PAGE_NOT_DELIVERED",
                "CatSelectionPage", pageIssue);
        }
        else
        {
            facts.formalPagePath = AssetDatabase.GetAssetPath(page) ?? "";
            facts.structureChecked = true;
            facts.structurePassed = ValidateFormalPageStructure(page, out facts.structureIssue);
            if (!facts.structurePassed)
            {
                ready = false;
                AddIssue(run, "A1", "A1_PAGE_STRUCTURE_INVALID", "CatSelectionPage",
                    string.IsNullOrEmpty(facts.structureIssue)
                        ? "A1 正式页面未通过 CatSelectionView 共享节点合同。"
                        : facts.structureIssue);
            }
        }

        foreach (PlayerId id in M3SelectionAssets.AllPlayerIds)
        {
            string previewIssue;
            Sprite sprite = assets.LoadPreviewSprite(id, out previewIssue);
            if (sprite == null)
            {
                ready = false;
                AddIssue(run, "A1", "A1_PREVIEW_NOT_READY", id.ToString(), previewIssue);
                continue;
            }

            facts.previewsReady++;
            string path = AssetDatabase.GetAssetPath(sprite);
            if (!string.IsNullOrEmpty(path)) facts.previewPaths.Add(path);
        }

        facts.ready = ready;
        facts.status = ready ? "READY" : "BLOCKED";
    }

    /// <summary>
    /// 用 CatSelectionView 自己的 TryBindFormalPage 合同校验正式页结构。
    /// 只对临时 clone 操作，绝不写 prefab 资产；临时对象放在 preview scene 中隔离。
    /// </summary>
    static bool ValidateFormalPageStructure(GameObject page, out string issue)
    {
        issue = string.Empty;
        MethodInfo bind = typeof(CatSelectionView).GetMethod(
            "TryBindFormalPage",
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            new[] { typeof(GameObject), typeof(string).MakeByRefType() },
            null);
        if (bind == null)
            throw new InvalidOperationException("CatSelectionView.TryBindFormalPage(GameObject, out string) 不存在，无法按运行时合同校验 A1 正式页。");

        UnityEngine.SceneManagement.Scene preview = EditorSceneManager.NewPreviewScene();
        GameObject clone = null;
        GameObject host = null;
        try
        {
            clone = UnityEngine.Object.Instantiate(page);
            clone.name = page.name + " (M3-D3 A1 validation clone)";
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(clone, preview);

            host = new GameObject("M3D3 A1 validator host");
            host.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, preview);
            CatSelectionView validator = host.AddComponent<CatSelectionView>();

            object[] args = { clone, null };
            bool passed;
            try
            {
                passed = (bool)bind.Invoke(validator, args);
            }
            catch (TargetInvocationException error)
            {
                Exception inner = error.InnerException ?? error;
                issue = "A1 正式页面结构校验异常：" + inner.GetType().Name + ": " + inner.Message;
                return false;
            }
            issue = args[1] as string ?? "";
            return passed;
        }
        finally
        {
            if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    static void InspectA2(RunState run)
    {
        A2Facts facts = run.a2;
        string[] errors;
        M3EndAssets assets;
        bool loaded = M3EndAssets.TryLoad(out assets, out errors);
        facts.loaded = loaded;
        if (!loaded || assets == null)
        {
            facts.ready = false;
            facts.status = "BLOCKED";
            AddLoadErrors(run, "A2", "A2_LOAD_FAILED", errors, "M3EndAssets.TryLoad returned false without an explanation.");
            return;
        }

        bool ready = true;
        facts.formalPageDelivered = assets.formalPageDelivered;

        string pageIssue;
        GameObject page = assets.LoadFormalPage(out pageIssue);
        if (page == null)
        {
            ready = false;
            AddIssue(run, "A2", assets.formalPageDelivered ? "A2_PAGE_LOAD_FAILED" : "A2_PAGE_NOT_DELIVERED",
                "EndShiftPage", pageIssue);
        }
        else
        {
            facts.formalPagePath = AssetDatabase.GetAssetPath(page) ?? "";
            string[] pageIssues;
            facts.validatePassed = M3EndAssets.ValidateFormalPage(page, out pageIssues);
            if (!facts.validatePassed)
            {
                ready = false;
                AddLoadErrors(run, "A2", "A2_PAGE_INVALID", pageIssues, "M3EndAssets.ValidateFormalPage returned false.");
            }
        }

        facts.ready = ready;
        facts.status = ready ? "READY" : "BLOCKED";
    }

    static SourceFacts CollectSourceFacts(RunState run)
    {
        SortedSet<string> paths = new SortedSet<string>(StringComparer.Ordinal);
        AddDeclaredPath(paths, ScenePath);
        AddDeclaredPath(paths, "Assets/Resources/" + M3AssetManifest.ResourcePath + ".json");
        AddDeclaredPath(paths, "Assets/Resources/" + M3SelectionAssets.ResourcePath + ".json");
        AddDeclaredPath(paths, "Assets/Resources/" + M3EndAssets.ResourcePath + ".json");
        AddDeclaredPath(paths, "Assets/Editor/M3D3Build.cs");

        string scriptsRoot = ToAbsolute("Assets/Scripts");
        if (Directory.Exists(scriptsRoot))
        {
            string[] scripts = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);
            Array.Sort(scripts, StringComparer.Ordinal);
            foreach (string script in scripts)
            {
                string relative = RelativeToProject(script);
                AddDeclaredPath(paths, relative);
            }
        }

        if (run.gate != null)
        {
            foreach (M3D1Checks.AssetRow asset in run.gate.assets)
                AddDeclaredPath(paths, asset.sourcePath);
        }

        AddDeclaredPath(paths, run.a1.formalPagePath);
        foreach (string preview in run.a1.previewPaths) AddDeclaredPath(paths, preview);
        AddDeclaredPath(paths, run.a2.formalPagePath);

        SourceFacts facts = new SourceFacts();
        foreach (string path in paths)
        {
            string full = ToAbsolute(path);
            if (!File.Exists(full))
            {
                facts.missing.Add(path);
                continue;
            }

            facts.files.Add(new SourceFileRow
            {
                path = path,
                bytes = new FileInfo(full).Length,
                sha256Hex = Sha256Hex(full)
            });
        }

        facts.fingerprint = ComputeSourceFingerprint(facts.files);
        return facts;
    }

    static void AddDeclaredPath(SortedSet<string> paths, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string normalized = path.Replace('\\', '/').Trim();
        if (!normalized.StartsWith("Assets/", StringComparison.Ordinal)) return;
        paths.Add(normalized);
    }

    static string RelativeToProject(string fullPath)
    {
        // Unity 2022.3 的兼容级别不保证有 Path.GetRelativePath；这里只处理工程内绝对路径。
        string root = ProjectRoot;
        if (!root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            root += Path.DirectorySeparatorChar;
        string normalized = Path.GetFullPath(fullPath);
        if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            normalized = normalized.Substring(root.Length);
        return normalized.Replace('\\', '/');
    }

    static string ComputeSourceFingerprint(List<SourceFileRow> files)
    {
        using (MemoryStream buffer = new MemoryStream())
        {
            foreach (SourceFileRow file in files)
            {
                byte[] line = Encoding.UTF8.GetBytes(file.path + "\n" + file.sha256Hex + "\n");
                buffer.Write(line, 0, line.Length);
            }
            using (SHA256 sha = SHA256.Create())
                return "sha256:" + Hex(sha.ComputeHash(buffer.ToArray()));
        }
    }

    static PackageFacts CollectPackageFacts(string windowsDir)
    {
        string[] files = Directory.GetFiles(windowsDir, "*", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.Ordinal);

        PackageFacts facts = new PackageFacts();
        foreach (string file in files)
        {
            string relative = file.Substring(windowsDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Replace('\\', '/');
            long bytes = new FileInfo(file).Length;
            facts.files.Add(new PackageFileRow
            {
                path = relative,
                bytes = bytes,
                sha256Hex = Sha256Hex(file)
            });
            facts.totalBytes += bytes;
        }
        facts.packageSha256 = ComputePackageFingerprint(facts.files);
        return facts;
    }

    static string ComputePackageFingerprint(List<PackageFileRow> files)
    {
        using (MemoryStream buffer = new MemoryStream())
        {
            foreach (PackageFileRow file in files)
            {
                byte[] line = Encoding.UTF8.GetBytes(file.path + "\n" + file.sha256Hex + "\n");
                buffer.Write(line, 0, line.Length);
            }
            using (SHA256 sha = SHA256.Create())
                return "sha256:" + Hex(sha.ComputeHash(buffer.ToArray()));
        }
    }

    static string Sha256Hex(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
            return Hex(sha.ComputeHash(stream));
    }

    static string Hex(byte[] bytes)
    {
        StringBuilder sb = new StringBuilder(bytes.Length * 2);
        foreach (byte value in bytes) sb.Append(value.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    static void WriteBlockedReport(RunState run)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": " + Json(BuildKind) + ",");
        sb.AppendLine("  \"status\": " + Json(run.status) + ",");
        sb.AppendLine("  \"formalCandidate\": false,");
        sb.AppendLine("  \"buildPlayerInvoked\": false,");
        sb.AppendLine("  \"internalFailure\": " + Bool(run.internalFailure) + ",");
        sb.AppendLine("  \"scene\": " + Json(ScenePath) + ",");
        sb.AppendLine("  \"scenes\": [ " + Json(ScenePath) + " ],");
        sb.AppendLine("  \"target\": \"StandaloneWindows64\",");
        sb.AppendLine("  \"evidenceDirectory\": " + Json(run.root) + ",");
        sb.AppendLine("  \"startedAt\": " + Json(run.startedAt) + ",");
        sb.AppendLine("  \"unityVersion\": " + Json(Application.unityVersion) + ",");
        sb.AppendLine("  \"gateStatus\": " + Json(run.gate == null ? "NOT_RUN" : run.gate.status) + ",");
        sb.AppendLine("  \"gateBlocked\": " + (run.gate == null ? "true" : Bool(run.gate.Blocked)) + ",");
        sb.AppendLine("  \"manifestStatus\": " + Json(run.gate == null ? "NOT_RUN" : run.gate.manifestStatus) + ",");
        sb.AppendLine("  \"requiredAssetSlots\": " + M3AssetRequirements.All.Length + ",");
        sb.AppendLine("  \"a1Status\": " + Json(run.a1.status) + ",");
        sb.AppendLine("  \"a1StructureValidated\": " + Bool(run.a1.structureChecked) + ",");
        sb.AppendLine("  \"a1StructurePassed\": " + Bool(run.a1.structurePassed) + ",");
        sb.AppendLine("  \"a2Status\": " + Json(run.a2.status) + ",");
        sb.AppendLine("  \"exception\": " + Json(run.exception) + ",");
        AppendIssues(sb, run.issues, true);
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(run.root, BlockedReportFile), sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteBuildReport(RunState run, string executable)
    {
        BuildReport report = run.report;
        bool succeeded = report != null && report.summary.result == BuildResult.Succeeded;
        bool candidate = succeeded && !run.internalFailure && run.status == "BUILT";
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": " + Json(BuildKind) + ",");
        sb.AppendLine("  \"status\": " + Json(run.status) + ",");
        sb.AppendLine("  \"formalCandidate\": " + Bool(candidate) + ",");
        sb.AppendLine("  \"buildPlayerInvoked\": " + Bool(run.buildPlayerInvoked) + ",");
        sb.AppendLine("  \"internalFailure\": " + Bool(run.internalFailure) + ",");
        sb.AppendLine("  \"result\": " + Json(report == null ? "EXCEPTION" : report.summary.result.ToString()) + ",");
        sb.AppendLine("  \"scene\": " + Json(ScenePath) + ",");
        sb.AppendLine("  \"scenes\": [ " + Json(ScenePath) + " ],");
        sb.AppendLine("  \"target\": \"StandaloneWindows64\",");
        sb.AppendLine("  \"outputPath\": " + Json(report == null ? null : report.summary.outputPath) + ",");
        sb.AppendLine("  \"executable\": " + Json(executable) + ",");
        sb.AppendLine("  \"totalSize\": " + (report == null ? 0L : report.summary.totalSize) + ",");
        sb.AppendLine("  \"totalTimeSeconds\": " + (report == null ? "0" : report.summary.totalTime.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)) + ",");
        sb.AppendLine("  \"totalErrors\": " + (report == null ? 0 : report.summary.totalErrors) + ",");
        sb.AppendLine("  \"totalWarnings\": " + (report == null ? 0 : report.summary.totalWarnings) + ",");
        sb.AppendLine("  \"buildStartedAt\": " + Json(report == null ? null : report.summary.buildStartedAt.ToString("o", CultureInfo.InvariantCulture)) + ",");
        sb.AppendLine("  \"buildEndedAt\": " + Json(report == null ? null : report.summary.buildEndedAt.ToString("o", CultureInfo.InvariantCulture)) + ",");
        sb.AppendLine("  \"sourceFingerprint\": " + Json(run.source == null ? null : run.source.fingerprint) + ",");
        sb.AppendLine("  \"packageSha256\": " + Json(run.package == null ? null : run.package.packageSha256) + ",");
        sb.AppendLine("  \"fileCount\": " + (run.package == null ? 0 : run.package.files.Count) + ",");
        sb.AppendLine("  \"totalBytes\": " + (run.package == null ? 0L : run.package.totalBytes) + ",");
        sb.AppendLine("  \"exception\": " + Json(run.exception));
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(run.root, BuildReportFile), sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteFileShaReport(RunState run, string windowsDir, string executable)
    {
        PackageFacts package = run.package;
        string executableRelative = executable.Substring(windowsDir.Length)
            .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Replace('\\', '/');
        string executableHash = null;
        foreach (PackageFileRow row in package.files)
            if (string.Equals(row.path, executableRelative, StringComparison.Ordinal))
            {
                executableHash = "sha256:" + row.sha256Hex;
                break;
            }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": \"M3-D3-file-sha256\",");
        sb.AppendLine("  \"algorithm\": \"SHA256\",");
        sb.AppendLine("  \"root\": " + Json(windowsDir) + ",");
        sb.AppendLine("  \"executable\": " + Json(executable) + ",");
        sb.AppendLine("  \"executableSha256\": " + Json(executableHash) + ",");
        sb.AppendLine("  \"fileCount\": " + package.files.Count + ",");
        sb.AppendLine("  \"totalBytes\": " + package.totalBytes + ",");
        sb.AppendLine("  \"packageSha256\": " + Json(package.packageSha256) + ",");
        sb.AppendLine("  \"files\": [");
        for (int i = 0; i < package.files.Count; i++)
        {
            PackageFileRow row = package.files[i];
            sb.Append("    { \"path\": " + Json(row.path)
                + ", \"bytes\": " + row.bytes
                + ", \"sha256\": " + Json("sha256:" + row.sha256Hex) + " }");
            sb.AppendLine(i + 1 == package.files.Count ? "" : ",");
        }
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(run.root, FileShaReportFile), sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteSourceFingerprint(RunState run)
    {
        SourceFacts source = run.source;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": \"M3-D3-source-fingerprint\",");
        sb.AppendLine("  \"algorithm\": \"SHA256\",");
        sb.AppendLine("  \"format\": \"sha256 over sorted(relativePath + '\\n' + fileSha256Hex + '\\n')\",");
        sb.AppendLine("  \"scope\": \"M3Main + Assets/Scripts/**/*.cs + Assets/Editor/M3D3Build.cs + D1/A1/A2 configs + delivered formal asset sources\",");
        if (source == null)
        {
            sb.AppendLine("  \"status\": \"NOT_COMPUTED\",");
            sb.AppendLine("  \"fingerprint\": null,");
            sb.AppendLine("  \"fileCount\": 0,");
            sb.AppendLine("  \"missingDeclared\": [],");
            sb.AppendLine("  \"files\": []");
        }
        else
        {
            sb.AppendLine("  \"status\": " + Json(source.missing.Count == 0 ? "COMPLETE" : "INCOMPLETE") + ",");
            sb.AppendLine("  \"fingerprint\": " + Json(source.fingerprint) + ",");
            sb.AppendLine("  \"fileCount\": " + source.files.Count + ",");
            sb.AppendLine("  \"missingDeclared\": [");
            for (int i = 0; i < source.missing.Count; i++)
            {
                sb.Append("    " + Json(source.missing[i]));
                sb.AppendLine(i + 1 == source.missing.Count ? "" : ",");
            }
            sb.AppendLine("  ],");
            sb.AppendLine("  \"files\": [");
            for (int i = 0; i < source.files.Count; i++)
            {
                SourceFileRow row = source.files[i];
                sb.Append("    { \"path\": " + Json(row.path)
                    + ", \"bytes\": " + row.bytes
                    + ", \"sha256\": " + Json("sha256:" + row.sha256Hex) + " }");
                sb.AppendLine(i + 1 == source.files.Count ? "" : ",");
            }
            sb.AppendLine("  ]");
        }
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(run.root, SourceFingerprintFile), sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteBuildManifest(RunState run, string executable)
    {
        BuildReport report = run.report;
        bool candidate = !run.internalFailure
            && run.status == "BUILT"
            && report != null
            && report.summary.result == BuildResult.Succeeded;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": " + Json(BuildKind) + ",");
        sb.AppendLine("  \"status\": " + Json(run.status) + ",");
        sb.AppendLine("  \"formalCandidate\": " + Bool(candidate) + ",");
        sb.AppendLine("  \"buildPlayerInvoked\": " + Bool(run.buildPlayerInvoked) + ",");
        sb.AppendLine("  \"internalFailure\": " + Bool(run.internalFailure) + ",");
        sb.AppendLine("  \"product\": " + Json(Application.productName) + ",");
        sb.AppendLine("  \"unityVersion\": " + Json(Application.unityVersion) + ",");
        sb.AppendLine("  \"startedAt\": " + Json(run.startedAt) + ",");
        sb.AppendLine("  \"evidenceDirectory\": " + Json(run.root) + ",");
        sb.AppendLine("  \"scene\": " + Json(ScenePath) + ",");
        sb.AppendLine("  \"scenes\": [ " + Json(ScenePath) + " ],");
        sb.AppendLine("  \"target\": \"StandaloneWindows64\",");
        sb.AppendLine("  \"executable\": " + Json(executable) + ",");
        sb.AppendLine("  \"gate\": {");
        sb.AppendLine("    \"status\": " + Json(run.gate == null ? "NOT_RUN" : run.gate.status) + ",");
        sb.AppendLine("    \"blocked\": " + (run.gate == null ? "true" : Bool(run.gate.Blocked)) + ",");
        sb.AppendLine("    \"manifestStatus\": " + Json(run.gate == null ? "NOT_RUN" : run.gate.manifestStatus) + ",");
        sb.AppendLine("    \"requiredAssetSlots\": " + M3AssetRequirements.All.Length + ",");
        sb.AppendLine("    \"assetRows\": " + (run.gate == null ? 0 : run.gate.assets.Count) + ",");
        sb.AppendLine("    \"assetAudit\": \"asset-audit.csv\",");
        sb.AppendLine("    \"gateReport\": \"m3-d1-checks.json\",");
        sb.AppendLine("    \"formalAssets\": \"formal-assets.json\"");
        sb.AppendLine("  },");
        sb.AppendLine("  \"a1\": {");
        sb.AppendLine("    \"status\": " + Json(run.a1.status) + ",");
        sb.AppendLine("    \"loaded\": " + Bool(run.a1.loaded) + ",");
        sb.AppendLine("    \"formalPageDelivered\": " + Bool(run.a1.formalPageDelivered) + ",");
        sb.AppendLine("    \"formalPagePath\": " + Json(run.a1.formalPagePath) + ",");
        sb.AppendLine("    \"previewsReady\": " + run.a1.previewsReady + ",");
        sb.AppendLine("    \"previewTotal\": " + M3SelectionAssets.AllPlayerIds.Length + ",");
        sb.AppendLine("    \"structureValidated\": " + Bool(run.a1.structureChecked) + ",");
        sb.AppendLine("    \"structurePassed\": " + Bool(run.a1.structurePassed) + ",");
        sb.AppendLine("    \"structureIssue\": " + Json(run.a1.structureIssue));
        sb.AppendLine("  },");
        sb.AppendLine("  \"a2\": {");
        sb.AppendLine("    \"status\": " + Json(run.a2.status) + ",");
        sb.AppendLine("    \"loaded\": " + Bool(run.a2.loaded) + ",");
        sb.AppendLine("    \"formalPageDelivered\": " + Bool(run.a2.formalPageDelivered) + ",");
        sb.AppendLine("    \"formalPagePath\": " + Json(run.a2.formalPagePath) + ",");
        sb.AppendLine("    \"validateFormalPagePassed\": " + Bool(run.a2.validatePassed));
        sb.AppendLine("  },");
        sb.AppendLine("  \"sourceFingerprint\": " + Json(run.source == null ? null : run.source.fingerprint) + ",");
        sb.AppendLine("  \"sourceFileCount\": " + (run.source == null ? 0 : run.source.files.Count) + ",");
        sb.AppendLine("  \"build\": {");
        sb.AppendLine("    \"invoked\": " + Bool(run.buildPlayerInvoked) + ",");
        sb.AppendLine("    \"result\": " + Json(report == null ? (run.buildPlayerInvoked ? "EXCEPTION" : "NOT_INVOKED") : report.summary.result.ToString()) + ",");
        sb.AppendLine("    \"totalSize\": " + (report == null ? 0L : report.summary.totalSize) + ",");
        sb.AppendLine("    \"totalTimeSeconds\": " + (report == null ? "0" : report.summary.totalTime.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)) + ",");
        sb.AppendLine("    \"totalErrors\": " + (report == null ? 0 : report.summary.totalErrors) + ",");
        sb.AppendLine("    \"totalWarnings\": " + (report == null ? 0 : report.summary.totalWarnings) + ",");
        sb.AppendLine("    \"fileCount\": " + (run.package == null ? 0 : run.package.files.Count) + ",");
        sb.AppendLine("    \"totalBytes\": " + (run.package == null ? 0L : run.package.totalBytes) + ",");
        sb.AppendLine("    \"packageSha256\": " + Json(run.package == null ? null : run.package.packageSha256));
        sb.AppendLine("  },");
        sb.AppendLine("  \"reports\": {");
        sb.AppendLine("    \"blocked\": \"" + BlockedReportFile + "\",");
        sb.AppendLine("    \"build\": \"" + BuildReportFile + "\",");
        sb.AppendLine("    \"fileSha256\": \"" + FileShaReportFile + "\",");
        sb.AppendLine("    \"sourceFingerprint\": \"" + SourceFingerprintFile + "\"");
        sb.AppendLine("  },");
        sb.AppendLine("  \"exception\": " + Json(run.exception) + ",");
        AppendIssues(sb, run.issues, true);
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(run.root, BuildManifestFile), sb.ToString(), new UTF8Encoding(false));
    }

    static void AppendIssues(StringBuilder sb, List<BuildIssue> issues, bool last)
    {
        sb.AppendLine("  \"issueCount\": " + issues.Count + ",");
        sb.AppendLine("  \"issues\": [");
        for (int i = 0; i < issues.Count; i++)
        {
            BuildIssue issue = issues[i];
            sb.Append("    { \"source\": " + Json(issue.source)
                + ", \"code\": " + Json(issue.code)
                + ", \"assetId\": " + Json(issue.assetId)
                + ", \"message\": " + Json(issue.message) + " }");
            sb.AppendLine(i + 1 == issues.Count ? "" : ",");
        }
        sb.AppendLine(last ? "  ]" : "  ],");
    }

    static string Bool(bool value)
    {
        return value ? "true" : "false";
    }

    static void Finish(int exitCode)
    {
        if (Application.isBatchMode) EditorApplication.Exit(exitCode);
    }

    static string Json(string value)
    {
        if (value == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
