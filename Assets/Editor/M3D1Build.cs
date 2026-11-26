using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// M3-D1 的正式场景与构建入口。正式、诊断、旧模式回归三条路径互不覆盖。
/// 本文件不生成正式美术，不调用 PrototypeBuild.Prepare，不改 EditorBuildSettings。
/// </summary>
public static class M3D1Build
{
    public const string ScenePath = M3D1Checks.M3MainScenePath;
    public const string FirstOrderScenePath = M3D1Checks.FirstOrderScenePath;

    [MenuItem("Meow Kitchen/M3-D1/Prepare Formal Scene")]
    public static void PrepareScene()
    {
        string absolute = ToAbsolute(ScenePath);
        if (File.Exists(absolute) || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            KitchenGame[] games = FindGames(scene);
            if (games.Length != 1)
                throw new InvalidOperationException("M3Main contract requires exactly one KitchenGame; found " + games.Length + ".");
            KitchenGame game = games[0];
            bool changed = false;
            if (!game.formalWorld) { game.formalWorld = true; changed = true; }
            if (!game.economyMode) { game.economyMode = true; changed = true; }
            if (changed)
            {
                EditorUtility.SetDirty(game);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("M3_D1_PREPARE_EXISTING flags=" + game.formalWorld + "/" + game.economyMode + " changed=" + changed);
            return;
        }

        EnsureCanReplaceActiveScene();
        Directory.CreateDirectory(Path.GetDirectoryName(absolute));
        Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject root = new GameObject("M3 Main · formal world");
        KitchenGame kitchenGame = root.AddComponent<KitchenGame>();
        kitchenGame.formalWorld = true;
        kitchenGame.economyMode = true;
        if (!EditorSceneManager.SaveScene(newScene, ScenePath))
            throw new InvalidOperationException("Failed to save " + ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeGameObject = root;
        Debug.Log("M3_D1_PREPARE_CREATED " + ScenePath + " flags=true/true");
    }

    [MenuItem("Meow Kitchen/M3-D1/Build Formal Windows")]
    public static void BuildWindows()
    {
        string root = OutputRoot;
        Directory.CreateDirectory(root);
        M3D1Checks.GateResult gate = M3D1Checks.EvaluateBuildGate(root);
        if (gate.Blocked)
        {
            WriteBlockedReport(root, gate, "formal");
            Debug.LogError("M3_D1_BUILD_BLOCKED status=BLOCKED issues=" + gate.issues.Count + " V1/V2/V4=NOT_EXECUTED -> " + root);
            Finish(2);
            return;
        }

        string windowsDir = Path.Combine(root, "Windows");
        Directory.CreateDirectory(windowsDir);
        string exe = Path.Combine(windowsDir, "MeowKitchen.exe");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        WriteBuildReport(root, gate, report, exe, "formal");
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("M3_D1_FORMAL_BUILD_FAILED " + report.summary.result);
            Finish(2);
            return;
        }
        Debug.Log("M3_D1_FORMAL_BUILD_PASS bytes=" + report.summary.totalSize + " -> " + exe);
        Finish(0);
    }

    [MenuItem("Meow Kitchen/M3-D1/Build Blocked Diagnostic")]
    public static void BuildBlockedDiagnostic()
    {
        string root = Path.Combine(OutputRoot, "Diagnostic");
        Directory.CreateDirectory(root);
        M3D1Checks.GateResult gate = M3D1Checks.EvaluateBuildGate(root);
        WriteBlockedReport(root, gate, "d1-gate-diagnostic");
        string exe = Path.Combine(root, "MeowKitchen.exe");

        try
        {
            // 诊断只使用真实入口场景。已有场景时仅修 flags，不重建 root/美术；
            // 首次缺失时由 PrepareScene 创建唯一的 KitchenGame 入口。
            PrepareScene();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            WriteBuildReport(root, gate, report, exe, "d1-gate-diagnostic");
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("M3_D1_DIAGNOSTIC_BUILD_FAILED " + report.summary.result);
                Finish(2);
                return;
            }
            Debug.Log("M3_D1_DIAGNOSTIC_BUILD_PASS formalCandidate=false gate=" + gate.status + " -> " + exe);
            Finish(0);
        }
        catch (Exception error)
        {
            WriteDiagnosticException(root, error);
            Debug.LogError("M3_D1_DIAGNOSTIC_EXCEPTION " + error);
            Finish(2);
        }
    }

