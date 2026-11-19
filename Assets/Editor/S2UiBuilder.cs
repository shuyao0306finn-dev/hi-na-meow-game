using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using MeowKitchen;
using static MeowKitchen.TabletLayout.TabletUi;

/// <summary>
/// ADR-001 · S2 —— 生成 <c>Assets/Resources/UI/Tablet.prefab</c>（平板五软件）。
///
/// 全部节点按 <c>MeowKitchen.TabletLayout.TabletUi</c> 的表摆放：表是唯一真源，
/// prefab 是它的产物，<c>LayoutAudit</c> 再按同一张表反查 prefab。三者一致才算 S2 通过。
///
/// 用法：<c>Unity.exe -batchmode -quit -projectPath ... -executeMethod S2UiBuilder.Build</c>
/// 幂等：重复执行会覆盖旧 prefab。
/// </summary>
public static class S2UiBuilder
{
    const string UiDir = "Assets/Resources/UI";
    const string WhitePath = UiDir + "/White.png";
    const string ButtonPath = UiDir + "/Button.prefab";
    const string TabletPath = UiDir + "/Tablet.prefab";

    static readonly StringBuilder Log = new StringBuilder();
    static Sprite white;
    static GameObject buttonPrefab;

    // 与 KitchenHud 一致的配色（M-06）
    static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f);
    static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f);
    static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.97f);
    static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);
    static readonly Color Secondary = new Color(0.87f, 0.88f, 0.80f);
    static readonly Color TileColor = new Color(0.90f, 0.88f, 0.79f);
    static readonly Color ScrimColor = new Color(0.10f, 0.16f, 0.13f, 0.72f);
    static readonly Color RowOwned = new Color(0.90f, 0.90f, 0.86f);
    static readonly Color RowLocked = new Color(0.96f, 0.94f, 0.85f);
    static readonly Color RowNeutral = new Color(0.93f, 0.93f, 0.88f);
    static readonly Color RowPicked = new Color(0.96f, 0.93f, 0.82f);
    static readonly Color BarBack = new Color(0.86f, 0.87f, 0.80f);

    [MenuItem("Meow Kitchen/M3 · Build S2 tablet prefab")]
    public static void BuildMenu() { Build(); }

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
        Debug.Log("M3_S2_BUILD_" + (ok ? "PASS" : "FAIL"));
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Run()
    {
        Log.AppendLine("Unity: " + Application.unityVersion);

        white = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
        if (white == null) { Log.AppendLine("FAIL: 找不到 " + WhitePath); return false; }

        buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPath);
        if (buttonPrefab == null) { Log.AppendLine("FAIL: 找不到 " + ButtonPath + "（先跑 S1UiBuilder）"); return false; }

        AssetDatabase.DeleteAsset(TabletPath);
        var root = BuildTablet();
        try
        {
            int layer = LayerMask.NameToLayer("UI");
            if (layer >= 0) SetLayerRecursive(root, layer);
            PrefabUtility.SaveAsPrefabAsset(root, TabletPath);
            Log.AppendLine("tablet: " + TabletPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Log.AppendLine("OK: 平板 prefab 已写入");
        return true;
    }

    // ─────────────────────────────────────────────────────────── 顶层骨架

    static GameObject BuildTablet()
    {
        var root = new GameObject(Root, typeof(RectTransform));
        Stretch((RectTransform)root.transform);
        root.AddComponent<TabletView>();

        // 遮罩：铺满画布（画布可能比 1440×900 更大），吃掉空白处的点击。
        var scrim = NewImage(root.transform, Scrim, ScrimRect, ScrimColor);
        Stretch((RectTransform)scrim.transform);
        scrim.GetComponent<Image>().raycastTarget = true;

        // 设计框：1440×900 居中，钉在画布中心（CanvasScaler Expand 可能给出更大的画布）。
        var frame = NewNode(root.transform, Frame);
        var frameRt = (RectTransform)frame.transform;
        frameRt.anchorMin = new Vector2(0.5f, 0.5f);
        frameRt.anchorMax = new Vector2(0.5f, 0.5f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.anchoredPosition = Vector2.zero;
        frameRt.sizeDelta = new Vector2(TabletLayout.DesignWidth, TabletLayout.DesignHeight);

        // 平板外框
        var shell = NewImage(frame.transform, Shell, TabletLayout.Shell, Paper);

        // 标题 / 提示 / 返回
        NewText(frame.transform, Title, TitleRect, "平板", 34, Ink, TextAnchor.UpperLeft);
        NewText(frame.transform, Hint, HintRect, "Tab 关平板　·　Esc 返回桌面", 15, Muted, TextAnchor.UpperLeft);
        NewButton(frame.transform, Back, TabletLayout.BackButton, "返回桌面  /  Esc", false);

        BuildDesktop(frame.transform);
        BuildSettings(frame.transform);
        BuildReviews(frame.transform);
        BuildUnlocks(frame.transform);
        BuildSupply(frame.transform);
        BuildRanking(frame.transform);

        // 遮罩在 Frame 之前创建 → 兄弟顺序在 Frame 之下 → 画在框后面（正确：框盖住遮罩）。
        if (scrim == null || shell == null) Log.AppendLine("WARN: 遮罩或外框生成失败");
        return root;
    }

    // ─────────────────────────────────────────────────────────────── 桌面

    static void BuildDesktop(Transform frame)
    {
        var desktop = NewNode(frame, Desktop);
        Stretch((RectTransform)desktop.transform);

        for (int i = 0; i < 5; i++)
        {
            var tile = NewImage(desktop.transform, TilePrefix + i, TabletLayout.Tile(i), TileColor);
            // 方块本身要能点：背景 Image 即 targetGraphic，所以它必须参与射线。
            var image = tile.GetComponent<Image>();
            image.raycastTarget = true;
            var btn = tile.AddComponent<Button>();
            btn.targetGraphic = image;
            btn.transition = Selectable.Transition.Animation;
            AttachAnimator(tile);

            // 子节点坐标相对方块左上角。
            NewText(tile.transform, TileName, new Rect(16f, 18f, 164f, 36f), "", 24, Ink, TextAnchor.UpperLeft);
            NewText(tile.transform, TileBadge, new Rect(16f, 64f, 164f, 66f), "", 15, Muted, TextAnchor.UpperLeft);
        }
    }

    // ─────────────────────────────────────────────────────────────── 设置

    static void BuildSettings(Transform frame)
    {
        var page = NewPage(frame, SettingsPage);
        var card = NewImage(page.transform, Card, TabletLayout.AppCard, Paper);

        NewText(page.transform, SectionTitle, SettingsTitle, "店灯 / 环境音乐", 24, Ink, TextAnchor.UpperLeft);
        NewButton(page.transform, LightButton, LightButtonRect, "店灯", true);
        NewButton(page.transform, BgmButton, BgmButtonRect, "环境音乐", true);

        NewText(page.transform, VolumeCaption, VolumeCaptionRect,
            "音量（只影响环境音乐，不影响点击 / 完成 / 火情提示音）", 15, Muted, TextAnchor.UpperLeft);

        // 音量条：外层是底槽，内层 VolumeFill 由运行时代码改宽度。
        var bar = NewImage(page.transform, VolumeBar, VolumeBarRect, BarBack);
        var fill = NewImage(bar.transform, VolumeFill, new Rect(0f, 0f, 760f, 26f), Green);
        var fillRt = (RectTransform)fill.transform;
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.pivot = new Vector2(0f, 0.5f);
        fillRt.anchoredPosition = Vector2.zero;
        fillRt.sizeDelta = new Vector2(760f, 0f);
        fill.GetComponent<Image>().raycastTarget = false;
        bar.GetComponent<Image>().raycastTarget = false;

        NewText(page.transform, VolumeText, VolumeTextRect, "60 %", 24, Ink, TextAnchor.MiddleLeft);

        // I-43：四个档位 Button，不做 Slider。
        NewButton(page.transform, Vol0, Vol0Rect, "0", false);
        NewButton(page.transform, VolMinus, VolMinusRect, "-10", false);
        NewButton(page.transform, VolPlus, VolPlusRect, "+10", false);
        NewButton(page.transform, Vol100, Vol100Rect, "100", false);

        NewText(page.transform, Footer, SettingsFooterRect,
            "这些值存在本机：重开本轮不会恢复默认，退出游戏再进来也还在。\n"
            + "关灯只是把店里调暗，饼的熟 / 焦仍然靠颜色和提示音辨认。", 15, Muted, TextAnchor.UpperLeft);
    }

    // ─────────────────────────────────────────────────────────────── 评价

    static void BuildReviews(Transform frame)
    {
        var page = NewPage(frame, ReviewsPage);
        NewImage(page.transform, Card, TabletLayout.AppCard, Paper);

        NewText(page.transform, SectionTitle, SettingsTitle, "店铺评价", 24, Ink, TextAnchor.UpperLeft);
        NewText(page.transform, Summary, ReviewsSummaryRect, "", 18, Ink, TextAnchor.UpperLeft);

        // I-07：ScrollRect + 自动换行，不截断、不限条数。
        var scrollGo = NewNode(page.transform, Scroll);
        var scrollRt = (RectTransform)scrollGo.transform;
        Place(scrollRt, ReviewsScrollRect);
        var scroll = scrollGo.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 20f;

        // Viewport：必须有自己的 Image（raycastTarget=false 也行，但 ScrollRect 拖动要它接收射线）。
        var viewportGo = NewImage(scrollGo.transform, Viewport, new Rect(0f, 0f, ReviewsScrollRect.width, ReviewsScrollRect.height), new Color(1f, 1f, 1f, 0f));
        var viewportRt = (RectTransform)viewportGo.transform;
        Stretch(viewportRt);
        var viewportImage = viewportGo.GetComponent<Image>();
        viewportImage.raycastTarget = true;
        viewportGo.AddComponent<RectMask2D>();
        scroll.viewport = viewportRt;

        var contentGo = NewNode(viewportGo.transform, Content);
        var contentRt = (RectTransform)contentGo.transform;
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0f, ReviewsScrollRect.height);
        scroll.content = contentRt;

        // 模板行：运行时按条数克隆；本身不激活（TabletView 会再关一次）。
        var template = NewNode(contentGo.transform, ReviewTemplate);
        var templateRt = (RectTransform)template.transform;
        templateRt.anchorMin = new Vector2(0f, 1f);
        templateRt.anchorMax = new Vector2(1f, 1f);
        templateRt.pivot = new Vector2(0.5f, 1f);
        templateRt.anchoredPosition = Vector2.zero;
        templateRt.sizeDelta = new Vector2(0f, 60f);
        NewText(template.transform, ReviewHead, new Rect(0f, 0f, 1000f, 26f), "", 18, Ink, TextAnchor.UpperLeft);
        NewText(template.transform, ReviewBody, new Rect(0f, 28f, 1000f, 30f), "", 15, Muted, TextAnchor.UpperLeft);
        template.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────── 上新

    static void BuildUnlocks(Transform frame)
    {
        var page = NewPage(frame, UnlocksPage);
        NewImage(page.transform, Card, TabletLayout.AppCard, Paper);

        NewText(page.transform, SectionTitle, SettingsTitle, "上新与配方", 24, Ink, TextAnchor.UpperLeft);
        NewText(page.transform, Caption, UnlocksCaptionRect,
            "土豆开局就会；其余五项在教学后免费学会，点一次即可，不扣钱。", 15, Muted, TextAnchor.UpperLeft);

        for (int i = 0; i < 6; i++)
        {
            Rect row = TabletLayout.TabletUi.UnlockRow(i);
            var rowGo = NewImage(page.transform, RowPrefix + i, row, RowLocked);
            float localX = 0f;
            NewText(rowGo.transform, RowName, new Rect(localX + 16f, 11f, 520f, 30f), "", 18, Ink, TextAnchor.UpperLeft);
            NewText(rowGo.transform, RowStatus, new Rect(localX + 640f, 11f, 250f, 30f), "", 15, Muted, TextAnchor.UpperLeft);
            // 行内按钮用 prefab 实例：位置相对行（行宽 1034，按钮在 x=890..1020）。
            NewButtonUnder(rowGo.transform, RowAction, new Rect(890f, 4f, 130f, 42f), "学会", false);
        }

        NewText(page.transform, Footer, UnlocksFooterRect,
            "中盆 / 大盆等更大容量的器具属于后续版本，本期只在这里预告。", 15, Muted, TextAnchor.UpperLeft);
    }

    // ─────────────────────────────────────────────────────────────── 订货

    static void BuildSupply(Transform frame)
    {
        var page = NewPage(frame, SupplyPage);
        NewImage(page.transform, Card, TabletLayout.AppCard, Paper);

        NewText(page.transform, SectionTitle, SettingsTitle, "订货与送货", 24, Ink, TextAnchor.UpperLeft);
        NewText(page.transform, Caption, SupplyCaptionRect,
            "面粉 1 包 20 条 · 可用 4 次；其余 1 包 20 条 · 可用 2 次。下单后箱子直接出现在补货窗。", 15, Muted, TextAnchor.UpperLeft);

        for (int i = 0; i < 7; i++)
        {
            Rect row = TabletLayout.TabletUi.SupplyRow(i);
            var rowGo = NewImage(page.transform, RowPrefix + i, row, RowNeutral);
            NewText(rowGo.transform, RowName, new Rect(14f, 7f, 300f, 28f), "", 18, Ink, TextAnchor.UpperLeft);
            NewText(rowGo.transform, RowPrice, new Rect(320f, 9f, 180f, 24f), "20 条 / 包", 15, Muted, TextAnchor.UpperLeft);
            NewText(rowGo.transform, RowStock, new Rect(500f, 9f, 200f, 24f), "", 15, Muted, TextAnchor.UpperLeft);
            NewButtonUnder(rowGo.transform, RowMinus, new Rect(716f, 3f, 44f, 36f), "-", false);
            NewText(rowGo.transform, RowQty, new Rect(766f, 7f, 80f, 28f), "0 包", 18, Ink, TextAnchor.UpperLeft);
            NewButtonUnder(rowGo.transform, RowPlus, new Rect(852f, 3f, 44f, 36f), "+", false);
        }

        NewText(page.transform, Total, SupplyTotalRect, "合计 —", 18, Ink, TextAnchor.UpperLeft);
        NewText(page.transform, Note, SupplyNoteRect, "", 15, Muted, TextAnchor.UpperLeft);
        NewButton(page.transform, Submit, SupplySubmitRect, "下单", false);
    }

    // ─────────────────────────────────────────────────────────────── 排行

    static void BuildRanking(Transform frame)
    {
        var page = NewPage(frame, RankingPage);
        NewImage(page.transform, Card, TabletLayout.AppCard, Paper);

        NewText(page.transform, SectionTitle, SettingsTitle, "本地排行", 24, Ink, TextAnchor.UpperLeft);
        NewText(page.transform, Big, RankingBigRect, "", 34, Ink, TextAnchor.UpperLeft);
        NewText(page.transform, Body, RankingBodyRect, "", 18, Ink, TextAnchor.UpperLeft);
    }

    // ───────────────────────────────────────────────────────── 节点构造工具

    /// <summary>一个软件页的容器：铺满设计框（子节点因此可以直接用设计坐标），默认隐藏。</summary>
    static GameObject NewPage(Transform frame, string name)
    {
        var page = NewNode(frame, name);
        Stretch((RectTransform)page.transform);
        page.SetActive(false);
        return page;
    }

    static GameObject NewNode(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static GameObject NewImage(Transform parent, string name, Rect design, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, design);
        var image = go.AddComponent<Image>();
        image.sprite = white;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return go;
    }

    static void NewText(Transform parent, string name, Rect design, string value, int size, Color color, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, design);
        var text = go.AddComponent<Text>();
        text.text = value;
        text.font = null;                 // §5.4：中文运行时注入
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
    }

    /// <summary>按设计坐标（左上原点、y 向下）摆放一个 RectTransform。</summary>
    static void Place(RectTransform rt, Rect design)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(design.x, -design.y);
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

    /// <summary>实例化 S1 的 Button.prefab（Transition=Animation + ButtonAnim.controller）。</summary>
    static GameObject NewButton(Transform parent, string name, Rect design, string label, bool primary)
    {
        return NewButtonUnder(parent, name, design, label, primary);
    }

    static GameObject NewButtonUnder(Transform parent, string name, Rect design, string label, bool primary)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, parent);
        go.name = name;
        Place((RectTransform)go.transform, design);

        var image = go.GetComponent<Image>();
        if (image != null)
        {
            // 主按钮用深绿（Button.prefab 的 Normal），次按钮用浅灰底 + 深色字。
            image.color = primary ? Green : Secondary;
            image.raycastTarget = true;
        }
        var text = go.transform.Find(Label);
        if (text != null)
        {
            var t = text.GetComponent<Text>();
            t.text = label;
            t.color = primary ? new Color(0.99f, 0.97f, 0.90f) : Ink;
            t.fontSize = 18;
        }
        return go;
    }

    static void AttachAnimator(GameObject go)
    {
        // 桌面方块也要有五个状态的反馈（M-05），复用 S1 的 controller 与动画。
        var animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(UiDir + "/ButtonAnim.controller");
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null || layer < 0) return;
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    static void WriteLog()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S2"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "s2-build.txt"), Log.ToString(), new UTF8Encoding(false));
    }
}
