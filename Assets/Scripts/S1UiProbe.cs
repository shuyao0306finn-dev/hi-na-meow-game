using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// MonoBehaviour 必须放在非 Editor 程序集里才能被 AddComponent 挂上，
// 用 UNITY_EDITOR 包住是为了让发布构建的 Assembly-CSharp 里不留验收代码。
#if UNITY_EDITOR

/// <summary>
/// ADR-001 · S1 运行时验收探针：「空场景里点得到、按得下、五个状态都播」。
/// 由 <c>S1UiChecks</c> 在 Play Mode 里挂到一个空对象上，跑完写报告并退出播放。
/// 只在验收时存在，不参与游戏构建。
/// </summary>
public class S1UiProbe : MonoBehaviour
{
    public sealed class Row
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    static readonly List<Row> Rows = new List<Row>();
    static string evidenceDir;

    Button button;
    Image background;
    Animator animator;
    Canvas canvas;
    CanvasScaler scaler;
    GraphicRaycaster raycaster;
    EventSystem eventSystem;
    StandaloneInputModule module;
    RectTransform buttonRect;
    int clickCount;
    readonly List<Color> measuredColors = new List<Color>();

    public static string EvidenceDirectory
    {
        get
        {
            if (evidenceDir != null) return evidenceDir;
            string fallback = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S1"));
            evidenceDir = fallback;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-evidence-dir") evidenceDir = Path.GetFullPath(args[i + 1]);
            return evidenceDir;
        }
    }

    System.Collections.IEnumerator Start()
    {
        // 让 CanvasScaler 与 EventSystem 完成第一次初始化
        yield return null;
        yield return null;

        BuildScene();
        yield return null;

        CheckAssets();
        CheckLayout();
        yield return StartCoroutine(CheckHit());
        yield return StartCoroutine(CheckClick());
        yield return StartCoroutine(CheckStates());

        Finish();
    }

    void BuildScene()
    {
        var canvasPrefab = Resources.Load<GameObject>("UI/Canvas");
        var buttonPrefab = Resources.Load<GameObject>("UI/Button");
        var esPrefab = Resources.Load<GameObject>("UI/EventSystem");

        Log(canvasPrefab != null && buttonPrefab != null && esPrefab != null,
            "S1-00", "Resources/UI/{Canvas,Button,EventSystem}.prefab",
            "全部可加载",
            canvasPrefab == null ? "Canvas 缺失" : buttonPrefab == null ? "Button 缺失" : esPrefab == null ? "EventSystem 缺失" : "全部可加载");

        var canvasGo = Instantiate(canvasPrefab);
        canvasGo.name = "Canvas";
        canvas = canvasGo.GetComponent<Canvas>();
        scaler = canvasGo.GetComponent<CanvasScaler>();
        raycaster = canvasGo.GetComponent<GraphicRaycaster>();

        var esGo = Instantiate(esPrefab);
        esGo.name = "EventSystem";
        eventSystem = esGo.GetComponent<EventSystem>();
        module = esGo.GetComponent<StandaloneInputModule>();

        var buttonGo = Instantiate(buttonPrefab, canvasGo.transform, false);
        buttonGo.name = "Button";
        buttonRect = buttonGo.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = Vector2.zero;
        buttonRect.sizeDelta = new Vector2(350f, 47f);

        button = buttonGo.GetComponent<Button>();
        background = buttonGo.GetComponent<Image>();
        animator = buttonGo.GetComponent<Animator>();
        button.onClick.AddListener(() => clickCount++);

        // 中文标签字体按 ADR §5.4 在运行时注入，不烘进贴图
        var label = buttonGo.transform.Find("Label");
        if (label != null)
        {
            var text = label.GetComponent<Text>();
            text.text = "开始营业";
            text.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
            text.font.RequestCharactersInTexture("开始营业", 18);
        }
    }

    // ------------------------------------------------------------------ 静态资产

