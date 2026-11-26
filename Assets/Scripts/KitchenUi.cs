using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001：把 <c>Assets/Resources/UI/</c> 的 prefab 装进运行时的唯一入口。
    ///
    /// 为什么是运行时加载而不是把 Canvas 摆进场景：<see cref="PrototypeBuild"/>.<c>Prepare()</c>
    /// 每次都用 <c>NewScene(EmptyScene, Single)</c> + <c>SaveScene</c> 重建
    /// <c>Assets/Scenes/FirstOrder.unity</c>，手工摆进场景的物体会被抹掉（<c>I-30</c>）。
    /// 所以场景里只有一个 <see cref="KitchenGame"/>，UI 由它在 <c>Awake</c> 里从 Resources 拉起来。
    ///
    /// 三条与判据直接相关的不变式：
    ///   1. 整棵 UI 在 <c>UI</c> 层（第 5 层）且**没有任何 Collider**（<c>I-34</c>）——
    ///      <see cref="KitchenGame.FindFocus"/> 的射线只排除 <c>Ignore Raycast</c>，
    ///      3D 选中不吃掉 UI 靠的是「UI 元素没有 Collider」，不是 LayerMask。
    ///   2. <c>Canvas</c> 必须 <c>Screen Space - Overlay</c>（<c>I-25</c>），
    ///      <c>CanvasScaler</c> 固定 1440×900 + <c>Expand</c>（<c>I-48</c>）。
    ///   3. 光标只由 <see cref="KitchenGame.RefreshCursor"/> 写，本文件一次都不碰 <c>Cursor</c>。
    /// </summary>
    public static class KitchenUi
    {
        public const string CanvasResource = "UI/Canvas";
        public const string EventSystemResource = "UI/EventSystem";
        public const string TabletResource = "UI/Tablet";
        public const string HudResource = "UI/Hud";
        public const string IntroResource = "UI/Intro";
        public const string PauseResource = "UI/PauseMenuPage";
        /// <summary>选猫页回退按钮使用的共享按钮 prefab；与 Intro/Pause 同一套样式。</summary>
        public const string ButtonResource = "UI/Button";

        /// <summary>
        /// 装 UI。参数无效，或缺少 Canvas / Tablet prefab 时返回 null；其他已读取的 prefab 缺失时跳过安装，不抛异常。
        /// <paramref name="root"/> 是 <see cref="KitchenGame"/> 所在的场景对象，UI 会挂在它下面。
        /// </summary>
        public static TabletView Install(KitchenGame game, Transform root)
        {
            if (game == null || root == null) return null;

            var canvasPrefab = Resources.Load<GameObject>(CanvasResource);
            if (canvasPrefab == null)
            {
                Debug.LogWarning("[MeowKitchen] 缺少 Resources/" + CanvasResource + ".prefab，UI 未安装。");
                return null;
            }

            GameObject canvasGo = UnityEngine.Object.Instantiate(canvasPrefab, root, false);
            canvasGo.name = "UI Canvas (Overlay)";
            var canvas = canvasGo.GetComponent<Canvas>();
            var scaler = canvasGo.GetComponent<CanvasScaler>();

            // I-34：整棵子树统一到 UI 层；prefab 上已经设过，这里再兜一次（父节点层级不影响子节点）。
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) SetLayerRecursive(canvasGo, uiLayer);

            var esPrefab = Resources.Load<GameObject>(EventSystemResource);
            if (esPrefab != null)
            {
                GameObject esGo = UnityEngine.Object.Instantiate(esPrefab, root, false);
                esGo.name = "UI EventSystem";
                if (uiLayer >= 0) SetLayerRecursive(esGo, uiLayer);
            }

            OpeningUiAssets opening = game.OpeningUiEnabled ? game.openingUiAssets : null;
            // S3：先装常驻 HUD，再装平板，确保模态平板始终盖在 HUD 之上。
            bool useArtistHud = opening != null && opening.cookingHud;
            // The production opening flow has no legacy HUD instance, including behind selection.
            var hudPrefab = useArtistHud ? null : Resources.Load<GameObject>(HudResource);
            if (hudPrefab != null)
            {
                GameObject hudGo = UnityEngine.Object.Instantiate(hudPrefab, canvasGo.transform, false);
                hudGo.name = "Hud";
                if (uiLayer >= 0) SetLayerRecursive(hudGo, uiLayer);
                var hud = hudGo.GetComponent<HudView>();
                if (hud == null) hud = hudGo.AddComponent<HudView>();
                hud.Bind(game, canvas, scaler);
                if (opening != null) hud.HideBeforeOpening();
                game.hudView = hud;
            }
            else if (!useArtistHud) Debug.LogWarning("[MeowKitchen] 缺少 Resources/" + HudResource + ".prefab，HUD 未安装。");

            var tabletPrefab = opening != null ? opening.tablet : Resources.Load<GameObject>(TabletResource);
            TabletView view = null;
            if (tabletPrefab == null)
            {
                Debug.LogWarning("[MeowKitchen] 缺少 Resources/" + TabletResource + ".prefab，平板页未安装。");
            }
            else
            {
                GameObject tabletGo = UnityEngine.Object.Instantiate(tabletPrefab, canvasGo.transform, false);
                tabletGo.name = "Tablet";
                if (uiLayer >= 0) SetLayerRecursive(tabletGo, uiLayer);
                view = tabletGo.GetComponent<TabletView>();
                if (view == null) view = tabletGo.AddComponent<TabletView>();
                view.Bind(game, canvas, scaler);
                if (opening != null && opening.tabletDesktop)
                    game.InstallTabletDesktop(canvas, view, opening.tabletDesktop);
                game.InstallRankingsUi(canvas, view);
                game.InstallReviewsUi(canvas, view);
                game.InstallNewItemsUi(canvas, view);
                game.InstallOrderingUi(canvas, view);
            }

            // M4-S1：冷冻柜整页和 HUD/平板同一 Canvas，先装好再进开场/选猫分支。
            game.InstallColdStorage(canvas, scaler);
            game.InstallCookbook(canvas);

            // S4：开场、暂停菜单位于平板之上，沿用旧 OnGUI 的页面优先级。
            if (opening != null && opening.cookingHud)
                game.InstallCookingHud(canvas, opening.cookingHud);
            game.InstallProcessingUi(canvas);
            // M4-T1/T2：首日教程叠层与模态；安装在 HUD 之上、暂停/平板之下。
            game.InstallFirstDayTutorial(canvas, scaler);
            if (opening != null && opening.settings)
                game.InstallSettingsUi(canvas, view, opening.settings);
            if (opening == null)
                game.introView = InstallShiftMenu(IntroResource, "Intro", game, canvas, scaler, uiLayer);
            else
            {
                var front = new GameObject("Opening menus", typeof(RectTransform));
                var rect = (RectTransform)front.transform;
                rect.SetParent(canvasGo.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                game.openingMenu = front.AddComponent<OpeningMenuView>();
                game.openingMenu.Bind(game, opening);
                if (uiLayer >= 0) SetLayerRecursive(front, uiLayer);
            }
            game.pauseView = InstallShiftMenu(PauseResource, "Pause", game, canvas, scaler, uiLayer);

            // M3-D3：结束两态只装在 formalWorld 的同一 Canvas 下。结束层插在 Pause 之前，
            // 让正式暂停/重开确认在结束时仍保持最高优先级；旧模式不创建、层级不变。
            if (game.formalWorld || opening != null)
            {
                GameObject endGo = new GameObject(EndShiftView.RootName, typeof(RectTransform));
                endGo.transform.SetParent(canvas.transform, false);
                if (game.pauseView != null)
                    endGo.transform.SetSiblingIndex(game.pauseView.transform.GetSiblingIndex());
                if (uiLayer >= 0) SetLayerRecursive(endGo, uiLayer);
                EndShiftView endView = endGo.AddComponent<EndShiftView>();
                game.endShiftView = endView;
                endView.Bind(game, canvas, scaler);

                // M3-D2：四卡选猫页仍是正式开局的唯一首页；最后装配，盖在结束层与暂停页之上。
                // A2 结束页与选猫页都挂在同一 Canvas 下，不另建 Canvas 或 Collider。
                GameObject catGo = new GameObject(CatSelectionView.RootName, typeof(RectTransform));
                catGo.transform.SetParent(canvas.transform, false);
                if (uiLayer >= 0) SetLayerRecursive(catGo, uiLayer);
                if (opening != null && opening.catSelection.GetComponent<NiniUI.FishSelectionPage>())
                {
                    var rect = (RectTransform)catGo.transform;
                    rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    game.fishOpening = catGo.AddComponent<FishOpeningAdapter>();
                    game.fishOpening.Bind(game, canvas, opening.catSelection);
                    return view;
                }
                CatSelectionView selection = catGo.AddComponent<CatSelectionView>();
                // 先挂到 game 再 Bind：Bind 内的首次 Refresh 会立即走核心的 Owner/PresentationReady 门。
                game.catSelectionView = selection;
                selection.Bind(game, canvas, scaler, opening?.catSelection);
            }

            return view;
        }

        static ShiftMenuView InstallShiftMenu(string resource, string name, KitchenGame game,
            Canvas canvas, CanvasScaler scaler, int layer)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null)
            {
                Debug.LogWarning("[MeowKitchen] 缺少 Resources/" + resource + ".prefab，" + name + " 页面未安装。");
                return null;
            }
            GameObject page;
            if(resource==PauseResource)
            {
                page=new GameObject(name,typeof(RectTransform));
                var host=(RectTransform)page.transform;host.SetParent(canvas.transform,false);
                host.anchorMin=Vector2.zero;host.anchorMax=Vector2.one;host.offsetMin=host.offsetMax=Vector2.zero;
                UnityEngine.Object.Instantiate(prefab,host,false);
            }
            else page = UnityEngine.Object.Instantiate(prefab, canvas.transform, false);
            page.name = name;
            if (layer >= 0) SetLayerRecursive(page, layer);
            var view = page.GetComponent<ShiftMenuView>();
            if (view == null) view = page.AddComponent<ShiftMenuView>();
            view.Bind(game, canvas, scaler);
            return view;
        }

        /// <summary>I-34 的自检：UI 子树里出现任何 Collider 都会让 3D 选中被吃掉。</summary>
        public static int CountColliders(GameObject uiRoot)
        {
            if (uiRoot == null) return 0;
            return uiRoot.GetComponentsInChildren<Collider>(true).Length;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null || layer < 0) return;
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
