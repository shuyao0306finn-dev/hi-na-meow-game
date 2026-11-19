using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using MeowKitchen;

/// <summary>
/// ADR-001 · S4：生成 <c>Intro.prefab</c> 与 <c>Pause.prefab</c>。
///
/// 两张 prefab 共用 <see cref="ShiftMenuView"/>，Builder 通过 serialized <c>introPage</c>
/// 写入模式；按钮全部实例化 S1 的 Button.prefab，因此保留 Transition=Animation、
/// Animator 和共享 ButtonAnim 五状态。
///
/// 覆盖写入直接调用 PrefabUtility.SaveAsPrefabAsset，不删除已有资产，已有 GUID 保持不变。
/// 运行命令：
/// <c>Unity.exe -batchmode -quit -projectPath ... -executeMethod S4UiBuilder.Build [-evidence-dir DIR]</c>。
/// </summary>
public static class S4UiBuilder
{
    const string UiDir = "Assets/Resources/UI";
    const string WhitePath = UiDir + "/White.png";
    const string ButtonPath = UiDir + "/Button.prefab";
    const string IntroPath = UiDir + "/Intro.prefab";
    const string PausePath = UiDir + "/Pause.prefab";

    static readonly StringBuilder Log = new StringBuilder();
    static Sprite white;
    static GameObject buttonPrefab;