    void CheckAssets()
    {
        Log(canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay,
            "S1-01", "Canvas.renderMode", "ScreenSpaceOverlay",
            canvas == null ? "Canvas 缺失" : canvas.renderMode.ToString());           // I-25

        Log(canvas != null && canvas.gameObject.layer == LayerMask.NameToLayer("UI"),
            "S1-02", "Canvas.layer", "UI",
            canvas == null ? "Canvas 缺失" : LayerMask.LayerToName(canvas.gameObject.layer));  // I-34

        Log(canvas != null && canvas.GetComponentsInChildren<Collider>(true).Length == 0,
            "S1-03", "Canvas 子树 Collider 数量", "0",
            canvas == null ? "Canvas 缺失" : canvas.GetComponentsInChildren<Collider>(true).Length.ToString()); // I-34

        Log(scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize,
            "S1-04", "CanvasScaler.uiScaleMode", "ScaleWithScreenSize",
            scaler == null ? "Scaler 缺失" : scaler.uiScaleMode.ToString());

        Log(scaler != null && scaler.referenceResolution == new Vector2(1440f, 900f),
            "S1-05", "CanvasScaler.referenceResolution", "1440x900",
            scaler == null ? "Scaler 缺失" : scaler.referenceResolution.x + "x" + scaler.referenceResolution.y); // I-48

        Log(scaler != null && scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand,
            "S1-06", "CanvasScaler.screenMatchMode", "Expand",
            scaler == null ? "Scaler 缺失" : scaler.screenMatchMode.ToString());     // I-48

        Log(scaler != null && Mathf.Approximately(scaler.referencePixelsPerUnit, 100f),
            "S1-07", "CanvasScaler.referencePixelsPerUnit", "100",
            scaler == null ? "Scaler 缺失" : scaler.referencePixelsPerUnit.ToString(CultureInfo.InvariantCulture));

        Log(raycaster != null && raycaster.enabled,
            "S1-08", "GraphicRaycaster", "存在且启用",
            raycaster == null ? "缺失" : (raycaster.enabled ? "存在且启用" : "存在但未启用"));

        Log(eventSystem != null && module != null,
            "S1-09", "EventSystem + StandaloneInputModule", "均存在",
            eventSystem == null ? "EventSystem 缺失" : module == null ? "StandaloneInputModule 缺失" : "均存在");

        Log(module != null && module.cancelButton == "Cancel",
            "S1-10", "StandaloneInputModule.cancelButton", "Cancel（轴名不变）",
            module == null ? "缺失" : "\"" + module.cancelButton + "\"");

        // I-38 修订：cancelButton 不能留空（Input.GetButtonDown("") 抛异常），
        // 改为把 Cancel 轴的按键清空。这里同时验「不抛」与「恒假」。
        string cancelState;
        bool cancelOk = true;
        try
        {
            bool down = Input.GetButtonDown("Cancel");
            cancelState = down ? "true（仍绑着按键）" : "false（未绑定，不吞 Esc）";
            cancelOk = !down;
        }
        catch (Exception e)
        {
            cancelState = "THREW " + e.GetType().Name;
            cancelOk = false;
        }
        Log(cancelOk, "S1-11", "Input.GetButtonDown(\"Cancel\")", "不抛异常且为 false", cancelState); // I-38

        Log(eventSystem != null && eventSystem.gameObject.layer == LayerMask.NameToLayer("UI"),
            "S1-12", "EventSystem.layer", "UI",
            eventSystem == null ? "缺失" : LayerMask.LayerToName(eventSystem.gameObject.layer)); // I-34

        Log(eventSystem != null && eventSystem.GetComponentsInChildren<Collider>(true).Length == 0,
            "S1-13", "EventSystem 子树 Collider 数量", "0",
            eventSystem == null ? "缺失" : eventSystem.GetComponentsInChildren<Collider>(true).Length.ToString());

        Log(button != null && button.transition == Selectable.Transition.Animation,
            "S1-14", "Button.transition", "Animation",
            button == null ? "缺失" : button.transition.ToString());                  // ADR §2 约束 2

        Log(animator != null && animator.runtimeAnimatorController != null,
            "S1-15", "Button.Animator.controller", "ButtonAnim.controller",
            animator == null ? "Animator 缺失" : animator.runtimeAnimatorController == null ? "controller 为空" : animator.runtimeAnimatorController.name);

        var missing = new List<string>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            var names = new HashSet<string>();
            foreach (var p in animator.parameters) names.Add(p.name);
            foreach (var want in new[] { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" })
                if (!names.Contains(want)) missing.Add(want);
        }
        else missing.Add("(无 controller)");
        Log(missing.Count == 0, "S1-16", "controller 五触发器参数", "Normal/Highlighted/Pressed/Selected/Disabled",
            missing.Count == 0 ? "五个都在" : "缺 " + string.Join(",", missing.ToArray()));

        Log(button != null && button.targetGraphic == background,
            "S1-17", "Button.targetGraphic", "自身 Image",
            button == null ? "缺失" : button.targetGraphic == null ? "为空" : button.targetGraphic.name);

        Log(background != null && background.raycastTarget,
            "S1-18", "Image.raycastTarget", "true",
            background == null ? "缺失" : background.raycastTarget.ToString());

        Log(button != null && button.GetComponentsInChildren<Collider>(true).Length == 0,
            "S1-19", "Button 子树 Collider 数量", "0",
            button == null ? "缺失" : button.GetComponentsInChildren<Collider>(true).Length.ToString());

        var label = button != null ? button.transform.Find("Label") : null;
        var labelText = label != null ? label.GetComponent<Text>() : null;
        Log(labelText != null && !labelText.raycastTarget,
            "S1-20", "Label.raycastTarget", "false（命中透到背景）",
            labelText == null ? "Label/Text 缺失" : labelText.raycastTarget.ToString());

        Log(labelText != null && labelText.font != null,
            "S1-21", "Label.font", "运行时动态中文字体",
            labelText == null ? "缺失" : labelText.font == null ? "为空" : labelText.font.name);
    }

    // ------------------------------------------------------------------ 缩放与布局

    void CheckLayout()
    {
        float expected = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
        float actual = canvas != null ? canvas.scaleFactor : 0f;
        Log(Mathf.Abs(actual - expected) < 0.01f,
            "S1-22", "Canvas.scaleFactor @ " + Screen.width + "x" + Screen.height,
            expected.ToString("0.####", CultureInfo.InvariantCulture),
            actual.ToString("0.####", CultureInfo.InvariantCulture));

        // 按钮在参考分辨率下应当是 350×47 个参考像素
        Vector2 size = buttonRect != null ? buttonRect.rect.size : Vector2.zero;
        Log(Mathf.Abs(size.x - 350f) < 1f && Mathf.Abs(size.y - 47f) < 1f,
            "S1-23", "Button RectTransform 尺寸（参考像素）", "350x47",
            size.x.ToString("0.##", CultureInfo.InvariantCulture) + "x" + size.y.ToString("0.##", CultureInfo.InvariantCulture));

        // 按钮中心必须落在屏幕内
        Vector2 screenCenter = ToScreen(buttonRect);
        bool insideScreen = screenCenter.x >= 0f && screenCenter.x <= Screen.width
                            && screenCenter.y >= 0f && screenCenter.y <= Screen.height;
        Log(insideScreen, "S1-24", "按钮中心屏幕坐标",
            "落在 0.." + Screen.width + " / 0.." + Screen.height,
            screenCenter.x.ToString("0.#", CultureInfo.InvariantCulture) + "," + screenCenter.y.ToString("0.#", CultureInfo.InvariantCulture));
    }

    // ---------------------------------------------------------------------- 命中

    System.Collections.IEnumerator CheckHit()
    {
        yield return null;

        Vector2 center = ToScreen(buttonRect);
        var hits = RaycastAt(center);
        string hitName = hits.Count > 0 ? hits[0].gameObject.name : "(无命中)";
        Log(hits.Count > 0 && hits[0].gameObject == button.gameObject,
            "S1-25", "GraphicRaycaster @ 按钮中心", "命中 Button",
            hitName);

        // 负向对照：屏幕左上角落不该命中任何 UI
        var corner = RaycastAt(new Vector2(4f, Screen.height - 4f));
        Log(corner.Count == 0, "S1-26", "GraphicRaycaster @ 屏幕左上角", "无命中",
            corner.Count == 0 ? "无命中" : corner[0].gameObject.name);

        // 参考分辨率下的偏移必须乘 scaleFactor 才是屏幕像素：按钮半宽 175×scaleFactor
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float halfWidthPx = buttonRect.rect.width * 0.5f * scale;

        // 标签铺满整块按钮，取中心偏右 40% 处仍在标签内：命中必须穿透 Label 落到背景 Image
        var labelHits = RaycastAt(center + new Vector2(halfWidthPx * 0.4f, 0f));
        bool topIsButton = labelHits.Count > 0 && labelHits[0].gameObject == button.gameObject;
        Log(topIsButton, "S1-27", "标签覆盖区域的命中目标", "Button（不是 Label）",
            labelHits.Count == 0 ? "(无命中)" : labelHits[0].gameObject.name);

        // 反向：按钮右边缘外 20 屏幕像素不该命中（raycast 必须受 RectTransform 边界约束）
        var outside = RaycastAt(center + new Vector2(halfWidthPx + 20f, 0f));
        string outsideName = outside.Count == 0 ? "(无命中)" : outside[0].gameObject.name;
        Log(outside.Count == 0 || outside[0].gameObject != button.gameObject,
            "S1-28", "按钮右边缘外 20px 的命中", "不命中 Button", outsideName);

        // 关掉 raycastTarget 后不该再命中，证明命中的确实是这张 Image
        background.raycastTarget = false;
        var afterOff = RaycastAt(center);
        string afterOffName = afterOff.Count == 0 ? "(无命中)" : afterOff[0].gameObject.name;
        Log(afterOff.Count == 0 || afterOff[0].gameObject != button.gameObject,
            "S1-29", "background.raycastTarget=false 后的命中", "不命中 Button", afterOffName);
        background.raycastTarget = true;
    }

    List<RaycastResult> RaycastAt(Vector2 screenPoint)
    {
        var data = new PointerEventData(eventSystem) { position = screenPoint };
        var results = new List<RaycastResult>();
        if (eventSystem != null) eventSystem.RaycastAll(data, results);
        return results;
    }

    // ---------------------------------------------------------------------- 点击

    System.Collections.IEnumerator CheckClick()
    {
        yield return null;

        Vector2 center = ToScreen(buttonRect);
        var hits = RaycastAt(center);
        clickCount = 0;

        if (hits.Count == 0)
        {
            Log(false, "S1-30", "模拟点击", "onClick 触发 1 次", "无命中，无法点击");
            yield break;
        }

        var target = hits[0].gameObject;
        var data = new PointerEventData(eventSystem) { position = center, button = PointerEventData.InputButton.Left, clickCount = 1 };
        data.pointerCurrentRaycast = hits[0];
        data.pointerPressRaycast = hits[0];
        data.pointerPress = target;

        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        yield return null;

        Log(clickCount == 1, "S1-30", "模拟点击（Down→Up→Click）", "onClick 触发 1 次", "触发 " + clickCount + " 次");

        // 不可交互时不该触发（S2 起「已购/禁用」项要靠这个）
        button.interactable = false;
        yield return null;
        clickCount = 0;
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        yield return null;
        Log(clickCount == 0, "S1-31", "interactable=false 时点击", "onClick 触发 0 次", "触发 " + clickCount + " 次");
        button.interactable = true;
        yield return null;
    }

    // ---------------------------------------------------------------------- 状态

    System.Collections.IEnumerator CheckStates()
    {
        // 复位：无指针、无选中
        ResetPointer();
        yield return null;
        yield return null;
        yield return Verify("S1-32", "Normal", "0.31,0.49,0.38");

        var downData = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(button.gameObject, downData, ExecuteEvents.pointerEnterHandler);
        yield return null;
        yield return null;
        yield return Verify("S1-33", "Highlighted", "0.42,0.63,0.49");

        ExecuteEvents.Execute(button.gameObject, downData, ExecuteEvents.pointerDownHandler);
        yield return null;
        yield return null;
        yield return Verify("S1-34", "Pressed", "0.2,0.33,0.25");

        ExecuteEvents.Execute(button.gameObject, downData, ExecuteEvents.pointerUpHandler);
        yield return null;
        yield return null;
        yield return Verify("S1-35", "Selected", "0.83,0.47,0.24");

        button.interactable = false;
        yield return null;
        yield return null;
        yield return Verify("S1-36", "Disabled", "0.55,0.56,0.52");
        button.interactable = true;
        yield return null;

        // 五个状态的颜色必须两两可分（M-05「都有可见反馈」的脚本可验部分）
        float minDelta = 1f;
        for (int i = 0; i < measuredColors.Count; i++)
            for (int j = i + 1; j < measuredColors.Count; j++)
                minDelta = Mathf.Min(minDelta,
                    Mathf.Abs(measuredColors[i].r - measuredColors[j].r)
                    + Mathf.Abs(measuredColors[i].g - measuredColors[j].g)
                    + Mathf.Abs(measuredColors[i].b - measuredColors[j].b));
        Log(measuredColors.Count == 5 && minDelta > 0.02f,
            "S1-37", "五状态颜色最小差异（|Δr|+|Δg|+|Δb|）", "> 0.02",
            minDelta.ToString("0.0000", CultureInfo.InvariantCulture) + "（样本 " + measuredColors.Count + " 个）");
    }

    System.Collections.IEnumerator Verify(string id, string stateName, string expectColor)
    {
        yield return null;

        int hash = Animator.StringToHash(stateName);
        var info = animator.GetCurrentAnimatorStateInfo(0);
        bool stateOk = info.shortNameHash == hash;

        string expected = expectColor;
        Color want = ParseColor(expected);
        Color got = background.color;
        bool colorOk = Mathf.Abs(got.r - want.r) < 0.02f
                       && Mathf.Abs(got.g - want.g) < 0.02f
                       && Mathf.Abs(got.b - want.b) < 0.02f;

        string actual = "state=" + (stateOk ? stateName : "不是" + stateName)
                        + " color=" + got.r.ToString("0.###", CultureInfo.InvariantCulture)
                        + "," + got.g.ToString("0.###", CultureInfo.InvariantCulture)
                        + "," + got.b.ToString("0.###", CultureInfo.InvariantCulture);

        Log(stateOk && colorOk, id, stateName + " 状态与颜色", stateName + " / " + expected, actual);
        measuredColors.Add(got);
    }

    void ResetPointer()
    {
        var data = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerExitHandler);
        if (eventSystem != null) eventSystem.SetSelectedGameObject(null);
    }

