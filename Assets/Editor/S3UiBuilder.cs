using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using MeowKitchen;

/// <summary>
/// ADR-001 · S3：生成 <c>FocusOverlay.prefab</c> 与 <c>Hud.prefab</c>。
///
/// Hud 根下先放居中的 1440×900 Frame，再把 FocusOverlay 作为最后一个嵌套 prefab 子树。
/// 这样节点路径稳定，平板作为后来的 Canvas 兄弟页仍能天然盖住 HUD。
///
/// 幂等覆盖：直接对现有路径调用 <see cref="PrefabUtility.SaveAsPrefabAsset(GameObject, string)"/>；
/// 全程不删除已有 prefab 资产，已有 GUID 保持不变。
///
/// 用法：<c>Unity.exe -batchmode -quit -projectPath ... -executeMethod S3UiBuilder.Build</c>。
/// </summary>
public static class S3UiBuilder
{
    const string UiDir = "Assets/Resources/UI";
    const string WhitePath = UiDir + "/White.png";
    const string FocusPath = UiDir + "/FocusOverlay.prefab";
    const string HudPath = UiDir + "/Hud.prefab";

    static readonly StringBuilder Log = new StringBuilder();
    static Sprite white;

    static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f);
    static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f);
    static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.97f);
    static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f);
    static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);
    static readonly Color CardShadow = new Color(0.12f, 0.19f, 0.15f, 0.13f);
    static readonly Color BarBack = new Color(0.82f, 0.83f, 0.76f);
    static readonly Color CrosshairColor = new Color(1f, 1f, 1f, 0.90f);
    static readonly Color FocusScrimColor = new Color(0.10f, 0.16f, 0.13f, 0.55f);

    [MenuItem("Meow Kitchen/M3 · Build S3 HUD prefabs")]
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
        Debug.Log("M3_S3_BUILD_" + (ok ? "PASS" : "FAIL"));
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

        string focusGuidBefore = AssetDatabase.AssetPathToGUID(FocusPath);
        GameObject focusRoot = BuildFocusOverlay();
        int focusLayer = LayerMask.NameToLayer("UI");
        if (focusLayer >= 0) SetLayerRecursive(focusRoot, focusLayer);
        if (!SavePrefab(focusRoot, FocusPath)) return false;
        string focusGuidAfter = AssetDatabase.AssetPathToGUID(FocusPath);
        if (!GuidStable(FocusPath, focusGuidBefore, focusGuidAfter)) return false;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        GameObject focusPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FocusPath);
        if (focusPrefab == null)
        {
            Log.AppendLine("FAIL: 无法重新读取 " + FocusPath);
            return false;
        }

        string hudGuidBefore = AssetDatabase.AssetPathToGUID(HudPath);
        GameObject hudRoot = BuildHud(focusPrefab);
        if (!SavePrefab(hudRoot, HudPath)) return false;
        string hudGuidAfter = AssetDatabase.AssetPathToGUID(HudPath);
        if (!GuidStable(HudPath, hudGuidBefore, hudGuidAfter)) return false;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Log.AppendLine("focusOverlay: " + FocusPath);
        Log.AppendLine("hud: " + HudPath);
        Log.AppendLine("nested: " + HudLayout.Path(HudLayout.Root, HudLayout.FocusOverlay));
        Log.AppendLine("OK: HUD 与失焦遮罩 prefab 已写入");
        return true;
    }

    // ───────────────────────────────────────────────────────────── FocusOverlay

    static GameObject BuildFocusOverlay()
    {
        var root = new GameObject(HudLayout.FocusOverlay, typeof(RectTransform));
        Stretch((RectTransform)root.transform);

        Image scrim = NewImage(root.transform, HudLayout.FocusScrim, HudLayout.FocusScrimRect, FocusScrimColor);
        var scrimRect = (RectTransform)scrim.transform;
        Stretch(scrimRect);
        scrim.raycastTarget = true;

        NewCard(root.transform, HudLayout.FocusCard, HudLayout.FocusCardRect, true);
        NewText(root.transform, HudLayout.FocusTitle, HudLayout.FocusTitleRect,
            "已暂停 · 点击游戏窗口继续", 24, Ink, TextAnchor.UpperLeft, FontStyle.Bold, true);
        NewText(root.transform, HudLayout.FocusBody, HudLayout.FocusBodyRect,
            "切到其他窗口时，锅和加工计时都会停下。", 18, Ink, TextAnchor.UpperLeft, FontStyle.Normal, true);
        return root;
    }

    // ─────────────────────────────────────────────────────────────────── HUD

    static GameObject BuildHud(GameObject focusPrefab)
    {
        var root = new GameObject(HudLayout.Root, typeof(RectTransform));
        Stretch((RectTransform)root.transform);
        root.AddComponent<HudView>();

        var frame = NewNode(root.transform, HudLayout.Frame);
        var frameRect = (RectTransform)frame.transform;
        frameRect.anchorMin = new Vector2(0.5f, 0.5f);
        frameRect.anchorMax = new Vector2(0.5f, 0.5f);
        frameRect.pivot = new Vector2(0.5f, 0.5f);
        frameRect.anchoredPosition = Vector2.zero;
        frameRect.sizeDelta = new Vector2(HudLayout.DesignWidth, HudLayout.DesignHeight);

        // 1. 标题卡
        NewCard(frame.transform, HudLayout.TitleCard, HudLayout.TitleCardRect, false);
        NewText(frame.transform, HudLayout.TitleText, HudLayout.TitleTextRect,
            "喵不是蛋烘糕手吗！", 24, Ink, TextAnchor.UpperLeft, FontStyle.Bold, false);
        NewText(frame.transform, HudLayout.TitleMeta, HudLayout.TitleMetaRect,
            "第 1 / 3 单 · 盘内加料 / 2 秒加工", 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);

        // 2. 订单卡
        NewCard(frame.transform, HudLayout.OrderCard, HudLayout.OrderCardRect, false);
        NewText(frame.transform, HudLayout.OrderCustomer, HudLayout.OrderCustomerRect,
            "(周一困) 的订单", 24, Ink, TextAnchor.UpperLeft, FontStyle.Bold, false);
        NewText(frame.transform, HudLayout.OrderRequest, HudLayout.OrderRequestRect,
            "1 份饼 / 土豆 × 1", 18, Ink, TextAnchor.UpperLeft, FontStyle.Normal, false);
        NewText(frame.transform, HudLayout.OrderPrice, HudLayout.OrderPriceRect,
            "金色小鱼干  0　·　售价 100 条", 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);

        // 3. 可做卡
        NewCard(frame.transform, HudLayout.NextCard, HudLayout.NextCardRect, false);
        NewText(frame.transform, HudLayout.NextCaption, HudLayout.NextCaptionRect,
            "现在可以做什么", 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);
        NewText(frame.transform, HudLayout.NextBody, HudLayout.NextBodyRect,
            "拿起小铁盆 → 取面粉 → 接水 → 放面糊台搅拌。也可以先备土豆。", 18, Ink,
            TextAnchor.UpperLeft, FontStyle.Normal, false);

        // 4. 饼锅卡
        NewCard(frame.transform, HudLayout.PanCard, HudLayout.PanCardRect, false);
        NewText(frame.transform, HudLayout.PanTitle, HudLayout.PanTitleRect,
            "饼锅 · 空锅", 18, Green, TextAnchor.UpperLeft, FontStyle.Normal, false);
        NewProgress(frame.transform, HudLayout.PanTrack, HudLayout.PanFill, HudLayout.PanTrackRect, Green);
        NewText(frame.transform, HudLayout.PanHint, HudLayout.PanHintRect,
            "留意颜色和提示音，熟了及时取出", 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);

        // 5. 未读红点
        NewImage(frame.transform, HudLayout.UnreadDot, HudLayout.UnreadDotRect, Accent);
        NewText(frame.transform, HudLayout.UnreadLabel, HudLayout.UnreadLabelRect,
            "Tab · 新评价", 18, Ink, TextAnchor.UpperLeft, FontStyle.Normal, false);

        // 6. 交互提示卡 + 准星 + 加工进度
        NewImage(frame.transform, HudLayout.Crosshair, HudLayout.CrosshairRect, CrosshairColor);
        NewCard(frame.transform, HudLayout.InteractionCard, HudLayout.InteractionCardRect, false);
        NewText(frame.transform, HudLayout.InteractionTarget, HudLayout.InteractionTargetRect,
            "对准台面或物件", 24, Ink, TextAnchor.UpperLeft, FontStyle.Bold, false);
        NewText(frame.transform, HudLayout.InteractionHint, HudLayout.InteractionHintRect,
            "靠近物件，把画面中央的小点对准它", 18, Ink, TextAnchor.UpperLeft, FontStyle.Normal, false);
        NewProgress(frame.transform, HudLayout.WorkTrack, HudLayout.WorkFill, HudLayout.WorkTrackRect, Green);

        // 7. 手持卡
        NewCard(frame.transform, HudLayout.HeldCard, HudLayout.HeldCardRect, false);
        NewText(frame.transform, HudLayout.HeldCaption, HudLayout.HeldCaptionRect,
            "手里拿着", 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);
        NewText(frame.transform, HudLayout.HeldName, HudLayout.HeldNameRect,
            "空手", 18, Ink, TextAnchor.UpperLeft, FontStyle.Normal, false);

        // 8. 底部条 + message
        NewText(frame.transform, HudLayout.Controls, HudLayout.ControlsRect,
            "WASD 移动   鼠标转视角   F 拿放 / 按住加工   E 对折   Tab 平板（设置 / 评价 / 上新 / 订货 / 排行）   Esc 暂停   按住右键显示指针",
            15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);
        NewText(frame.transform, HudLayout.Message, HudLayout.MessageRect,
            string.Empty, 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, false);

        // FocusOverlay 必须是 root 的最后子树；保留 PrefabInstance，不在 Hud.prefab 内复制节点。
        var focusInstance = (GameObject)PrefabUtility.InstantiatePrefab(focusPrefab, root.transform);
        focusInstance.name = HudLayout.FocusOverlay;
        Stretch((RectTransform)focusInstance.transform);
        focusInstance.transform.SetAsLastSibling();

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) SetLayerRecursive(root, uiLayer);
        return root;
    }

    // ─────────────────────────────────────────────────────────────── helpers

    static GameObject NewNode(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static Image NewImage(Transform parent, string name, Rect design, Color color)
    {
        var go = NewNode(parent, name);
        Place((RectTransform)go.transform, design);
        var image = go.AddComponent<Image>();
        image.sprite = white;
        image.type = Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void NewCard(Transform parent, string name, Rect design, bool centered)
    {
        var shadow = NewImage(parent, name + HudLayout.ShadowSuffix,
            new Rect(design.x + 3f, design.y + 4f, design.width, design.height), CardShadow);
        var card = NewImage(parent, name, design, Paper);
        if (centered)
        {
            CenterInDesign((RectTransform)shadow.transform, new Rect(design.x + 3f, design.y + 4f, design.width, design.height));
            CenterInDesign((RectTransform)card.transform, design);
        }
    }

    static void NewProgress(Transform parent, string trackName, string fillName, Rect design, Color fillColor)
    {
        NewImage(parent, trackName, design, BarBack);
        Image fill = NewImage(parent, fillName, design, fillColor);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillClockwise = true;
        fill.fillAmount = 0f;
        fill.raycastTarget = false;
    }

    static void NewText(Transform parent, string name, Rect design, string value, int size,
        Color color, TextAnchor anchor, FontStyle style, bool centered)
    {
        var go = NewNode(parent, name);
        if (centered) CenterInDesign((RectTransform)go.transform, design);
        else Place((RectTransform)go.transform, design);

        var text = go.AddComponent<Text>();
        text.text = value;
        text.font = null; // §5.4：中文字体由 HudView.Bind 从 world.chineseFont 注入。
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

    /// <summary>左上原点到 uGUI 左上锚点的换算，与 S2 完全一致。</summary>
    static void Place(RectTransform rt, Rect design)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(design.x, -design.y);
        rt.sizeDelta = new Vector2(design.width, design.height);
    }

    /// <summary>
    /// 失焦页根铺满实际画布，因此卡面按 1440×900 设计中心锚定，而不是写画布左上像素。
    /// Expand 在超宽/超高屏只扩画布边距，这样卡面仍和居中的 Hud/Frame 对齐。
    /// </summary>
    static void CenterInDesign(RectTransform rt, Rect design)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(design.center.x - HudLayout.DesignWidth * 0.5f,
            HudLayout.DesignHeight * 0.5f - design.center.y);
        rt.sizeDelta = new Vector2(design.width, design.height);
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static bool SavePrefab(GameObject root, string path)
    {
        if (root == null)
        {
            Log.AppendLine("FAIL: 待保存 prefab 根为空 " + path);
            return false;
        }

        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Log.AppendLine("saved: " + path + " guid=" + AssetDatabase.AssetPathToGUID(path));
            return true;
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static bool GuidStable(string path, string before, string after)
    {
        if (string.IsNullOrEmpty(before)) return true; // 首次创建时 meta 尚不存在。
        if (before == after) return true;
        Log.AppendLine("FAIL: " + path + " GUID 漂移 " + before + " -> " + after);
        return false;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null || layer < 0) return;
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    static void WriteLog()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S3"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "s3-build.txt"), Log.ToString(), new UTF8Encoding(false));
    }
}