    static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f);
    static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f);
    static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.97f);
    static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);
    static readonly Color Secondary = new Color(0.87f, 0.88f, 0.80f);
    static readonly Color CardShadow = new Color(0.12f, 0.19f, 0.15f, 0.13f);
    static readonly Color IntroScrim = new Color(0.10f, 0.16f, 0.13f, 0.52f);
    static readonly Color PauseScrim = new Color(0.10f, 0.16f, 0.13f, 0.60f);

    [MenuItem("Meow Kitchen/M3 · Build S4 intro and pause prefabs")]
    public static void BuildMenu() { Build(); }

    public static void Build()
    {
        Log.Clear();
        bool ok = false;
        try { ok = Run(); }
        catch (Exception e) { Log.AppendLine("EXCEPTION: " + e); }
        finally
        {
            WriteLog();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        Debug.Log("M3_S4_BUILD_" + (ok ? "PASS" : "FAIL"));
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Run()
    {
        Log.AppendLine("Unity: " + Application.unityVersion);
        white = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
        if (white == null)
        {
            Log.AppendLine("FAIL: 找不到 " + WhitePath);
            return false;
        }

        buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPath);
        if (buttonPrefab == null)
        {
            Log.AppendLine("FAIL: 找不到 " + ButtonPath + "（先跑 S1UiBuilder）");
            return false;
        }

        if (!BuildAndSave(IntroPath, true)) return false;
        if (!BuildAndSave(PausePath, false)) return false;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Log.AppendLine("intro: " + IntroPath);
        Log.AppendLine("pause: " + PausePath);
        Log.AppendLine("OK: 开场与暂停菜单 prefab 已写入");
        return true;
    }

    static bool BuildAndSave(string path, bool intro)
    {
        string guidBefore = AssetDatabase.AssetPathToGUID(path);
        GameObject root = intro ? BuildIntro() : BuildPause();
        SetMode(root, intro);
        int layer = LayerMask.NameToLayer("UI");
        if (layer >= 0) SetLayerRecursive(root, layer);

        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            string guidAfter = AssetDatabase.AssetPathToGUID(path);
            Log.AppendLine("saved: " + path + " guid=" + guidAfter);
            if (!string.IsNullOrEmpty(guidBefore) && guidBefore != guidAfter)
            {
                Log.AppendLine("FAIL: " + path + " GUID 漂移 " + guidBefore + " -> " + guidAfter);
                return false;
            }
            return true;
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    // ───────────────────────────────────────────────────────────────── Intro
    static GameObject BuildIntro()
    {
        GameObject root = NewPage(ShiftMenuLayout.IntroRoot);
        Image scrim = NewImage(root.transform, ShiftMenuLayout.Scrim, ShiftMenuLayout.ScrimRect, IntroScrim);
        Stretch((RectTransform)scrim.transform);
        scrim.raycastTarget = true;

        RectTransform frame = NewCenteredFrame(root.transform);
        GameObject open = NewStretchedNode(frame, ShiftMenuLayout.Open);

        NewCard(open.transform, ShiftMenuLayout.Card, ShiftMenuLayout.IntroCardRect);
        NewText(open.transform, ShiftMenuLayout.IntroGuestCount, ShiftMenuLayout.IntroGuestCountRect,
            "今天一共 3 位客人", 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal);
        NewText(open.transform, ShiftMenuLayout.IntroTitle, ShiftMenuLayout.IntroTitleRect,
            "老板，开门啦！", 34, Ink, TextAnchor.UpperLeft, FontStyle.Bold);
        NewText(open.transform, ShiftMenuLayout.IntroRequest, ShiftMenuLayout.IntroRequestRect,
            "周一困想要1 份饼 / 土豆 × 1。\n先熟悉厨房，照着左上角提示慢慢做。",
            18, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
        NewText(open.transform, ShiftMenuLayout.IntroControls, ShiftMenuLayout.IntroControlsRect,
            "WASD 走动，鼠标看四周。\n对准物件按 F 拿放；加工要按住 F，松开可以接着做。",
            18, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
        NewText(open.transform, ShiftMenuLayout.IntroRecipe, ShiftMenuLayout.IntroRecipeRect,
            "出锅先拿在手上，装进方盘后才能加料、对折。\n锅外加工 2 秒；烘饼计时保持原样。",
            15, Muted, TextAnchor.UpperLeft, FontStyle.Normal);
        NewButton(open.transform, ShiftMenuLayout.IntroStartButton, ShiftMenuLayout.IntroStartButtonRect,
            "开始营业", true);
        NewButton(open.transform, ShiftMenuLayout.IntroQuitButton, ShiftMenuLayout.IntroQuitButtonRect,
            "退出", false);
        return root;
    }

    // ───────────────────────────────────────────────────────────────── Pause
    static GameObject BuildPause()
    {
        GameObject root = NewPage(ShiftMenuLayout.PauseRoot);
        Image scrim = NewImage(root.transform, ShiftMenuLayout.Scrim, ShiftMenuLayout.ScrimRect, PauseScrim);
        Stretch((RectTransform)scrim.transform);
        scrim.raycastTarget = true;

        RectTransform frame = NewCenteredFrame(root.transform);
        NewCard(frame, ShiftMenuLayout.Card, ShiftMenuLayout.PauseCardRect);

        GameObject menu = NewStretchedNode(frame, ShiftMenuLayout.Menu);
        NewText(menu.transform, ShiftMenuLayout.MenuTitle, ShiftMenuLayout.MenuTitleRect,
            "先歇一会儿", 34, Ink, TextAnchor.UpperLeft, FontStyle.Bold);
        NewText(menu.transform, ShiftMenuLayout.MenuBody, ShiftMenuLayout.MenuBodyRect,
            "营业和烘饼已暂停。\n重新体验会清空这次的制作进度。",
            18, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
        NewButton(menu.transform, ShiftMenuLayout.MenuResumeButton, ShiftMenuLayout.MenuResumeButtonRect,
            "继续营业", true);
        NewButton(menu.transform, ShiftMenuLayout.MenuRestartButton, ShiftMenuLayout.MenuRestartButtonRect,
            "清空本轮，重新体验", false);
        NewButton(menu.transform, ShiftMenuLayout.MenuQuitButton, ShiftMenuLayout.MenuQuitButtonRect,
            "退出试玩", false);

        GameObject confirm = NewStretchedNode(frame, ShiftMenuLayout.Confirm);
        NewText(confirm.transform, ShiftMenuLayout.ConfirmTitle, ShiftMenuLayout.ConfirmTitleRect,
            "重新开始今天的营业？", 24, Ink, TextAnchor.UpperLeft, FontStyle.Bold);
        NewText(confirm.transform, ShiftMenuLayout.ConfirmBody, ShiftMenuLayout.ConfirmBodyRect,
            "这次的材料、钱和评价会重置。\n厨房会恢复到开始营业时。",
            18, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
        NewButton(confirm.transform, ShiftMenuLayout.ConfirmConfirmButton, ShiftMenuLayout.ConfirmConfirmButtonRect,
            "确认清空并重开", true);
        NewButton(confirm.transform, ShiftMenuLayout.ConfirmCancelButton, ShiftMenuLayout.ConfirmCancelButtonRect,
            "返回，继续这次营业", false);
        return root;
    }

    // ─────────────────────────────────────────────────────────────── helpers
    static GameObject NewPage(string name)
    {
        var root = new GameObject(name, typeof(RectTransform));
        Stretch((RectTransform)root.transform);
        root.AddComponent<ShiftMenuView>();
        return root;
    }

    static RectTransform NewCenteredFrame(Transform root)
    {
        GameObject go = NewNode(root, ShiftMenuLayout.Frame);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(ShiftMenuLayout.DesignWidth, ShiftMenuLayout.DesignHeight);
        return rect;
    }

    static GameObject NewStretchedNode(Transform parent, string name)
    {
        GameObject go = NewNode(parent, name);
        Stretch((RectTransform)go.transform);
        return go;
    }

    static GameObject NewNode(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static Image NewImage(Transform parent, string name, Rect design, Color color)
    {
        GameObject go = NewNode(parent, name);
        Place((RectTransform)go.transform, design);
        var image = go.AddComponent<Image>();
        image.sprite = white;
        image.type = Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void NewCard(Transform parent, string name, Rect design)
    {
        NewImage(parent, name + "Shadow",
            new Rect(design.x + 3f, design.y + 4f, design.width, design.height), CardShadow);
        NewImage(parent, name, design, Paper);
    }

    static void NewText(Transform parent, string name, Rect design, string value, int size,
        Color color, TextAnchor anchor, FontStyle style)
    {
        GameObject go = NewNode(parent, name);
        Place((RectTransform)go.transform, design);
        var text = go.AddComponent<Text>();
        text.text = value;
        text.font = null; // ShiftMenuView.Bind 从 world.chineseFont 注入。
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = anchor;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.resizeTextForBestFit = false;
    }

    static GameObject NewButton(Transform parent, string name, Rect design, string label, bool primary)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, parent);
        go.name = name;
        Place((RectTransform)go.transform, design);

        Image image = go.GetComponent<Image>();
        if (image != null)
        {
            image.color = primary ? Green : Secondary;
            image.raycastTarget = true;
        }

        Transform labelNode = go.transform.Find(ShiftMenuLayout.Label);
        RectTransform labelRect = labelNode as RectTransform;
        if (labelRect != null)
        {
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
        }
        Text text = labelNode != null ? labelNode.GetComponent<Text>() : null;
        if (text != null)
        {
            text.text = label;
            text.color = primary ? Color.white : Ink;
            text.fontSize = 18;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
        }
        return go;
    }

    static void Place(RectTransform rect, Rect design)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(design.x, -design.y);
        rect.sizeDelta = new Vector2(design.width, design.height);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static void SetMode(GameObject root, bool introPage)
    {
        ShiftMenuView view = root.GetComponent<ShiftMenuView>();
        var serialized = new SerializedObject(view);
        SerializedProperty mode = serialized.FindProperty("introPage");
        mode.boolValue = introPage;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null || layer < 0) return;
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    static string EvidenceDirectory()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-evidence-dir") return Path.GetFullPath(args[i + 1]);
        return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S4"));
    }

    static void WriteLog()
    {
        string dir = EvidenceDirectory();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "s4-build.txt"), Log.ToString(), new UTF8Encoding(false));
    }
}