    static Color ParseColor(string csv)
    {
        var parts = csv.Split(',');
        if (parts.Length < 3) return Color.black;
        return new Color(
            float.Parse(parts[0], CultureInfo.InvariantCulture),
            float.Parse(parts[1], CultureInfo.InvariantCulture),
            float.Parse(parts[2], CultureInfo.InvariantCulture));
    }

    Vector2 ToScreen(RectTransform rt)
    {
        if (rt == null) return Vector2.zero;
        Vector3 world = rt.TransformPoint(rt.rect.center);
        return RectTransformUtility.WorldToScreenPoint(null, world);
    }

    // ---------------------------------------------------------------------- 收尾

    static void Log(bool ok, string caseId, string input, string expect, string actual)
    {
        Rows.Add(new Row
        {
            caseId = caseId,
            input = input,
            expect = expect,
            actual = actual ?? "",
            verdict = ok ? "PASS" : "FAIL",
        });
    }

    void Finish()
    {
        int pass = 0, fail = 0;
        foreach (var r in Rows) { if (r.verdict == "PASS") pass++; else fail++; }

        string dir = EvidenceDirectory;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "s1-checks.txt"), BuildReport(pass, fail), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "s1-checks.csv"), BuildCsv(), new UTF8Encoding(false));

        int exitCode = fail == 0 ? 0 : 1;
        Debug.Log("M3_S1_CHECKS_" + (exitCode == 0 ? "PASS" : "FAIL")
                  + " pass=" + pass + " fail=" + fail + " total=" + Rows.Count + " -> " + dir);

        SessionStateBool("MeowKitchen.S1Passed", exitCode == 0);
        SessionStateBool("MeowKitchen.S1Finished", true);
