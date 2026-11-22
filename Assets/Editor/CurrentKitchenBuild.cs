using System;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CurrentKitchenBuild
{
    const string ScenePath = "Assets/Scenes/FirstOrder.unity";

    [MenuItem("Tools/Meow Kitchen/Build Current Playtest")]
    public static void Run()
    {
        ValidateForSync();
        string output = Path.GetFullPath(Path.Combine(Application.dataPath,
            "../../outputs/厨房试玩/Windows/MeowKitchen.exe"));
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-playtest-output");
        if (index >= 0 && index + 1 < args.Length) output = Path.GetFullPath(args[index + 1]);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { ScenePath }, locationPathName = output,
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Current kitchen build: " + report.summary.result);
        Debug.Log("CURRENT_KITCHEN_BUILD_PASS " + output);
    }

    public static void ValidateForSync()
    {
        // Read the existing approved scene; never regenerate or save over its bindings.
        EditorSceneManager.OpenScene(ScenePath);
        var game = UnityEngine.Object.FindObjectOfType<KitchenGame>();
        if (!game || game.openingUiAssets == null || !game.openingUiAssets.IsComplete ||
            !game.openingUiAssets.tabletDesktop || !game.openingUiAssets.cookingHud)
            throw new InvalidOperationException("Current playtest UI bindings are incomplete.");
        if (!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/PanWorkEffects.prefab"))
            throw new InvalidOperationException("Processing effect prefab is missing.");
        Debug.Log("CURRENT_KITCHEN_SYNC_BINDINGS_PASS");
    }
}