    [MenuItem("Meow Kitchen/M3-D1/Build Regression Windows")]
    public static void BuildRegressionWindows()
    {
        string root = Path.Combine(OutputRoot, "Regression");
        Directory.CreateDirectory(root);
        if (!File.Exists(ToAbsolute(FirstOrderScenePath)))
        {
            File.WriteAllText(Path.Combine(root, "blocked-report.json"),
                "{\n  \"status\": \"BLOCKED\",\n  \"reason\": \"FIRST_ORDER_SCENE_MISSING\",\n  \"formalCandidate\": false\n}\n",
                new UTF8Encoding(false));
            Finish(2);
            return;
        }

        string windowsDir = Path.Combine(root, "Windows");
        Directory.CreateDirectory(windowsDir);
        string exe = Path.Combine(windowsDir, "MeowKitchen.exe");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { FirstOrderScenePath },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        WriteRegressionReport(root, report, exe);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("M3_D1_REGRESSION_BUILD_FAILED " + report.summary.result);
            Finish(2);
            return;
        }
        Debug.Log("M3_D1_REGRESSION_BUILD_PASS bytes=" + report.summary.totalSize + " formal=false -> " + exe);
        Finish(0);
    }

    static string OutputRoot
    {
        get
        {
            string custom = ArgValue("-evidence-dir");
            if (!string.IsNullOrEmpty(custom)) return Path.GetFullPath(custom);
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-D1"));
        }
    }

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static void EnsureCanReplaceActiveScene()
    {
        if (Application.isBatchMode) return;
        Scene active = SceneManager.GetActiveScene();
        if (!active.isDirty) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            throw new OperationCanceledException("M3Main scene creation cancelled because the active scene has unsaved changes.");
    }

    static KitchenGame[] FindGames(Scene scene)
    {
        KitchenGame[] all = UnityEngine.Object.FindObjectsOfType<KitchenGame>();
        List<KitchenGame> result = new List<KitchenGame>();
        foreach (KitchenGame game in all)
            if (game != null && game.gameObject.scene == scene) result.Add(game);
        return result.ToArray();
    }

    static void WriteBlockedReport(string root, M3D1Checks.GateResult gate, string kind)
    {
        Directory.CreateDirectory(root);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"status\": \"BLOCKED\",");
        sb.AppendLine("  \"kind\": " + Json(kind) + ",");
        sb.AppendLine("  \"formalCandidate\": false,");
        sb.AppendLine("  \"buildPlayerInvoked\": " + (kind == "formal" ? "false" : "true") + ",");
        sb.AppendLine("  \"v1\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v2\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v4\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"issueCount\": " + gate.issues.Count + ",");
        sb.AppendLine("  \"issues\": [");
        for (int i = 0; i < gate.issues.Count; i++)
        {
            M3D1Checks.CheckIssue issue = gate.issues[i];
            sb.Append("    { \"code\": " + Json(issue.code) + ", \"assetId\": " + Json(issue.assetId) + ", \"message\": " + Json(issue.message) + " }");
            sb.AppendLine(i + 1 == gate.issues.Count ? "" : ",");
        }
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(root, kind == "formal" ? "blocked-report.json" : "diagnostic-gate.json"),
            sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteBuildReport(string root, M3D1Checks.GateResult gate, BuildReport report, string executable, string kind)
    {
        Directory.CreateDirectory(root);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": " + Json(kind) + ",");
        sb.AppendLine("  \"formalCandidate\": " + (kind == "formal" ? "true" : "false") + ",");
        sb.AppendLine("  \"product\": " + Json(kind == "d1-gate-diagnostic" ? "M3-D1 Gate Diagnostic" : PlayerSettings.productName) + ",");
        sb.AppendLine("  \"playerProductName\": " + Json(PlayerSettings.productName) + ",");
        sb.AppendLine("  \"path\": " + Json(executable) + ",");
        sb.AppendLine("  \"scene\": " + Json(ScenePath) + ",");
        sb.AppendLine("  \"result\": " + Json(report.summary.result.ToString()) + ",");
        sb.AppendLine("  \"totalSize\": " + report.summary.totalSize + ",");
        sb.AppendLine("  \"totalTime\": " + Json(report.summary.totalTime.ToString()) + ",");
        sb.AppendLine("  \"gateStatus\": " + Json(gate.status) + ",");
        sb.AppendLine("  \"v1\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v2\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v4\": \"NOT_EXECUTED\"");
        sb.AppendLine("}");
        string name = kind == "formal" ? "build-report.json" : "diagnostic-build-report.json";
        File.WriteAllText(Path.Combine(root, name), sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteRegressionReport(string root, BuildReport report, string executable)
    {
        Directory.CreateDirectory(root);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"kind\": \"legacy-regression\",");
        sb.AppendLine("  \"formalCandidate\": false,");
        sb.AppendLine("  \"scene\": " + Json(FirstOrderScenePath) + ",");
        sb.AppendLine("  \"executable\": " + Json(executable) + ",");
        sb.AppendLine("  \"result\": " + Json(report.summary.result.ToString()) + ",");
        sb.AppendLine("  \"totalSize\": " + report.summary.totalSize);
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(root, "regression-build-report.json"), sb.ToString(), new UTF8Encoding(false));
    }

    static void WriteDiagnosticException(string root, Exception error)
    {
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "diagnostic-exception.txt"),
                "M3_FORMAL_BLOCKED\nDIAGNOSTIC_BUILD_EXCEPTION\n" + error,
                new UTF8Encoding(false));
        }
        catch { }
    }

    static void Finish(int exitCode)
    {
        if (Application.isBatchMode) EditorApplication.Exit(exitCode);
    }

    static string ToAbsolute(string assetPath)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath.Replace('/', Path.DirectorySeparatorChar)));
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