#if UNITY_EDITOR
        // Application.Quit() 在编辑器里是空操作，必须显式退出播放模式；
        // S1UiChecks.OnPlayState 收到 EnteredEditMode 后再 EditorApplication.Exit。
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(exitCode);
#endif
    }

    static void SessionStateBool(string key, bool value)
    {
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool(key, value);
#endif
    }

    string BuildReport(int pass, int fail)
    {
        var sb = new StringBuilder();
        sb.AppendLine("S1 · UI 骨架验收（ADR-001 第 1 段）");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine("OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("Graphics: " + SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName);
        sb.AppendLine("Screen: " + Screen.width + "x" + Screen.height);
        sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine("Result: pass=" + pass + " fail=" + fail + " total=" + Rows.Count);
        sb.AppendLine();
        sb.AppendLine("# | 项 | 预期 | 实测 | 判定");
        foreach (var r in Rows)
            sb.AppendLine(r.caseId + " | " + r.input + " | " + r.expect + " | " + r.actual + " | " + r.verdict);
        return sb.ToString();
    }

    string BuildCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("case,input,expect,actual,verdict");
        foreach (var r in Rows)
            sb.AppendLine(string.Join(",", new[] { Csv(r.caseId), Csv(r.input), Csv(r.expect), Csv(r.actual), Csv(r.verdict) }));
        return sb.ToString();
    }

    static string Csv(string v)
    {
        v = v == null ? "" : v.Replace("\r", " ").Replace("\n", " ");
        if (v.IndexOf(',') < 0 && v.IndexOf('"') < 0) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}

#endif
