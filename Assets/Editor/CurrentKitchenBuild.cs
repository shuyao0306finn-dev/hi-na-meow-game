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
        var rankings = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/RankingsPage.prefab");
        var rankingPage = rankings ? rankings.GetComponent<NiniUI.RankingsPullTabs.RankingsPage>() : null;
        if (!rankingPage || !rankingPage.catalog || !rankingPage.catalog.font || !rankingPage.catalog.shell || rankingPage.catalog.shops.Count != 10)
            throw new InvalidOperationException("Competition ranking page or its catalog bindings are incomplete.");
        var reviews = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/ReviewsPage.prefab");
        var reviewsPage = reviews ? reviews.GetComponent<NiniUI.Reviews.ReviewsPage>() : null;
        if (!reviewsPage || !reviewsPage.catalog || !reviewsPage.catalog.font || !reviewsPage.catalog.shell || reviewsPage.catalog.customers.Count != 3)
            throw new InvalidOperationException("Mailbox page or its customer bindings are incomplete.");
        Debug.Log("CURRENT_KITCHEN_SYNC_BINDINGS_PASS");
        var pause=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/PauseMenuPage.prefab");
        if(!pause||!pause.GetComponent<NiniUI.PauseMenu.PauseMenuPage>())
            throw new InvalidOperationException("Delivered pause page is missing.");
        if(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Pause.prefab"))
            throw new InvalidOperationException("Legacy generated pause asset must be removed.");
        var timer=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/BakingTimerView.prefab");
        if(!timer||!timer.GetComponent<NiniUI.BakingTimer.BakingTimerView>()||!Mathf.Approximately(game.settings.bakingStageSeconds,NiniUI.BakingTimer.BakingTiming.StageSeconds))
            throw new InvalidOperationException("Delivered baking timer requires real five-second pan stages.");
        var newItems=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/NewItemsPage.prefab");
        var newPage=newItems?newItems.GetComponent<NiniUI.NewItems.NewItemsPage>():null;
        if(!newPage||!newPage.cardPrefab||!newPage.catalog)throw new InvalidOperationException("New items page bindings missing.");
        newPage.catalog.Validate();
        var processing=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/ProcessingProgressView.prefab");
        var ordering=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/OrderingPage.prefab");
        var orderingPage=ordering?ordering.GetComponent<NiniUI.Ordering.OrderingPage>():null;
        if(!orderingPage||!orderingPage.catalog||!orderingPage.rowPrefab||orderingPage.catalog.ingredients.Count!=7||!Resources.Load<Sprite>("UI/StartButtons/Recipe"))
            throw new InvalidOperationException("Ordering or start recipe button assets are incomplete.");
        var progress=processing?processing.GetComponent<NiniUI.ProcessingProgress.ProcessingProgressView>():null;
        if(!progress||!progress.track||!progress.catHead||!progress.content||!progress.track.paperAtlas)
            throw new InvalidOperationException("Delivered processing progress bindings missing.");
    }
}
