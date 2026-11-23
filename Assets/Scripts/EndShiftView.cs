using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D3 / A2：正式首日结束两态的 uGUI 视图。
    ///
    /// 边界：
    ///   1. 只装进 <see cref="KitchenUi"/> 已创建的唯一 Canvas，仅 formalWorld 安装；
    ///      不新建 Canvas / Collider / IMGUI，也不改模型、钱、订单或评价已读。
    ///   2. AwaitFinalMoney 只显示未收款提示与排名 999，不制造暂停，也不挡住出餐口的收款操作。
    ///      正式页接入 AwaitPanel 时，整棵正式页子树的 Graphic 都关闭射线、CanvasGroup 不拦点击。
    ///   3. EndOptions 才显示 TXT-END-02 与“查看评价 / 店铺排行 / 重新体验 / 退出”；
    ///      前两项走核心 OpenEndReviews / OpenEndRanking，重新体验走 Replay，
    ///      退出只发既有 M3UiCommand.Quit。
    ///   4. A2 正式页一个 prefab 承接两态：AwaitPanel（AwaitMessage/AwaitRank）与
    ///      EndOptionsPanel（DayMessage/ShopName/RankMessage + 四按钮）。未交付或校验失败时
    ///      才用下面的程序合同壳；壳只用于缺件诊断与按钮可操作，不是正式美术。
    /// </summary>
    public class EndShiftView : MonoBehaviour
    {
        public const string RootName = "End Shift (A2 contract)";
        public const string FormalPageNodeName = "A2 Formal End Page";

        const float PanelWidth = 1040f;
        const float PanelHeight = 620f;
        const float ButtonWidth = 226f;
        const float ButtonHeight = 56f;
        const float ButtonGap = 12f;
        const float AwaitWidth = 920f;
        const float AwaitHeight = 220f;

        static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f);
        static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f);
        static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.98f);
        static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f);
        static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);
        static readonly Color Secondary = new Color(0.87f, 0.88f, 0.80f);
        static readonly Color ScrimColor = new Color(0.10f, 0.16f, 0.13f, 0.72f);

        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform root;
        RectTransform contentRoot;
        bool built;

        RectTransform awaitPanel;
        Text awaitMessage, awaitRank;

        RectTransform fallbackEndRoot;
        RectTransform fallbackPanel;
        Text dayMessage, shopName, rankMessage, statusText;
        Button reviewsButton, rankingButton, replayButton, quitButton;
        Button nextDayButton;

        M3EndAssets assets;
        bool assetsLoaded;
        bool formalAttempted;
        GameObject formalPage;
        RectTransform formalAwaitPanel, formalEndOptionsPanel;
        Text formalAwaitMessage, formalAwaitRank;
        Text formalDayMessage, formalShopName, formalRankMessage, formalStatus;
        Button formalReviews, formalRanking, formalReplay, formalQuit;

        // 正式页原始射线/CanvasGroup 状态：AwaitFinalMoney 全部关闭，EndOptions 恢复。
        readonly List<Graphic> formalGraphics = new List<Graphic>();
        readonly List<bool> formalGraphicRaycast = new List<bool>();
        readonly List<CanvasGroup> formalGroups = new List<CanvasGroup>();
        readonly List<bool> formalGroupBlocks = new List<bool>();
        readonly List<bool> formalGroupInteractable = new List<bool>();
        bool formalRaycastsBlocked;

        readonly List<string> deliveryIssues = new List<string>();
        Font lastInjectedFont;

        /// <summary>本视图绑定的唯一游戏；未 Bind 或换绑被拒时为 null。</summary>
        public KitchenGame Owner { get; private set; }

        /// <summary>A2 配置可读、正式页已交付并通过结构校验时为 true；不影响合同壳按钮。</summary>
        public bool PresentationReady { get; private set; }

        /// <summary>逐项可读的 A2 缺件/结构失败清单；正常刷新只读，不写模型。</summary>
        public IReadOnlyList<string> DeliveryIssues { get { return deliveryIssues; } }

        /// <summary>当前结束覆盖层是否显示；供自动检查读取。</summary>
        public bool IsVisible { get; private set; }
        /// <summary>最近一次刷新读到的日末阶段；非结束阶段时为 SelectCat/Playing。</summary>
        public DayPhase VisiblePhase { get; private set; }
        /// <summary>是否有可用的正式 A2 页面；false 时使用程序合同壳。</summary>
        public bool FormalPageInstalled { get { return formalPage != null; } }

        public RectTransform Frame { get { return fallbackPanel; } }
        public Canvas Canvas { get { return canvas; } }
        public CanvasScaler Scaler { get { return scaler; } }

        void LateUpdate()
        {
            if (game != null) Refresh();
        }

        /// <summary>
        /// 注入本局游戏和共享 Canvas。只接受第一次绑定；换绑其他 KitchenGame 会被拒绝。
        /// </summary>
        public void Bind(KitchenGame owner, Canvas ownerCanvas, CanvasScaler ownerScaler, GameObject playtestPrefab = null)
        {
            if (owner == null)
            {
                Debug.LogWarning("[MeowKitchen][M3 A2] EndShiftView.Bind 收到空 KitchenGame，忽略。");
                return;
            }
            if (Owner != null && Owner != owner)
            {
                Debug.LogError("[MeowKitchen][M3 A2] EndShiftView 已绑定另一局 KitchenGame，拒绝重复绑定。");
                return;
            }

            game = owner;
            Owner = owner;
            canvas = ownerCanvas;
            scaler = ownerScaler;

            EnsureBuilt();
            if (playtestPrefab)
            {
                InstallPage(playtestPrefab);
                PresentationReady = formalPage != null;
            }
            else LoadContract();
            InjectFont();
            Refresh();
        }

        /// <summary>
        /// 只把只读核心事实映射到显隐和文字/按钮状态。这里不收钱、不写订单、不标评价已读，
        /// 也不改 menuOpen、timeScale 或任何暂停源。
        /// </summary>
        public void Refresh()
        {
            if (game == null || !built) return;

            if (!game.formalWorld && !game.OpeningUiEnabled)
            {
                ApplyVisibility(false, DayPhase.SelectCat);
                return;
            }

            DayPhase phase = game.CurrentDayPhase;
            bool endPhase = game.EndStateVisible &&
                            (phase == DayPhase.AwaitFinalMoney || phase == DayPhase.EndOptions);
            // 平板打开或暂停/重开确认出现时，结束层先让位，关闭后 LateUpdate 会按同一状态恢复。
            bool suppressed = game.PlayerSelectionOpen || game.tablet.IsOpen ||
                              game.menuOpen || game.confirmRestart;
            bool show = endPhase && !suppressed;
            ApplyVisibility(show, phase);
            if (!show) return;

            bool unpaid = phase == DayPhase.AwaitFinalMoney;
            bool formal = formalPage != null;
            // 两种结束态都能接正式 A2：未收态只开 AwaitPanel，EndOptions 只开 EndOptionsPanel；
            // 正式页缺件时才回落到程序合同壳。
            SetActive(awaitPanel, unpaid && !formal);
            SetActive(fallbackEndRoot, !unpaid && !formal);
            SetActive(formalPage, formal);
            if (formal)
            {
                SetActive(formalAwaitPanel, unpaid);
                SetActive(formalEndOptionsPanel, !unpaid);
            }

            if (unpaid) RefreshUnpaid();
            else RefreshOptions();

            ClearHiddenSelection();
        }

        void ApplyVisibility(bool visible, DayPhase phase)
        {
            IsVisible = visible;
            VisiblePhase = phase;
            SetActive(contentRoot, visible);
            if (!visible)
            {
                if (nextDayButton != null) nextDayButton.gameObject.SetActive(false);
                ClearHiddenSelection();
            }
        }

        void RefreshUnpaid()
        {
            string message = game.DayEndMessage;
            if (string.IsNullOrEmpty(message)) message = DayFlowState.EndUnpaidText;
            string rank = game.DayRankMessage;
            if (string.IsNullOrEmpty(rank))
                rank = DayFlowState.FormatRankText(999, game.ShopDisplayName);

            // 未收态：正式页整棵子树的 Graphic 不接收射线、CanvasGroup 不拦点击也不可交互，
            // 保证出餐口收款照常；这里不写任何暂停源。
            SetFormalRaycastsBlocked(true);
            if (nextDayButton != null) nextDayButton.gameObject.SetActive(false);
            if (formalPage != null)
            {
                SetText(formalAwaitMessage, message);
                SetText(formalAwaitRank, rank);
            }
            else
            {
                SetText(awaitMessage, message);
                SetText(awaitRank, rank);
            }
        }

        void RefreshOptions()
        {
            // EndOptions：恢复正式页自己的按钮射线与 CanvasGroup 设置。
            SetFormalRaycastsBlocked(false);
            string shop = game.ShopDisplayName;
            string paid = game.DayEndMessage;
            if (string.IsNullOrEmpty(paid)) paid = DayFlowState.FormatPaidText(shop);
            string rank = game.DayRankMessage;
            if (string.IsNullOrEmpty(rank)) rank = DayFlowState.FormatRankText(999, shop);

            if (formalPage != null)
            {
                SetText(formalDayMessage, paid);
                SetText(formalShopName, shop);
                SetText(formalRankMessage, rank);
                SetText(formalStatus, string.Empty);
            }
            else
            {
                SetText(dayMessage, paid);
                SetText(shopName, shop);
                SetText(rankMessage, rank);
                SetText(statusText, BuildFallbackStatus());
            }

            SetButton(reviewsButton, true);
            SetButton(rankingButton, true);
            SetButton(replayButton, true);
            SetButton(quitButton, true);
            SetButton(formalReviews, true);
            SetButton(formalRanking, true);
            SetButton(formalReplay, true);
            SetButton(formalQuit, true);

            bool showNextDay = game != null && game.formalWorld;
            if (showNextDay) EnsureNextDayButton();
            if (nextDayButton != null)
            {
                nextDayButton.gameObject.SetActive(showNextDay);
                if (showNextDay) nextDayButton.transform.SetAsLastSibling();
                SetButton(nextDayButton, showNextDay);
            }
        }

        void EnsureNextDayButton()
        {
            if (nextDayButton != null || contentRoot == null) return;
            nextDayButton = CreateButton(contentRoot, "NextDayButton");
            SetBottomCenter((RectTransform)nextDayButton.transform, 260f, 56f, 0f, 24f);
            SetButtonLabel(nextDayButton, "开始下一天", 19);
            nextDayButton.onClick.RemoveAllListeners();
            nextDayButton.onClick.AddListener(OnNextDayClicked);
        }

        /// <summary>
        /// AwaitFinalMoney 时正式页不可挡厨房：所有 Graphic 不接收射线，CanvasGroup 不拦点击也不可交互；
        /// EndOptions 恢复交付页自己的设置。只改视图射线状态，不改暂停源、模型或已读。
        /// </summary>
        void SetFormalRaycastsBlocked(bool blocked)
        {
            if (formalPage == null || formalRaycastsBlocked == blocked) return;
            formalRaycastsBlocked = blocked;

            if (blocked)
            {
                for (int i = 0; i < formalGraphics.Count; i++)
                    if (formalGraphics[i] != null) formalGraphics[i].raycastTarget = false;
                for (int i = 0; i < formalGroups.Count; i++)
                {
                    if (formalGroups[i] == null) continue;
                    formalGroups[i].interactable = false;
                    formalGroups[i].blocksRaycasts = false;
                }
                return;
            }

            for (int i = 0; i < formalGraphics.Count; i++)
                if (formalGraphics[i] != null) formalGraphics[i].raycastTarget = formalGraphicRaycast[i];
            for (int i = 0; i < formalGroups.Count; i++)
            {
                if (formalGroups[i] == null) continue;
                formalGroups[i].interactable = formalGroupInteractable[i];
                formalGroups[i].blocksRaycasts = formalGroupBlocks[i];
            }
        }

        void EnsureBuilt()
        {
            if (built) return;
            RectTransform self = transform as RectTransform;
            if (self == null)
            {
                Debug.LogError("[MeowKitchen][M3 A2] EndShiftView 宿主缺少 RectTransform，结束页未建立。");
                return;
            }

            built = true;
            root = self;
            Stretch(root);

            contentRoot = CreateRect("Content", transform);
            Stretch(contentRoot);

            BuildAwaitStrip();
            BuildFallbackEndPage();
            contentRoot.gameObject.SetActive(false);
        }

        void BuildAwaitStrip()
        {
            awaitPanel = CreateRect("AwaitPanel", contentRoot);
            SetBottomCenter(awaitPanel, AwaitWidth, AwaitHeight, 0f, 28f);

            Image background = AddImage(awaitPanel, Paper);
            background.raycastTarget = false;
            CanvasGroup group = awaitPanel.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            awaitMessage = CreateText(awaitPanel, "AwaitMessage", string.Empty, 20,
                TextAnchor.MiddleCenter, Ink, 28f, 22f, AwaitWidth - 56f, 68f);
            awaitRank = CreateText(awaitPanel, "AwaitRank", string.Empty, 16,
                TextAnchor.MiddleCenter, Muted, 34f, 102f, AwaitWidth - 68f, 86f);
        }

        void BuildFallbackEndPage()
        {
            fallbackEndRoot = CreateRect("EndOptionsFallback", contentRoot);
            Stretch(fallbackEndRoot);

            Image scrim = CreateImage(fallbackEndRoot, "Scrim", ScrimColor);
            Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;

            fallbackPanel = CreateRect("Frame", fallbackEndRoot);
            Center(fallbackPanel, PanelWidth, PanelHeight);
            Image panel = AddImage(fallbackPanel, Paper);
            panel.raycastTarget = true;

            dayMessage = CreateText(fallbackPanel, "DayMessage", string.Empty, 24,
                TextAnchor.MiddleCenter, Ink, 44f, 38f, 952f, 78f);
            CreateText(fallbackPanel, "ShopLabel", "店名", 14, TextAnchor.MiddleLeft,
                Muted, 44f, 124f, 72f, 30f);
            shopName = CreateText(fallbackPanel, "ShopName", string.Empty, 18,
                TextAnchor.MiddleLeft, Ink, 116f, 124f, 880f, 30f);
            rankMessage = CreateText(fallbackPanel, "RankMessage", string.Empty, 17,
                TextAnchor.MiddleCenter, Muted, 44f, 172f, 952f, 68f);
            statusText = CreateText(fallbackPanel, "Status", string.Empty, 13,
                TextAnchor.UpperLeft, Muted, 44f, 452f, 952f, 126f);

            reviewsButton = CreateButton(fallbackPanel, "ReviewsButton");
            SetTopLeft((RectTransform)reviewsButton.transform, 44f, 368f, ButtonWidth, ButtonHeight);
            SetButtonLabel(reviewsButton, "查看评价", 19);
            reviewsButton.onClick.RemoveAllListeners();
            reviewsButton.onClick.AddListener(OnReviewsClicked);

            rankingButton = CreateButton(fallbackPanel, "RankingButton");
            SetTopLeft((RectTransform)rankingButton.transform,
                44f + ButtonWidth + ButtonGap, 368f, ButtonWidth, ButtonHeight);
            SetButtonLabel(rankingButton, "店铺排行", 19);
            rankingButton.onClick.RemoveAllListeners();
            rankingButton.onClick.AddListener(OnRankingClicked);

            replayButton = CreateButton(fallbackPanel, "ReplayButton");
            SetTopLeft((RectTransform)replayButton.transform,
                44f + (ButtonWidth + ButtonGap) * 2f, 368f, ButtonWidth, ButtonHeight);
            SetButtonLabel(replayButton, "重新体验", 19);
            replayButton.onClick.RemoveAllListeners();
            replayButton.onClick.AddListener(OnReplayClicked);

            quitButton = CreateButton(fallbackPanel, "QuitButton");
            SetTopLeft((RectTransform)quitButton.transform,
                44f + (ButtonWidth + ButtonGap) * 3f, 368f, ButtonWidth, ButtonHeight);
            SetButtonLabel(quitButton, "退出", 19);
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);

            fallbackEndRoot.gameObject.SetActive(false);
        }

        void LoadContract()
        {
            assetsLoaded = false;
            assets = null;
            deliveryIssues.Clear();

            string[] issues;
            assetsLoaded = M3EndAssets.TryLoad(out assets, out issues);
            if (!assetsLoaded)
            {
                if (issues != null)
                    foreach (string issue in issues) deliveryIssues.Add(issue);
                if (deliveryIssues.Count == 0)
                    deliveryIssues.Add("A2 配置不可用：Resources/" + M3EndAssets.ResourcePath + "。");
            }
            else if (!assets.formalPageDelivered)
            {
                deliveryIssues.Add("A2 正式结束页未交付：Resources/" + assets.formalPageResource
                    + "（formalPageDelivered=false）。");
            }
            else
            {
                TryInstallFormalPage();
            }

            PresentationReady = assetsLoaded && deliveryIssues.Count == 0 && formalPage != null;
            if (!PresentationReady)
                Debug.LogWarning("[MeowKitchen][M3 A2] 正式结束页未就绪（"
                    + deliveryIssues.Count + " 项 A2 缺件）；程序合同壳继续提供按钮。");
        }

        void TryInstallFormalPage()
        {
            if (formalAttempted || assets == null) return;
            formalAttempted = true;

            string issue;
            GameObject prefab = assets.LoadFormalPage(out issue);
            if (prefab == null)
            {
                if (!string.IsNullOrEmpty(issue)) deliveryIssues.Add(issue);
                return;
            }

            InstallPage(prefab);
        }

        void InstallPage(GameObject prefab)
        {
            GameObject page = Instantiate(prefab, contentRoot, false);
            page.name = FormalPageNodeName;
            RectTransform rect = page.transform as RectTransform;
            if (rect != null) Stretch(rect);
            SetLayerRecursive(page, gameObject.layer);

            string[] pageIssues;
            if (!M3EndAssets.ValidateFormalPage(page, out pageIssues))
            {
                Destroy(page);
                string detail = pageIssues == null || pageIssues.Length == 0
                    ? "结构校验失败。"
                    : string.Join("；", pageIssues);
                deliveryIssues.Add("A2 正式结束页未采用：" + detail);
                return;
            }

            formalAwaitPanel = FindUniqueRect(page.transform, "AwaitPanel");
            formalEndOptionsPanel = FindUniqueRect(page.transform, "EndOptionsPanel");
            formalAwaitMessage = FindUniqueText(page.transform, "AwaitMessage");
            formalAwaitRank = FindUniqueText(page.transform, "AwaitRank");
            formalDayMessage = FindUniqueText(page.transform, "DayMessage");
            formalShopName = FindUniqueText(page.transform, "ShopName");
            formalRankMessage = FindUniqueText(page.transform, "RankMessage");
            formalStatus = FindOptionalText(page.transform, "Status");
            formalReviews = FindUniqueButton(page.transform, "ReviewsButton");
            formalRanking = FindUniqueButton(page.transform, "RankingButton");
            formalReplay = FindUniqueButton(page.transform, "ReplayButton");
            formalQuit = FindUniqueButton(page.transform, "QuitButton");

            if (formalAwaitPanel == null || formalEndOptionsPanel == null ||
                formalAwaitMessage == null || formalAwaitRank == null ||
                formalDayMessage == null || formalShopName == null || formalRankMessage == null ||
                formalReviews == null || formalRanking == null ||
                formalReplay == null || formalQuit == null)
            {
                Destroy(page);
                deliveryIssues.Add("A2 正式结束页结构校验通过但节点缓存失败，已回落程序合同壳。");
                return;
            }

            formalReviews.onClick.RemoveAllListeners();
            formalReviews.onClick.AddListener(OnReviewsClicked);
            formalRanking.onClick.RemoveAllListeners();
            formalRanking.onClick.AddListener(OnRankingClicked);
            formalReplay.onClick.RemoveAllListeners();
            formalReplay.onClick.AddListener(OnReplayClicked);
            formalQuit.onClick.RemoveAllListeners();
            formalQuit.onClick.AddListener(OnQuitClicked);

            foreach (Text text in page.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                text.raycastTarget = false;
            }

            // 记录正式页原本的射线与 CanvasGroup 状态，供 EndOptions 恢复；AwaitFinalMoney 会全部关闭。
            formalGraphics.Clear();
            formalGraphicRaycast.Clear();
            foreach (Graphic graphic in page.GetComponentsInChildren<Graphic>(true))
            {
                formalGraphics.Add(graphic);
                formalGraphicRaycast.Add(graphic.raycastTarget);
            }
            formalGroups.Clear();
            formalGroupBlocks.Clear();
            formalGroupInteractable.Clear();
            foreach (CanvasGroup group in page.GetComponentsInChildren<CanvasGroup>(true))
            {
                formalGroups.Add(group);
                formalGroupBlocks.Add(group.blocksRaycasts);
                formalGroupInteractable.Add(group.interactable);
            }
            formalRaycastsBlocked = false;

            page.SetActive(false);
            formalPage = page;
            InjectFont();
        }

        void OnReviewsClicked()
        {
            if (game == null) return;
            game.OpenEndReviews();
            Refresh();
        }

        void OnRankingClicked()
        {
            if (game == null) return;
            game.OpenEndRanking();
            Refresh();
        }

        void OnReplayClicked()
        {
            if (game == null) return;
            game.Replay();
            Refresh();
        }

        void OnNextDayClicked()
        {
            if (game == null) return;
            game.TryStartNextDay();
            Refresh();
        }

        void OnQuitClicked()
        {
            if (game == null) return;
            game.DispatchUiCommand(M3UiCommand.Quit);
        }

        string BuildFallbackStatus()
        {
            int shown = Mathf.Min(4, deliveryIssues.Count);
            string detail = string.Empty;
            for (int i = 0; i < shown; i++)
                detail += (i == 0 ? string.Empty : "\n") + deliveryIssues[i];
            if (deliveryIssues.Count > shown)
                detail += "\n…另有 " + (deliveryIssues.Count - shown) + " 项，见控制台。";

            return "A2 正式结束页未就绪，当前为程序合同壳，仅用于缺件诊断与按钮可操作，不作为正式美术验收。"
                   + (detail.Length == 0 ? string.Empty : "\n" + detail);
        }

        void InjectFont()
        {
            Font font = game != null && game.world != null ? game.world.chineseFont : null;
            if (font == null) return;
            if (font == lastInjectedFont) return;
            foreach (Text text in GetComponentsInChildren<Text>(true))
            {
                if (text.font != font) text.font = font;
            }
            lastInjectedFont = font;
        }

        void ClearHiddenSelection()
        {
            EventSystem events = EventSystem.current;
            if (events == null) return;
            GameObject selected = events.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(transform) &&
                !selected.activeInHierarchy)
                events.SetSelectedGameObject(null);
        }

        static RectTransform FindUniqueRect(Transform root, string name)
        {
            Transform node = FindUnique(root, name);
            return node as RectTransform;
        }

        static Text FindUniqueText(Transform root, string name)
        {
            Transform node = FindUnique(root, name);
            return node == null ? null : node.GetComponent<Text>();
        }

        static Text FindOptionalText(Transform root, string name)
        {
            var found = new List<Transform>();
            CollectDeep(root, name, found);
            return found.Count == 1 ? found[0].GetComponent<Text>() : null;
        }

        static Button FindUniqueButton(Transform root, string name)
        {
            Transform node = FindUnique(root, name);
            return node == null ? null : node.GetComponent<Button>();
        }

        static Transform FindUnique(Transform root, string name)
        {
            var found = new List<Transform>();
            CollectDeep(root, name, found);
            return found.Count == 1 ? found[0] : null;
        }

        static void CollectDeep(Transform root, string name, List<Transform> found)
        {
            if (root == null) return;
            if (root.name == name) found.Add(root);
            for (int i = 0; i < root.childCount; i++)
                CollectDeep(root.GetChild(i), name, found);
        }

        Button CreateButton(Transform parent, string name)
        {
            var prefab = Resources.Load<GameObject>(KitchenUi.ButtonResource);
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent, false);
            }
            else
            {
                Debug.LogWarning("[MeowKitchen][M3 A2] 缺少 Resources/" + KitchenUi.ButtonResource
                    + ".prefab，结束页按钮使用纯色回退。");
                go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(Image), typeof(Button));
                go.transform.SetParent(parent, false);
                var image = go.GetComponent<Image>();
                image.color = Green;
                var fallback = go.GetComponent<Button>();
                fallback.targetGraphic = image;
                fallback.transition = Selectable.Transition.ColorTint;
            }

            go.name = name;
            go.layer = parent.gameObject.layer;
            Button button = go.GetComponent<Button>();
            if (button == null) button = go.AddComponent<Button>();
            if (button.targetGraphic == null) button.targetGraphic = go.GetComponent<Image>();
            return button;
        }

        Text SetButtonLabel(Button button, string value, int fontSize)
        {
            if (button == null) return null;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null)
            {
                label = CreateText(button.transform, "Label", string.Empty, fontSize,
                    TextAnchor.MiddleCenter, Paper, 0f, 0f, 0f, 0f);
                Stretch(label.rectTransform, 6f);
            }
            label.gameObject.SetActive(true);
            label.fontSize = fontSize;
            label.color = Paper;
            label.alignment = TextAnchor.MiddleCenter;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            SetText(label, value);
            return label;
        }

        static Image CreateImage(Transform parent, string name, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            return AddImage(rect, color);
        }

        static Image AddImage(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.GetComponent<Image>();
            if (image == null) image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text CreateText(Transform parent, string name, string value, int size,
            TextAnchor alignment, Color color, float x, float y, float width, float height)
        {
            RectTransform rect = CreateRect(name, parent);
            SetTopLeft(rect, x, y, width, height);
            Text text = rect.gameObject.AddComponent<Text>();
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void SetBottomCenter(RectTransform rect, float width, float height, float x, float y)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void Center(RectTransform rect, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
        }

        static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null || layer < 0) return;
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        static void SetButton(Button button, bool interactable)
        {
            if (button != null && button.interactable != interactable) button.interactable = interactable;
        }

        static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
                component.gameObject.SetActive(active);
        }

        static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
                target.SetActive(active);
        }
    }
}
