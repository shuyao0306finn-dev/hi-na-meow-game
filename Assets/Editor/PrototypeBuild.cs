using System;
using System.IO;
using MeowKitchen;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PrototypeBuild
{
    const string ScenePath="Assets/Scenes/FirstOrder.unity";
    static string Output => Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/厨房整合试玩"));
    [MenuItem("Meow Kitchen/Prepare First Order")]
    public static void Prepare()
    {
        // Keep the runtime-created surfaces' shader in standalone builds.
        if(!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/KitchenSurface.mat")) {
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.CreateAsset(new Material(Shader.Find("Standard")),"Assets/Resources/KitchenSurface.mat");
        }
        var checks=KitchenChecks.Run();
        Directory.CreateDirectory(Path.Combine(Output,"验证记录"));
        File.WriteAllText(Path.Combine(Output,"验证记录/规则检查.txt"),"PASS\n"+string.Join("\n",checks));
        PlayerSettings.companyName="HiNaMeow"; PlayerSettings.productName="Meow Kitchen - Integrated Kitchen Preview"; PlayerSettings.bundleVersion="0.2.4-integrated.1";
        PlayerSettings.defaultScreenWidth=1440; PlayerSettings.defaultScreenHeight=900; PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.resizableWindow=true; PlayerSettings.runInBackground=true; PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.SplashScreen.show=false;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{UnityEngine.Rendering.GraphicsDeviceType.Direct3D11});
        EditorSettings.serializationMode=SerializationMode.ForceText;
        // FirstOrder now contains inspectable art and station bindings. Rebuilding
        // the preview must preserve the owner's scene edits and binding sizes.
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        if(!UnityEngine.Object.FindObjectOfType<KitchenGame>()) {
            var root=new GameObject("First order · runtime kitchen"); root.AddComponent<KitchenGame>();
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets(); Debug.Log("PROTOTYPE_PREPARED: "+checks.Length+" checks passed");
    }
    [MenuItem("Meow Kitchen/Build Windows Preview")]
    public static void BuildWindows()
    {
        Prepare(); Directory.CreateDirectory(Path.Combine(Output,"Windows"));
        BuildReport report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=Path.Combine(Output,"Windows/MeowKitchen.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
        File.WriteAllText(Path.Combine(Output,"验证记录/构建检查.txt"),report.summary.result+"\nBytes: "+report.summary.totalSize+"\nTime: "+report.summary.totalTime);
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Windows build failed: "+report.summary.result);
        Debug.Log("PROTOTYPE_BUILD_PASS "+report.summary.totalSize);
    }
    public static void StartPlaySmoke()
    {
        Prepare(); SessionState.SetBool("MeowKitchen.PlaySmoke",true); SessionState.SetBool("MeowKitchen.SmokeFinished",false);
        EditorApplication.playModeStateChanged-=OnPlayState;
        EditorApplication.playModeStateChanged+=OnPlayState;
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void RestoreSmokeHook() { EditorApplication.playModeStateChanged-=OnPlayState; EditorApplication.playModeStateChanged+=OnPlayState; }
    static void OnPlayState(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetBool("MeowKitchen.PlaySmoke",false) && SessionState.GetBool("MeowKitchen.SmokeFinished",false)) {
            SessionState.SetBool("MeowKitchen.PlaySmoke",false);
            EditorApplication.Exit(SessionState.GetBool("MeowKitchen.SmokePassed",false)?0:1);
        }
    }
    public static void PlayInteractive()
    {
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.ExecuteMenuItem("Window/General/Game"); EditorApplication.EnterPlaymode();
    }
}

