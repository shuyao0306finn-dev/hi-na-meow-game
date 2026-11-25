using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D2 / M3-A1：原生 uGUI 四卡选猫页。
    ///
    /// 本类是 <b>程序契约壳</b>：在 A1 正式页面与四张预览图尚未交付时，仍要把
    /// “四卡可选、默认橘白、默认两个名字、缺件逐项可读、确认停用、可以退出”跑通；
    /// 它生成的卡片不是正式美术，不能拿来签 V7 / V1。
    ///
    /// 边界：
    ///   1. 只调 <see cref="KitchenGame.SelectPlayer"/> / <see cref="KitchenGame.ConfirmPlayer"/>
    ///      与已冻结的 <see cref="M3UiCommand.Quit"/>；不写 started / 模型 / 光标 / timeScale。
    ///   2. 一个 Canvas、一个 CanvasScaler（1440×900 + Expand）；内容全部收在 1440×900 设计框内，
    ///      整个子树在 UI 层且没有 Collider。
    ///   3. A1 页面与预览只按 <see cref="PlayerId"/> 映射（<see cref="M3SelectionAssets"/>），
    ///      不另建 CAT-P / Player01 角色表。
    ///
    /// A1 正式页面 prefab 的节点契约（全部按名字查找，不区分层级深度；同名节点超过一个即拒收）：
    ///   Cow / Siamese / Tabby / OrangeWhite：Button + 子节点 Preview(Image) + 子节点 Selected(空物体)
    ///   ConfirmButton：Button
    ///   QuitButton：Button
    ///   Status：Text（接收与契约壳相同的缺件摘要）
    ///   PlayerName：Text（运行时写入 <see cref="KitchenGame.PlayerDisplayName"/>）
    ///   ShopName：Text（运行时写入 <see cref="KitchenGame.ShopDisplayName"/>）
    /// 四个卡节点名就是 <see cref="PlayerId"/> 枚举名，和预览映射共用同一份身份；
    /// 正式页不得把两个默认名字烘进美术图，必须由这两个 Text 节点按同一数据源更新。
    ///
    /// 结构防线：根节点必须是 RectTransform、整页不得含 Collider/Collider2D、
    /// 四卡与确认/退出不得指向同一个 Button、必需节点不得重名；任一项失败都拒装正式页，
    /// <see cref="PresentationReady"/> 保持 false，防止坏 A1 自报就绪。
    /// </summary>
    public class CatSelectionView : MonoBehaviour
    {
        public const string RootName = "Cat Selection (A1 contract)";
        public const string FormalPageNodeName = "A1 Formal Selection Page";

        const float PanelWidth = 1340f;
        const float PanelHeight = 832f;

        const float CardWidth = 299f;
        const float CardHeight = 396f;
        const float CardGap = 16f;
        const float CardRowLeft = 48f;
        const float CardRowTop = 142f;

        static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f);
        static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f);
        static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.98f);
        static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f);
        static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);
        static readonly Color Secondary = new Color(0.87f, 0.88f, 0.80f);
        static readonly Color ScrimColor = new Color(0.10f, 0.16f, 0.13f, 0.82f);

        class CardView
        {
            public PlayerId id;
            public Button button;
            public Image preview;
            public Text placeholder;
            public Text radio;
            public Text note;
            public GameObject selectedFrame;
        }

        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform contentRoot;
        RectTransform panel;
        bool built;

        Text namesText, statusText;
        Button confirmButton, quitButton;
        Text confirmLabel;
        readonly CardView[] cards = new CardView[4];

        M3SelectionAssets assets;
        bool assetsLoaded;
        readonly List<string> deliveryIssues = new List<string>();
        readonly Sprite[] previewSprites = new Sprite[4];
        bool formalAttempted;

        GameObject formalPage;
        Button formalConfirm, formalQuit;
        Text formalStatus, formalPlayerName, formalShopName;
        readonly GameObject[] formalSelected = new GameObject[4];
        readonly Image[] formalPreviews = new Image[4];

        string lastStatus = "";
        string lastNameLine = "";

        /// <summary>
        /// 绑定的唯一 <see cref="KitchenGame"/>。未 Bind 或 Bind 被拒绝时为 null；
        /// 核心 Selection 用它核对“选猫页确实属于本局”，不能拿别的 game 视图绕过确认门。
        /// </summary>
        public KitchenGame Owner { get; private set; }

        /// <summary>
        /// 正式确认的必要表现条件：A1 配置可读、正式页面已交付且节点齐全、四张预览全部可读。
        /// 缺任何一项都为 false，并写入 <see cref="DeliveryIssues"/>。D1 正式场景缺件由核心另判。
        /// </summary>
        public bool PresentationReady { get; private set; }

        /// <summary>逐项可读的 A1 缺件/读取失败清单；页面状态区只展示压缩后的摘要。</summary>
        public IReadOnlyList<string> DeliveryIssues { get { return deliveryIssues; } }

        public RectTransform Frame { get { return panel; } }
        public Canvas Canvas { get { return canvas; } }
        public CanvasScaler Scaler { get { return scaler; } }

        void Awake()
        {
            // 组件可能在 KitchenUi 装配前就被 AddComponent；真正建树放在 Bind 里，
            // 这样字体、画布缩放和正式诊断宿主都已就绪。
        }

        void LateUpdate()
        {
            if (game != null) Refresh();
        }

        /// <summary>
        /// 注入本局游戏与共享 Canvas。视图只接受第一次绑定；换成另一局游戏会被拒绝，
        /// 避免一个 CatSelectionView 被赋给别的 KitchenGame 后仍自报就绪。
        /// </summary>
        public void Bind(KitchenGame owner, Canvas ownerCanvas, CanvasScaler ownerScaler, GameObject playtestPrefab = null)
        {
            if (owner == null)
            {
                Debug.LogWarning("[MeowKitchen][M3 A1] CatSelectionView.Bind 收到空 KitchenGame，忽略。");
                return;
            }
            if (Owner != null && Owner != owner)
            {
                Debug.LogError("[MeowKitchen][M3 A1] CatSelectionView 已绑定另一局 KitchenGame，拒绝重复绑定。");
                return;
            }

            game = owner;
            Owner = owner;
            canvas = ownerCanvas;
            scaler = ownerScaler;

            EnsureBuilt();
            if (playtestPrefab)
            {
                PresentationReady = InstallPage(playtestPrefab);
                if (formalPage)
                {
                    foreach (Text text in formalPage.GetComponentsInChildren<Text>(true))
                    {
                        if (text.name == "Title") text.text = "选择开店的猫咪";
                        if (text.name == "TemplateHint" || text.name == "FooterText" || text.name == "__M3_A1_TEMPLATE_ONLY__") text.gameObject.SetActive(false);
                    }
                }
            }
            else LoadContract();
            InjectFont();
            Refresh();
        }

        /// <summary>只刷新表现与按钮可用性；模型、输入真值表和暂停源不在这里改。</summary>
        public void Refresh()
        {
            if (game == null || !built) return;

            bool open = game.PlayerSelectionOpen;
            if (contentRoot != null && contentRoot.gameObject.activeSelf != open)
                contentRoot.gameObject.SetActive(open);
            if (!open) return;

            UpdateVisuals();
        }

        void EnsureBuilt()
        {
            if (built) return;

            RectTransform root = transform as RectTransform;
            if (root == null)
            {
                // KitchenUi 用 new GameObject(..., typeof(RectTransform)) 创建宿主；这里只做防守，
                // 避免在普通 Transform 上挂 uGUI 子树导致锚点按 0 尺寸解析。
                Debug.LogError("[MeowKitchen][M3 A1] CatSelectionView 宿主缺少 RectTransform，选猫页未建立。");
                return;
            }

            built = true;
            Stretch(root);

            contentRoot = CreateRect("Content", transform);
            Stretch(contentRoot);

            Image scrim = CreateImage(contentRoot, "Scrim", ScrimColor);
            Stretch(scrim.rectTransform);

            panel = CreateRect("Frame", contentRoot);
            Center(panel, PanelWidth, PanelHeight);
            AddImage(panel, Paper);

            CreateText(panel, "Title", "老板，今天用哪位？", 30, TextAnchor.MiddleLeft, Ink,
                48f, 24f, 1244f, 46f);

            namesText = CreateText(panel, "Names", "", 19, TextAnchor.MiddleLeft, Ink,
                48f, 74f, 1244f, 30f);

            CreateText(panel, "Hint",
                "单击卡片或按 ← / →、1–4 选择；按 Enter 确认。默认橘白猫。", 15, TextAnchor.MiddleLeft,
                Muted, 48f, 104f, 1244f, 26f);

            RectTransform row = CreateRect("Cards", panel);
            SetTopLeft(row, CardRowLeft, CardRowTop, 1244f, CardHeight);

            for (int i = 0; i < 4; i++)
            {
                PlayerId id = M3SelectionAssets.AllPlayerIds[i];
                cards[i] = BuildCard(row, id, i, i * (CardWidth + CardGap));
            }

            RectTransform statusBack = CreateRect("StatusPanel", panel);
            SetTopLeft(statusBack, 48f, 546f, 1244f, 144f);
            AddImage(statusBack, Secondary);

            statusText = CreateText(panel, "Status", "", 15, TextAnchor.UpperLeft, Ink,
                64f, 560f, 1212f, 118f);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusText.verticalOverflow = VerticalWrapMode.Truncate;

            confirmButton = CreateButton(panel, "ConfirmButton");
            SetTopLeft((RectTransform)confirmButton.transform, 48f, 700f, 520f, 52f);
            confirmLabel = SetButtonLabel(confirmButton, "确认并开始营业", 20, Ink);
            confirmButton.onClick.AddListener(OnConfirmClicked);

            quitButton = CreateButton(panel, "QuitButton");
            SetTopLeft((RectTransform)quitButton.transform, 584f, 700f, 220f, 52f);
            SetButtonLabel(quitButton, "退出", 20, Ink);
            quitButton.onClick.AddListener(OnQuitClicked);

            Text footer = CreateText(panel, "ContractNote",
                "D2 契约壳：卡片由程序生成，只校验四选一、默认名与缺件防线；"
                + "A1 正式页面和四张预览未交付时不能作为美术验收。",
                13, TextAnchor.UpperLeft, Muted, 48f, 764f, 1244f, 46f);
            footer.horizontalOverflow = HorizontalWrapMode.Wrap;
            footer.verticalOverflow = VerticalWrapMode.Truncate;

            contentRoot.gameObject.SetActive(false);
        }

        CardView BuildCard(Transform parent, PlayerId id, int index, float x)
        {
            var view = new CardView { id = id };
            view.button = CreateButton(parent, "Card_" + id);
            RectTransform rect = (RectTransform)view.button.transform;
            SetTopLeft(rect, x, 0f, CardWidth, CardHeight);

            // 按钮 prefab 自带一行 Label；卡片用自己排版的标题，所以先隐藏它。
            foreach (Text label in view.button.GetComponentsInChildren<Text>(true))
                label.gameObject.SetActive(false);

            Image border = CreateImage(rect, "SelectedFrame", Accent);
            Stretch(border.rectTransform, 3f);
            view.selectedFrame = border.gameObject;
            view.selectedFrame.SetActive(false);

            Image body = CreateImage(rect, "Body", Paper);
            Stretch(body.rectTransform, 8f);

            CreateText(rect, "CardTitle", (index + 1) + " · " + CatLabel(id), 21,
                TextAnchor.MiddleCenter, Ink, 0f, 14f, CardWidth, 32f);

            RectTransform previewFrame = CreateRect("PreviewFrame", rect);
            SetTopLeft(previewFrame, 16f, 54f, 267f, 206f);
            AddImage(previewFrame, Secondary);

            view.preview = CreateImage(previewFrame, "Preview", Color.white);
            Stretch(view.preview.rectTransform, 4f);
            view.preview.preserveAspect = true;
            view.preview.enabled = false;

            view.placeholder = CreateText(previewFrame, "PreviewPlaceholder",
                "预览待交付\nA1", 17, TextAnchor.MiddleCenter, Muted,
                4f, 4f, 259f, 198f);

            view.radio = CreateText(rect, "RadioState", "", 17, TextAnchor.MiddleCenter, Muted,
                0f, 268f, CardWidth, 28f);

            view.note = CreateText(rect, "AssetNote", "", 13, TextAnchor.UpperLeft, Muted,
                16f, 302f, 267f, 80f);
            view.note.horizontalOverflow = HorizontalWrapMode.Wrap;
            view.note.verticalOverflow = VerticalWrapMode.Truncate;

            view.button.onClick.AddListener(() => KitchenAudioUi.Run(view.button, "cat.card." + (int)id, () => SelectCard(id)));
            return view;
        }

        void LoadContract()
        {
            assetsLoaded = false;
            assets = null;
            deliveryIssues.Clear();
            for (int i = 0; i < previewSprites.Length; i++) previewSprites[i] = null;

            string[] errors;
            assetsLoaded = M3SelectionAssets.TryLoad(out assets, out errors);
            if (!assetsLoaded)
            {
                if (errors != null)
                    foreach (string error in errors)
                        deliveryIssues.Add(error);
                if (deliveryIssues.Count == 0)
                    deliveryIssues.Add("A1 配置不可用：Resources/" + M3SelectionAssets.ResourcePath + "。");
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    PlayerId id = M3SelectionAssets.AllPlayerIds[i];
                    string issue;
                    previewSprites[i] = assets.LoadPreviewSprite(id, out issue);
                    if (previewSprites[i] == null && !string.IsNullOrEmpty(issue))
                        deliveryIssues.Add(issue);
                }

                if (!assets.formalPageDelivered)
                {
                    deliveryIssues.Add("A1 正式选猫页未交付：Resources/" + assets.formalPageResource
                        + "（formalPageDelivered=false）。");
                }
                else
                {
                    TryInstallFormalPage();
                }
            }

            PresentationReady = deliveryIssues.Count == 0 && formalPage != null;
            if (!PresentationReady)
                Debug.LogWarning("[MeowKitchen][M3 A1] 选猫页正式确认停用（"
                    + deliveryIssues.Count + " 项 A1 缺件）。");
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

        bool InstallPage(GameObject prefab)
        {
            string issue;
            GameObject page = Instantiate(prefab, contentRoot, false);
            page.name = FormalPageNodeName;
            RectTransform rect = page.transform as RectTransform;
            if (rect != null) Stretch(rect);

            if (!TryBindFormalPage(page, out issue))
            {
                Destroy(page);
                if (!string.IsNullOrEmpty(issue)) deliveryIssues.Add(issue);
                return false;
            }

            formalPage = page;
            if (panel != null) panel.gameObject.SetActive(false);
            InjectFont();
            ApplyFormalPreviewSprites();
            return true;
        }

        struct FormalPageParts
        {
            public Button[] cardButtons;
            public Image[] cardPreviews;
            public GameObject[] cardSelected;
            public Button confirm;
            public Button quit;
            public Text status;
            public Text playerName;
            public Text shopName;
        }

        /// <summary>
        /// A1 正式页的只读节点合同。运行时绑定与 Editor 交接检查共用这一入口；
        /// 本方法不实例化、不绑定监听、不写资源标记。返回 false 时 issues 列出全部问题。
        /// 规则与既有 <see cref="TryBindFormalPage"/> 的收件条件保持一致：
        /// 根为 RectTransform、无 Collider、必需节点全页唯一、四卡 Button/Preview 互不共用。
        /// </summary>
        public static bool ValidateFormalPage(GameObject page, out string[] issues)
        {
            var problems = new List<string>();
            FormalPageParts ignored;
            TryReadFormalPage(page, problems, out ignored);
            issues = problems.ToArray();
            return issues.Length == 0;
        }

        static bool TryReadFormalPage(GameObject page, List<string> problems, out FormalPageParts parts)
        {
            parts = new FormalPageParts();
            if (page == null)
            {
                problems.Add("A1 正式页面为空。");
                return false;
            }

            if (!(page.transform is RectTransform))
            {
                problems.Add("A1 正式页面根节点缺少 RectTransform，不能作为 uGUI 页面使用。");
                return false;
            }

            int colliders = page.GetComponentsInChildren<Collider>(true).Length
                + page.GetComponentsInChildren<Collider2D>(true).Length;
            if (colliders > 0)
            {
                problems.Add("A1 正式页面含 " + colliders + " 个 Collider；选猫页整棵子树不得带 Collider。");
                return false;
            }

            parts.cardButtons = new Button[4];
            parts.cardPreviews = new Image[4];
            parts.cardSelected = new GameObject[4];

            for (int i = 0; i < 4; i++)
            {
                PlayerId id = M3SelectionAssets.AllPlayerIds[i];
                Transform node = FindSingle(page.transform, id.ToString(), problems, "卡片 " + id);
                if (node == null) continue;

                if (node.GetComponent<Button>() != null)
                {
                    parts.cardButtons[i] = node.GetComponent<Button>();
                }
                else
                {
                    Button[] nested = node.GetComponentsInChildren<Button>(true);
                    if (nested.Length == 1) parts.cardButtons[i] = nested[0];
                    else if (nested.Length > 1) problems.Add(id + "(Button 不唯一×" + nested.Length + ")");
                    else problems.Add(id + "(Button)");
                }

                Transform preview = FindSingle(node, "Preview", problems, id + " 的 Preview");
                if (preview != null)
                {
                    parts.cardPreviews[i] = preview.GetComponent<Image>();
                    if (parts.cardPreviews[i] == null) problems.Add(id + "(Preview 缺 Image)");
                }

                Transform selected = FindSingle(node, "Selected", problems, id + " 的 Selected");
                if (selected != null) parts.cardSelected[i] = selected.gameObject;
            }

            parts.confirm = FindSingleComponent<Button>(page.transform, "ConfirmButton", problems);
            parts.quit = FindSingleComponent<Button>(page.transform, "QuitButton", problems);
            parts.status = FindSingleComponent<Text>(page.transform, "Status", problems);
            parts.playerName = FindSingleComponent<Text>(page.transform, "PlayerName", problems);
            parts.shopName = FindSingleComponent<Text>(page.transform, "ShopName", problems);

            for (int i = 0; i < 4; i++)
            {
                if (parts.cardButtons[i] == null) continue;
                for (int j = i + 1; j < 4; j++)
                {
                    if (parts.cardButtons[j] == null || parts.cardButtons[i] != parts.cardButtons[j]) continue;
                    problems.Add("四卡共用同一 Button：" + M3SelectionAssets.AllPlayerIds[i]
                        + " / " + M3SelectionAssets.AllPlayerIds[j]);
                }
                if (parts.confirm != null && parts.confirm == parts.cardButtons[i])
                    problems.Add("ConfirmButton 与卡片 " + M3SelectionAssets.AllPlayerIds[i] + " 共用同一 Button");
                if (parts.quit != null && parts.quit == parts.cardButtons[i])
                    problems.Add("QuitButton 与卡片 " + M3SelectionAssets.AllPlayerIds[i] + " 共用同一 Button");
            }
            if (parts.confirm != null && parts.confirm == parts.quit)
                problems.Add("ConfirmButton 与 QuitButton 共用同一 Button");

            for (int i = 0; i < 4; i++)
            {
                if (parts.cardPreviews[i] == null) continue;
                for (int j = i + 1; j < 4; j++)
                {
                    if (parts.cardPreviews[j] == null || parts.cardPreviews[i] != parts.cardPreviews[j]) continue;
                    problems.Add("四卡共用同一 Preview Image：" + M3SelectionAssets.AllPlayerIds[i]
                        + " / " + M3SelectionAssets.AllPlayerIds[j]);
                }
            }

            return problems.Count == 0;
        }

        bool TryBindFormalPage(GameObject page, out string issue)
        {
            var problems = new List<string>();
            FormalPageParts parts;
            if (!TryReadFormalPage(page, problems, out parts))
            {
                issue = "A1 正式页面节点不完整或冲突：" + string.Join("；", problems)
                    + "。需要唯一节点 PlayerName/ShopName/Status/ConfirmButton/QuitButton 与四卡 Button/Preview/Selected。";
                return false;
            }

            for (int i = 0; i < 4; i++)
            {
                PlayerId id = M3SelectionAssets.AllPlayerIds[i];
                Button captured = parts.cardButtons[i];
                captured.onClick.RemoveAllListeners();
                captured.onClick.AddListener(() => KitchenAudioUi.Run(captured, "cat.card." + (int)id, () => SelectCard(id)));
                if (game.OpeningUiEnabled)
                {
                    var label = captured.transform.Find("Label")?.GetComponent<Text>();
                    if (label) label.color = new Color(.99f, .97f, .9f);
                }
                formalPreviews[i] = parts.cardPreviews[i];
                formalSelected[i] = parts.cardSelected[i];
            }

            parts.confirm.onClick.RemoveAllListeners();
            parts.confirm.onClick.AddListener(OnConfirmClicked);
            parts.quit.onClick.RemoveAllListeners();
            parts.quit.onClick.AddListener(OnQuitClicked);

            formalConfirm = parts.confirm;
            formalQuit = parts.quit;
            formalStatus = parts.status;
            formalPlayerName = parts.playerName;
            formalShopName = parts.shopName;

            foreach (Text text in page.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                if (text.raycastTarget && text.GetComponent<Button>() == null)
                    text.raycastTarget = false;
            }

            issue = string.Empty;
            return true;
        }

        void ApplyFormalPreviewSprites()
        {
            for (int i = 0; i < 4; i++)
            {
                if (formalPreviews[i] == null) continue;
                Sprite sprite = previewSprites[i];
                formalPreviews[i].sprite = sprite;
                formalPreviews[i].preserveAspect = true;
                formalPreviews[i].enabled = sprite != null;
            }
        }

        void UpdateVisuals()
        {
            string nameLine = "老板：" + game.PlayerDisplayName + "　·　店名：" + game.ShopDisplayName;
            if (nameLine != lastNameLine)
            {
                SetText(namesText, nameLine);
                lastNameLine = nameLine;
            }

            // 正式页与契约壳共用同一份数据源；名字只写 Text，不烘进正式美术。
            SetText(formalPlayerName, game.PlayerDisplayName);
            SetText(formalShopName, game.ShopDisplayName);

            PlayerId selected = game.SelectedPlayerId;
            for (int i = 0; i < cards.Length; i++)
            {
                CardView card = cards[i];
                if (card == null) continue;
                bool isSelected = card.id == selected;

                if (card.selectedFrame != null && card.selectedFrame.activeSelf != isSelected)
                    card.selectedFrame.SetActive(isSelected);
                SetText(card.radio, isSelected ? "● 已选" : "○ 点击选择");
                if (card.radio != null) card.radio.color = isSelected ? Accent : Muted;

                Sprite sprite = previewSprites[i];
                if (card.preview != null)
                {
                    bool show = sprite != null;
                    if (card.preview.enabled != show) card.preview.enabled = show;
                    if (show && card.preview.sprite != sprite)
                    {
                        card.preview.sprite = sprite;
                        card.preview.preserveAspect = true;
                    }
                }
                if (card.placeholder != null && card.placeholder.gameObject.activeSelf != (sprite == null))
                    card.placeholder.gameObject.SetActive(sprite == null);

                M3SelectionPreview entry = assets == null ? null : assets.FindPreview(card.id);
                string note = entry == null
                    ? "A1 映射缺少 " + card.id
                    : sprite == null
                        ? card.id + " → " + entry.previewResource + "\n（A1 预览未交付）"
                        : card.id + " → " + entry.previewResource;
                SetText(card.note, note);

                if (formalSelected[i] != null && formalSelected[i].activeSelf != isSelected)
                    formalSelected[i].SetActive(isSelected);
            }

            if (formalPage != null) ApplyFormalPreviewSprites();

            bool canConfirm = game.CanConfirmPlayer(selected);
            SetButton(confirmButton, canConfirm);
            SetButton(formalConfirm, canConfirm);
            SetText(confirmLabel, canConfirm ? "确认并开始营业" : "确认已停用（资产待交付）");

            bool canQuit = game.CanDispatch(M3UiCommand.Quit);
            SetButton(quitButton, canQuit);
            SetButton(formalQuit, canQuit);

            string status = BuildStatusText();
            if (status != lastStatus)
            {
                lastStatus = status;
                SetText(statusText, status);
                SetText(formalStatus, status);
            }
        }

        string BuildStatusText()
        {
            if (game.OpeningUiEnabled)
                return game.SelectedPlayerId == PlayerId.OrangeWhite
                    ? "当前厨房可用饼干开店。"
                    : "这只猫的厨房角色还在准备，请选饼干开始。";

            // 固定最多 5 行、每行截断到 76 字：状态区高度 118px / 15px 字号最多约 6 行，
            // 留一行余量，确保 D1 数量与 A1 具体缺项都能读到而不顶破面板。
            var lines = new List<string>(5);

            if (game.FormalBlocked)
            {
                int count = game.FormalIssues == null ? 0 : game.FormalIssues.Length;
                string sample = count > 0 ? "；例：" + Shorten(game.FormalIssues[0], 48) : "。";
                lines.Add("正式场景 D1：缺 " + count + " 项" + sample);
            }
            else
            {
                lines.Add("正式场景 D1：已就绪");
            }

            if (!assetsLoaded || assets == null)
            {
                string first = deliveryIssues.Count > 0
                    ? deliveryIssues[0]
                    : "Resources/" + M3SelectionAssets.ResourcePath;
                lines.Add("A1 配置：" + deliveryIssues.Count + " 项错误；" + Shorten(first, 50));
            }
            else
            {
                if (formalPage == null)
                {
                    string pageIssue = FindIssue("正式选猫页");
                    if (string.IsNullOrEmpty(pageIssue))
                        pageIssue = "Resources/" + assets.formalPageResource + " 未就绪。";
                    lines.Add("A1 页面：未就绪；" + Shorten(pageIssue, 56));
                }

                int missingPreviews = 0;
                var missingNames = new List<string>(4);
                for (int i = 0; i < previewSprites.Length; i++)
                {
                    if (previewSprites[i] != null) continue;
                    missingPreviews++;
                    missingNames.Add(CatLabel(M3SelectionAssets.AllPlayerIds[i]));
                }

                if (missingPreviews > 0)
                {
                    lines.Add("A1 预览：" + missingPreviews + "/4 未交付（"
                        + string.Join("、", missingNames) + "）");
                    lines.Add("预览缺件：卡片显示文字占位，确认停用；仍可选择或退出。");
                }
                else if (formalPage != null)
                {
                    lines.Add("A1 页面与四张预览：已就绪");
                }
            }

            string issue = game.PlayerSelectionIssue;
            if (!string.IsNullOrEmpty(issue))
                lines.Add("提示：" + Shorten(issue, 68));

            var text = new StringBuilder(320);
            int countLines = Math.Min(lines.Count, 5);
            for (int i = 0; i < countLines; i++)
            {
                if (i > 0) text.Append('\n');
                text.Append(Shorten(lines[i], 76));
            }
            return text.ToString();
        }

        string FindIssue(string contains)
        {
            for (int i = 0; i < deliveryIssues.Count; i++)
                if (!string.IsNullOrEmpty(deliveryIssues[i]) && deliveryIssues[i].Contains(contains))
                    return deliveryIssues[i];
            return null;
        }

        static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "未说明";
            if (value.Length <= max) return value;
            return value.Substring(0, max) + "…";
        }

        void SelectCard(PlayerId id)
        {
            if (game == null) return;
            game.SelectPlayer(id);
            Refresh();
        }

        void OnConfirmClicked()
        {
            Button source = formalConfirm != null && formalConfirm.isActiveAndEnabled ? formalConfirm : confirmButton;
            if (game == null || source == null || !KitchenAudioUi.CanAccept(source)) return;
            bool accepted = game.ConfirmPlayer(game.SelectedPlayerId);
            if (accepted)
            {
                KitchenAudioUi.PlayAccepted(source, "cat.confirm");
                ClearSelectionFocus();
            }
            else KitchenAudioUi.PlayAccepted(source, "cat.confirm.rejected");
            Refresh();
        }

        void OnQuitClicked()
        {
            Button source = formalQuit != null && formalQuit.isActiveAndEnabled ? formalQuit : quitButton;
            if (game == null || source == null || !KitchenAudioUi.CanAccept(source)) return;
            game.DispatchUiCommand(M3UiCommand.Quit);
            KitchenAudioUi.PlayAccepted(source, "cat.quit");
            Refresh();
        }

        void Update()
        {
            if (game == null || !game.PlayerSelectionOpen) return;

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
                Cycle(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
                Cycle(1);

            for (int i = 0; i < 4; i++)
            {
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
                    SelectCard(M3SelectionAssets.AllPlayerIds[i]);
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                // 若键盘焦点停在“退出”上，让 EventSystem 自己提交 Quit，避免同一帧又确认开局。
                if (!QuitHasFocus()) OnConfirmClicked();
            }
        }

        void Cycle(int direction)
        {
            int current = 3;
            for (int i = 0; i < 4; i++)
                if (M3SelectionAssets.AllPlayerIds[i] == game.SelectedPlayerId)
                    current = i;
            int next = (current + direction + 4) % 4;
            SelectCard(M3SelectionAssets.AllPlayerIds[next]);
        }

        bool QuitHasFocus()
        {
            EventSystem events = EventSystem.current;
            if (events == null || events.currentSelectedGameObject == null) return false;
            GameObject focused = events.currentSelectedGameObject;
            return (quitButton != null && focused == quitButton.gameObject) ||
                   (formalQuit != null && focused == formalQuit.gameObject);
        }

        void ClearSelectionFocus()
        {
            EventSystem events = EventSystem.current;
            if (events != null) events.SetSelectedGameObject(null);
        }

        void InjectFont()
        {
            Font font = CurrentFont();
            if (font == null) return;
            foreach (Text text in GetComponentsInChildren<Text>(true))
            {
                if (text.font != font) text.font = font;
                text.supportRichText = false;
            }
        }

        Font CurrentFont()
        {
            return game != null && game.world != null ? game.world.chineseFont : null;
        }

        static string CatLabel(PlayerId id)
        {
            switch (id)
            {
                case PlayerId.Cow: return "奶牛猫";
                case PlayerId.Siamese: return "暹罗猫";
                case PlayerId.Tabby: return "狸花猫";
                case PlayerId.OrangeWhite: return "橘白猫";
                default: return "未知猫";
            }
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
                Debug.LogWarning("[MeowKitchen][M3 A1] 缺少 Resources/" + KitchenUi.ButtonResource
                    + ".prefab，选猫页按钮使用纯色回退。");
                go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                go.transform.SetParent(parent, false);
                var image = go.GetComponent<Image>();
                image.color = Green;
                var fallback = go.GetComponent<Button>();
                fallback.targetGraphic = image;
                fallback.transition = Selectable.Transition.ColorTint;
            }

            go.name = name;
            go.layer = parent.gameObject.layer;
            var button = go.GetComponent<Button>();
            if (button == null) button = go.AddComponent<Button>();
            return button;
        }

        Text SetButtonLabel(Button button, string value, int fontSize, Color color)
        {
            if (button == null) return null;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null)
            {
                label = CreateText(button.transform, "Label", "", fontSize, TextAnchor.MiddleCenter, color,
                    0f, 0f, 0f, 0f);
                Stretch(label.rectTransform, 6f);
            }
            label.gameObject.SetActive(true);
            label.fontSize = fontSize;
            label.color = color;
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

        static Transform[] FindAllDeep(Transform root, string name)
        {
            var found = new List<Transform>();
            CollectDeep(root, name, found);
            return found.ToArray();
        }

        static void CollectDeep(Transform root, string name, List<Transform> found)
        {
            if (root == null) return;
            if (root.name == name) found.Add(root);
            for (int i = 0; i < root.childCount; i++)
                CollectDeep(root.GetChild(i), name, found);
        }

        /// <summary>按名字要求整页唯一；0 个或重名都记为缺件，避免正式页悄悄用错节点。</summary>
        static Transform FindSingle(Transform root, string name, List<string> missing, string label)
        {
            Transform[] found = FindAllDeep(root, name);
            if (found.Length == 0)
            {
                missing.Add(label + "(" + name + ")");
                return null;
            }
            if (found.Length > 1)
            {
                missing.Add(label + "(" + name + " 重名×" + found.Length + ")");
                return null;
            }
            return found[0];
        }

        static T FindSingleComponent<T>(Transform root, string name, List<string> missing) where T : Component
        {
            Transform node = FindSingle(root, name, missing, name);
            if (node == null) return null;
            T component = node.GetComponent<T>();
            if (component == null)
            {
                missing.Add(name + "(缺 " + typeof(T).Name + ")");
                return null;
            }
            return component;
        }

        static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        static void SetButton(Button button, bool interactable)
        {
            if (button != null && button.interactable != interactable)
                button.interactable = interactable;
        }
    }
}
