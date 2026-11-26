using System;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Isolated preview of the three handoff templates, without production scene edits.</summary>
public static class M3UiScreensPreviewAssets
{
    public const string ScenePath = "Assets/Scenes/M3UiScreensPreview.unity";

    public static void Generate()
    {
        GameObject main = M3MainMenuUiScaffold.CreateOrLoad();
        GameObject settings = M3SettingsUiScaffold.CreateOrLoad();
        GameObject tablet = M3TabletUiScaffold.CreateOrLoad();
        if (main == null || settings == null || tablet == null)
            throw new InvalidOperationException("Three UI templates must be importable before preview generation.");
        if (File.Exists(ScenePath)) return;
        Scene previous = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(previous.path))
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Save the current scene before generating the UI preview.");
            previous = EditorSceneManager.OpenScene("Assets/Scenes/M3Main.unity");
        }
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var go = new GameObject("M3 UI Screens Preview", typeof(M3UiScreensPreview));
            SceneManager.MoveGameObjectToScene(go, scene);
            var serialized = new SerializedObject(go.GetComponent<M3UiScreensPreview>());
            serialized.FindProperty("mainMenuPrefab").objectReferenceValue = main;
            serialized.FindProperty("settingsPrefab").objectReferenceValue = settings;
            serialized.FindProperty("tabletPrefab").objectReferenceValue = tablet;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("UI screens preview scene save failed.");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Meow Kitchen/M3 接入/UI 预制体/打开主菜单设置平板预览", false, 4)]
    public static void OpenPreview()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Generate();
        EditorSceneManager.OpenScene(ScenePath);
    }

    public static void BuildWindowsPreview()
    {
        Generate();
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-evidence-dir");
        if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("-evidence-dir required");
        string output = Path.GetFullPath(args[index + 1]);
        string executable = Path.Combine(output, "Windows", "M3UiScreensPreview.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(executable));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath }, locationPathName = executable,
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
        });
        File.WriteAllText(Path.Combine(output, "build.txt"), report.summary.result + " bytes=" + report.summary.totalSize);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new InvalidOperationException("UI screens preview build failed: " + report.summary.result);
        Debug.Log("M3_UI_SCREENS_BUILD_PASS " + executable);
    }
}
