using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ADR-001 · S1 —— 建 <c>Assets/Resources/UI/</c> 的 Canvas / EventSystem / Button / ButtonAnim.controller。
/// 全部用编辑器 API 生成，可在 batchmode 下重复执行（幂等：已存在则覆盖）。
/// 用法：<c>Unity.exe -batchmode -quit -projectPath ... -executeMethod S1UiBuilder.Build</c>
/// </summary>
public static class S1UiBuilder
{
    public const string UiDir = "Assets/Resources/UI";
    public const string AnimDir = UiDir + "/Anim";
    public const string WhitePath = UiDir + "/White.png";
    public const string ControllerPath = UiDir + "/ButtonAnim.controller";
    public const string ButtonPath = UiDir + "/Button.prefab";
    public const string CanvasPath = UiDir + "/Canvas.prefab";
    public const string EventSystemPath = UiDir + "/EventSystem.prefab";

    /// <summary>ADR §2 约束 1：参考分辨率固定 1440×900，Match Mode = Expand。</summary>
    public static readonly Vector2 ReferenceResolution = new Vector2(1440f, 900f);

    /// <summary>五触发器名，顺序与 <see cref="AnimationTriggers"/> 一致。</summary>
    public static readonly string[] Triggers = { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" };

    /// <summary>
    /// 五个状态的实测色。取自 <c>KitchenHud</c> 的 green / accent / muted，再按 Linear 空间提亮，
    /// 使 Normal→Highlighted→Pressed 三档在肉眼上明确可分（M-05）。
    /// </summary>
    public static readonly Dictionary<string, Color> StateColors = new Dictionary<string, Color>
    {
        { "Normal",      new Color(0.31f, 0.49f, 0.38f, 1.00f) },
        { "Highlighted", new Color(0.42f, 0.63f, 0.49f, 1.00f) },
        { "Pressed",     new Color(0.20f, 0.33f, 0.25f, 1.00f) },
        { "Selected",    new Color(0.83f, 0.47f, 0.24f, 1.00f) },
        { "Disabled",    new Color(0.55f, 0.56f, 0.52f, 0.60f) },
    };

    static readonly StringBuilder Log = new StringBuilder();

    [MenuItem("Meow Kitchen/M3 · Build S1 UI prefabs")]
    public static void BuildMenu() => Build();

    public static void Build()
    {
        bool ok = false;
        try { ok = Run(); }
        catch (Exception e) { Log.AppendLine("EXCEPTION: " + e); }
        finally
        {
            WriteLog();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        Debug.Log("M3_S1_BUILD_" + (ok ? "PASS" : "FAIL"));
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Run()
    {
        Log.AppendLine("Unity: " + Application.unityVersion);
        Log.AppendLine("UI dir: " + UiDir);

        Directory.CreateDirectory(UiDir);
        Directory.CreateDirectory(AnimDir);
        AssetDatabase.Refresh();

        var white = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
        if (white == null) { Log.AppendLine("FAIL: 找不到 " + WhitePath); return false; }

        BuildController();
        BuildButton(white);
        BuildCanvas();
        BuildEventSystem();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Log.AppendLine("OK: 四个资产已写入");
        return true;
    }

    // ---------------------------------------------------------------- controller

    static void BuildController()
    {
        AssetDatabase.DeleteAsset(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;

        // CreateAnimatorControllerAtPath 可能留下默认状态，清干净
        foreach (var s in sm.states) sm.RemoveState(s.state);
        foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);

        AnimatorState first = null;
        foreach (var name in Triggers)
        {
            var clip = BuildClip(name);
            controller.AddParameter(name, AnimatorControllerParameterType.Trigger);

            var state = sm.AddState(name, new Vector3(0f, 260f - Array.IndexOf(Triggers, name) * 70f, 0f));
            state.motion = clip;
            state.writeDefaultValues = false;
            if (first == null) first = state;

            var tr = sm.AddAnyStateTransition(state);
            tr.hasExitTime = false;
            tr.duration = 0f;
            tr.canTransitionToSelf = false;
            tr.AddCondition(AnimatorConditionMode.If, 0f, name);
        }
        sm.defaultState = first;

        EditorUtility.SetDirty(controller);
        Log.AppendLine("controller: " + ControllerPath + " 参数=" + controller.parameters.Length + " 状态=" + sm.states.Length);
    }

    static AnimationClip BuildClip(string stateName)
    {
        string path = AnimDir + "/Button" + stateName + ".anim";
        AssetDatabase.DeleteAsset(path);

        var color = StateColors[stateName];
        var clip = new AnimationClip { name = "Button" + stateName, frameRate = 60f };

        // Unity 把 Color 动画拆成 m_Color.r/.g/.b/.a 四条曲线
        SetColorCurve(clip, "m_Color.r", color.r);
        SetColorCurve(clip, "m_Color.g", color.g);
        SetColorCurve(clip, "m_Color.b", color.b);
        SetColorCurve(clip, "m_Color.a", color.a);

        AssetDatabase.CreateAsset(clip, path);
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }

    static void SetColorCurve(AnimationClip clip, string property, float value)
    {
        // Image 与 Animator 同一个 GameObject，所以 path 为空
        var binding = new EditorCurveBinding
        {
            path = string.Empty,
            type = typeof(Image),
            propertyName = property,
        };
        var curve = new AnimationCurve(new Keyframe(0f, value), new Keyframe(1f / 60f, value));
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    // ------------------------------------------------------------------- button

    static void BuildButton(Sprite white)
    {
        AssetDatabase.DeleteAsset(ButtonPath);

        var root = new GameObject("Button", typeof(RectTransform));
        try
        {
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(350f, 47f);      // 与 IMGUI「开始营业」同尺寸
            rt.anchoredPosition = Vector2.zero;

            var image = root.AddComponent<Image>();
            image.sprite = white;
            image.type = Image.Type.Sliced;
            image.color = StateColors["Normal"];
            image.raycastTarget = true;

            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;

            var button = root.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.Animation   // ADR §2 约束 2
            ;
            button.interactable = true;

            // 标签：字体留空，运行时由 KitchenWorld.chineseFont 赋值（ADR §5.4，不烘中文进贴图）
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(root.transform, false);
            var labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(8f, 2f);
            labelRt.offsetMax = new Vector2(-8f, -2f);
            var text = labelGo.AddComponent<Text>();
            text.text = "按钮";
            text.font = null;
            text.fontSize = 18;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.99f, 0.97f, 0.90f);
            text.raycastTarget = false;                 // 只让背景 Image 参与命中
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;

            SetLayerRecursive(root, LayerMask.NameToLayer("UI"));
            PrefabUtility.SaveAsPrefabAsset(root, ButtonPath);
            Log.AppendLine("button: " + ButtonPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    // ------------------------------------------------------------------- canvas

    static void BuildCanvas()
    {
        AssetDatabase.DeleteAsset(CanvasPath);

        var root = new GameObject("Canvas", typeof(RectTransform));
        try
        {
            // 根 Canvas 的 RectTransform 在编辑器里不参与渲染循环，AddComponent<Canvas> 会把它写成
            // scale(0,0,0)/size(0,0)，prefab 存盘时就是这个坏值。显式写回，避免子物体被 0 缩放压扁。
            var rect = root.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = ReferenceResolution;

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;   // I-25
            canvas.pixelPerfect = false;
            canvas.sortingOrder = 0;

            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;  // I-48
            scaler.referenceResolution = ReferenceResolution;                 // I-48
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;      // I-48
            scaler.referencePixelsPerUnit = 100f;

            root.AddComponent<GraphicRaycaster>();

            SetLayerRecursive(root, LayerMask.NameToLayer("UI"));  // I-34
            PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            Log.AppendLine("canvas: " + CanvasPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    // -------------------------------------------------------------- event system

    static void BuildEventSystem()
    {
        AssetDatabase.DeleteAsset(EventSystemPath);

        var root = new GameObject("EventSystem", typeof(RectTransform));
        try
        {
            root.AddComponent<EventSystem>();

            var module = root.AddComponent<StandaloneInputModule>();
            // I-38（修订）：Input.GetButtonDown("") 会抛异常，所以 cancelButton 保持默认 "Cancel"，
            // 改为在 ProjectSettings/InputManager.asset 里清空 Cancel 轴的按键绑定。
            module.cancelButton = "Cancel";
            module.submitButton = "Submit";
            module.horizontalAxis = "Horizontal";
            module.verticalAxis = "Vertical";

            SetLayerRecursive(root, LayerMask.NameToLayer("UI"));  // I-34
            PrefabUtility.SaveAsPrefabAsset(root, EventSystemPath);
            Log.AppendLine("event system: " + EventSystemPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    // -------------------------------------------------------------------- utils

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (layer < 0) return;
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    static void WriteLog()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S1"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "s1-build.txt"), Log.ToString(), new UTF8Encoding(false));
    }
}
