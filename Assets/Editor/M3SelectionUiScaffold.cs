using System;
using System.Collections.Generic;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 选猫页 UI 骨架的只读/一次性装配入口。它只给模板补 Animator 与 CanvasGroup，
/// 不改正式 JSON、按钮 controller、业务脚本或点击监听；已有模板原样加载，不覆盖。
/// 动画 controller 与通用装配由 M3UiScaffoldAssets 共用提供。
/// </summary>
public static class M3SelectionUiScaffold
{
    public const string PrefabPath = M3SelectionAssetHandoff.TemplatePath;

    const string MenuPath = "Meow Kitchen/M3 接入/UI 预制体/打开选猫页骨架";

    /// <summary>
    /// 先确保共用动画资产存在。目标模板已存在时直接返回，绝不改盘上内容；
    /// 仅首次创建时给根、四个 Selected 与按钮补 Animator 设置后按同一路径保存。
    /// </summary>
    public static GameObject CreateOrLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[MeowKitchen][M3 UI] Play Mode 中不能创建或打开选猫页骨架。");
            return null;
        }

        try
        {
            M3UiScaffoldAssets.EnsureAnimationAssets();
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 UI] 共用动画资产创建失败：" + error);
            return null;
        }

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        // 文件存在但尚未导入时先同步导入并尝试返回，仍无法读取才拒绝覆盖。
        if (System.IO.File.Exists(System.IO.Path.GetFullPath(PrefabPath)))
        {
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;
            Debug.LogError("[MeowKitchen][M3 UI] 目标 prefab 文件已存在但无法加载，拒绝覆盖：" + PrefabPath);
            return null;
        }

        GameObject generated = M3SelectionAssetHandoff.CreateOrReplaceTemplate(PrefabPath, false, false);
        if (generated == null) return null;

        string guidBefore = AssetDatabase.AssetPathToGUID(PrefabPath);
        GameObject contents = null;
        try
        {
            contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (contents == null)
                throw new InvalidOperationException("PrefabUtility.LoadPrefabContents 返回空：" + PrefabPath);

            ConfigureGeneratedTemplate(contents);

            bool savedSuccessfully;
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out savedSuccessfully);
            if (!savedSuccessfully)
                throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset 保存失败：" + PrefabPath);

            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
            string guidAfter = AssetDatabase.AssetPathToGUID(PrefabPath);
            if (!string.IsNullOrEmpty(guidBefore)
                && !string.Equals(guidBefore, guidAfter, StringComparison.Ordinal))
                throw new InvalidOperationException("保存后 prefab GUID 发生变化：" + guidBefore + " -> " + guidAfter);

            GameObject reloaded = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (reloaded == null)
                throw new InvalidOperationException("保存后无法重新加载 prefab：" + PrefabPath);

            Selection.activeObject = reloaded;
            Debug.Log("[MeowKitchen][M3 UI] 已生成选猫页骨架并挂接表现 Animator：" + PrefabPath);
            return reloaded;
        }
        catch (Exception error)
        {
            Debug.LogError("[MeowKitchen][M3 UI] 选猫页骨架装配失败：" + error);
            return null;
        }
        finally
        {
            if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>
    /// 只读检查模板页面、根/Selected/全部按钮的 controller，以及所有 Animator 的播放设置。
    /// 页面检查允许模板标记，因为本资产是可编辑模板而非正式交付页。
    /// </summary>
    public static bool Validate(GameObject page, out string[] problems)
    {
        var issues = new List<string>();
        if (page == null)
        {
            problems = new[] { "选猫页骨架为空。" };
            return false;
        }

        string[] pageIssues;
        if (!M3SelectionAssetHandoff.ValidatePage(page, true, out pageIssues))
            issues.AddRange(pageIssues);

        RuntimeAnimatorController pageController = LoadController(M3UiScaffoldAssets.PageControllerPath, issues);
        RuntimeAnimatorController selectedController = LoadController(M3UiScaffoldAssets.SelectedControllerPath, issues);
        RuntimeAnimatorController buttonController = LoadController(M3SelectionAssetHandoff.ButtonAnimPath, issues);

        ValidateAnimator(page.GetComponent<Animator>(), "页面根", pageController, issues);

        for (int i = 0; i < M3SelectionAssets.AllPlayerIds.Length; i++)
        {
            PlayerId id = M3SelectionAssets.AllPlayerIds[i];
            Transform card = FindUnique(page.transform, id.ToString());
            if (card == null) continue;

            Transform selected = FindUnique(card, "Selected");
            if (selected == null) continue;

            if (selected.GetComponent<CanvasGroup>() == null)
                issues.Add(id + ".Selected 缺 CanvasGroup。");
            ValidateAnimator(selected.GetComponent<Animator>(), id + ".Selected", selectedController, issues);

            bool shouldBeSelected = id == PlayerId.OrangeWhite;
            if (selected.gameObject.activeSelf != shouldBeSelected)
                issues.Add(id + ".Selected 的默认显隐应沿用 OrangeWhite（当前 activeSelf="
                    + selected.gameObject.activeSelf + "）。");
        }

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            ValidateAnimator(button.GetComponent<Animator>(), PathOf(button.transform), buttonController, issues);
        }

        problems = issues.ToArray();
        return problems.Length == 0;
    }

    [MenuItem(MenuPath, false, 10)]
    public static void OpenSelectionUiScaffoldMenu()
    {
        GameObject page = CreateOrLoad();
        if (page == null)
        {
            EditorUtility.DisplayDialog("M3 UI 预制体",
                "未能创建或加载选猫页骨架：\n" + PrefabPath + "\n\n请查看 Console 中的错误。", "好");
            return;
        }

        string[] problems;
        bool valid = Validate(page, out problems);
        if (!valid)
            Debug.LogWarning("[MeowKitchen][M3 UI] 选猫页骨架检查未通过：\n" + string.Join("\n", problems));

        Selection.activeObject = page;
        if (!M3SelectionAssetHandoff.OpenInPrefabStage(PrefabPath))
        {
            EditorUtility.DisplayDialog("M3 UI 预制体",
                "骨架已加载，但 Prefab Stage 打开失败：\n" + PrefabPath, "好");
            return;
        }

        if (!valid)
            EditorUtility.DisplayDialog("M3 UI 预制体",
                "已在 Prefab Stage 打开骨架，但检查未通过；问题已写入 Console。", "好");
    }

    static void ConfigureGeneratedTemplate(GameObject page)
    {
        M3UiScaffoldAssets.AttachAnimator(page, M3UiScaffoldAssets.PageControllerPath);

        for (int i = 0; i < M3SelectionAssets.AllPlayerIds.Length; i++)
        {
            PlayerId id = M3SelectionAssets.AllPlayerIds[i];
            Transform card = FindUnique(page.transform, id.ToString());
            if (card == null)
                throw new InvalidOperationException("缺少唯一卡片节点：" + id);

            Transform selected = FindUnique(card, "Selected");
            if (selected == null)
                throw new InvalidOperationException("缺少唯一选中态节点：" + id + "/Selected");

            CanvasGroup group = selected.GetComponent<CanvasGroup>();
            if (group == null) group = selected.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;

            M3UiScaffoldAssets.AttachAnimator(selected.gameObject, M3UiScaffoldAssets.SelectedControllerPath);
            selected.gameObject.SetActive(id == PlayerId.OrangeWhite);
        }

        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            Animator buttonAnimator = button.GetComponent<Animator>();
            if (buttonAnimator == null || buttonAnimator.runtimeAnimatorController == null)
                M3UiScaffoldAssets.AttachAnimator(button.gameObject, M3SelectionAssetHandoff.ButtonAnimPath);
        }

        Animator[] animators = page.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++) ApplyUnscaledAnimation(animators[i]);
    }

    static RuntimeAnimatorController LoadController(string path, List<string> issues)
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (controller == null) issues.Add("缺少动画 controller：" + path);
        return controller;
    }

    static void ValidateAnimator(Animator animator, string where,
        RuntimeAnimatorController expectedController, List<string> issues)
    {
        if (animator == null)
        {
            issues.Add(where + " 缺 Animator。");
            return;
        }

        if (animator.runtimeAnimatorController == null)
            issues.Add(where + " 的 Animator 缺 controller。");
        else if (expectedController != null && animator.runtimeAnimatorController != expectedController)
            issues.Add(where + " 的 Animator controller 应为 " + expectedController.name + "。");

        if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
            issues.Add(where + " 的 Animator updateMode 应为 UnscaledTime。");
        if (animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            issues.Add(where + " 的 Animator cullingMode 应为 AlwaysAnimate。");
        if (animator.applyRootMotion)
            issues.Add(where + " 的 Animator applyRootMotion 应为 false。");
    }

    static void ApplyUnscaledAnimation(Animator animator)
    {
        if (animator == null) return;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
    }

    static Transform FindUnique(Transform root, string name)
    {
        if (root == null) return null;
        var matches = new List<Transform>();
        Collect(root, name, matches);
        return matches.Count == 1 ? matches[0] : null;
    }

    static void Collect(Transform root, string name, List<Transform> matches)
    {
        if (root.name == name) matches.Add(root);
        for (int i = 0; i < root.childCount; i++) Collect(root.GetChild(i), name, matches);
    }

    static string PathOf(Transform transform)
    {
        var names = new List<string>();
        Transform cursor = transform;
        while (cursor != null)
        {
            names.Add(cursor.name);
            cursor = cursor.parent;
        }
        names.Reverse();
        return string.Join("/", names.ToArray());
    }
}
