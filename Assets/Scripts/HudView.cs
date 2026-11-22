using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>每帧由 <see cref="KitchenGame.ReadHudState"/> 提供的只读交互快照。</summary>
    public struct HudState
    {
        public string target;
        public string hint;
        public bool interactionVisible;
        public bool workVisible;
        public float workProgress;
    }

    /// <summary>
    /// ADR-001 · S3：常驻 HUD 与失焦遮罩的只读视图。
    ///
    /// 本类只消费 <see cref="KitchenGame.ReadHudState"/> 和公开模型快照；不写模型、不写已读、
    /// 不改 Cursor，也不参与暂停判定。失焦参数仅决定遮罩是否显示，暂停仍由
    /// <c>PauseGate</c>/<see cref="KitchenGame.Paused"/> 唯一决定。
    ///
    /// 为避免 uGUI 每帧重建，所有 <see cref="Text.text"/>、显隐和 <see cref="Image.fillAmount"/>
    /// 都先比较目标值再写入。订单卡长文本按实际 <see cref="Text.preferredHeight"/> 收纳，
    /// 只在订单文字变化时重新排版。
    /// </summary>
    public class HudView : MonoBehaviour
    {
        static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f);
        static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);

        const int OrderRequestMaxFontSize = 18;
        const int OrderRequestMinFontSize = 10;
        const int OrderPriceMaxFontSize = 15;
        const int OrderPriceMinFontSize = 9;

        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform frame;
        bool referencesResolved;

        Text titleText, titleMeta;
        Text orderCustomer, orderRequest, orderPrice;
        Text nextCaption, nextBody;
        RectTransform panCard, panCardShadow, panTrack;
        Text panTitle, panHint;
        Image panFill;
        RectTransform unreadDot;
        Text unreadLabel;
        RectTransform crosshair;
        RectTransform interactionCard, interactionCardShadow;
        Text interactionTarget, interactionHint;
        RectTransform workTrack;
        Image workFill;
        RectTransform heldCard, heldCardShadow;
        Text heldCaption, heldName;
        Text controls, message;
        RectTransform focusOverlay, focusScrim, focusCard;
        Text focusTitle, focusBody;

        float orderRequestHeight = HudLayout.OrderRequestRect.height;
        float orderPriceTop = HudLayout.OrderPriceRect.y;

        public RectTransform Frame { get { return frame; } }
        public Canvas Canvas { get { return canvas; } }
        public CanvasScaler Scaler { get { return scaler; } }

        void Awake()
        {
            ResolveReferences();
        }

        void LateUpdate()
        {
            if (game != null) Refresh();
        }

        /// <summary>注入所属游戏及画布；字体来自 <c>game.world.chineseFont</c>，不在 prefab 内烘焙。</summary>
        public void Bind(KitchenGame owner, Canvas ownerCanvas, CanvasScaler ownerScaler)
        {
            game = owner;
            canvas = ownerCanvas;
            scaler = ownerScaler;
            ResolveReferences();

            Font font = game != null && game.world != null ? game.world.chineseFont : null;
            if (font != null)
            {
                foreach (Text text in GetComponentsInChildren<Text>(true))
                    if (text.font != font) text.font = font;
            }

            Refresh();
        }

        /// <summary>常规刷新，输入焦点取 Unity 当前窗口状态。</summary>
        public void Refresh()
        {
            RefreshInternal(Application.isFocused, game != null && game.automated);
        }

        /// <summary>
        /// 刷新显示。显式传入的 <paramref name="focused"/> 只用于遮罩展示和自动验收输入，
        /// 不会覆盖 <see cref="KitchenGame.Paused"/> 或任何游戏状态。
        /// </summary>
        public void Refresh(bool focused)
        {
            RefreshInternal(focused, false);
        }

        CanvasGroup openingVisibility;
        internal void HideBeforeOpening()
        {
            openingVisibility = gameObject.AddComponent<CanvasGroup>();
            openingVisibility.interactable = false;
            openingVisibility.blocksRaycasts = false;
            openingVisibility.alpha = 0f;
        }

        void RefreshInternal(bool focused, bool suppressForAutomated)
        {
            if (game == null) return;
            ResolveReferences();
            if (openingVisibility)
            {
                openingVisibility.alpha = game.started ? 1f : 0f;
                if (!game.started) return;
            }

            KitchenModel model = game.model;
            if (model == null) return;

            HudState hud = game.ReadHudState();
            // focused 只决定本轮表现层是否显示交互，不回写 PauseInputs、PauseGate 或模型；真实暂停仍只由 game.Paused 决定。
            // 自动模式抑制失焦页时，生产交互仍按 HUD 快照照常显示。
            bool interaction = hud.interactionVisible && (focused || suppressForAutomated);
            Spot displayPan = game.FocusedBakingSpot ?? (model.FireAt(Spot.Pan2) ? Spot.Pan2 : Spot.Pan);
            Spot otherPan = displayPan == Spot.Pan ? Spot.Pan2 : Spot.Pan;
            if (model.CakeInPan(displayPan) == null && model.CakeInPan(otherPan) != null)
            { Spot empty = displayPan; displayPan = otherPan; otherPan = empty; }
            Item panCake = model.CakeInPan(displayPan);
            bool hasPan = panCake != null;
            bool hasUnread = model.rated != null && model.HasUnreadReviews;
            bool allOrdersDone = model.AllOrdersDone;

            if (!game.cookingHud)
            {
            // 1/2/3：旧 HUD 无条件常驻的标题、订单、可做三块。
            SetActive(titleText, true);
            SetActive(titleMeta, true);
            SetText(titleText, "喵不是蛋烘糕手吗！");
            SetText(titleMeta, allOrdersDone
                ? "全部订单已完成 · 共 " + model.book.orders.Length + " 单"
                : "第 " + (model.book.index + 1) + " / " + model.book.orders.Length
                + " 单 · 盘内加料 / " + game.settings.processingSeconds.ToString("0.#") + " 秒加工");

            SetActive(orderCustomer, true);
            SetActive(orderRequest, true);
            SetActive(orderPrice, true);
            SetText(orderCustomer, allOrdersDone
                ? "已全部完成"
                : model.settled
                ? "下一位客人"
                : "(" + (model.book.Current == null ? string.Empty : model.book.Current.customer) + ") "
                    + (model.served ? "已收到餐" : "的订单"));

            string request = allOrdersDone ? "已结算" : UiText.OrderRequest(model.book.Current);
            if (!SetText(orderRequest, request))
            {
                // 文本没变时不重新量排版；字号或高度已由前一次文字变化固定。
            }
            else
            {
                FitOrderRequest();
            }

            string price = allOrdersDone || model.book.Current == null
                ? string.Empty
                : model.served ? "本单 " + model.moneyOnTable + " 条待收" : "售价 " + model.book.Current.price + " 条";
            string priceLine = "金色小鱼干  " + model.balance + (price.Length == 0 ? string.Empty : "　·　" + price);
            if (SetText(orderPrice, priceLine)) FitOrderPrice();

            SetActive(nextCaption, true);
            SetActive(nextBody, true);
            SetText(nextCaption, "现在可以做什么");
            SetText(nextBody, model.NextStep());

            // 4：饼锅只在有锅时存在，进度口径逐字保留 I-23。
            SetActive(panCard, hasPan);
            SetActive(panCardShadow, hasPan);
            SetActive(panTitle, hasPan);
            SetActive(panFill, hasPan);
            SetActive(panHint, hasPan);
            SetActive(panTrack, hasPan);
            if (hasPan)
            {
                bool fire = model.FireAt(displayPan);
                Color panColor = fire || panCake.burnt ? Accent : Green;
                SetColor(panTitle, panColor);
                SetColor(panFill, fire ? Accent : Green);
                SetText(panTitle, (game.world.usingKitchenArt ? (displayPan == Spot.Pan ? "饼锅 1" : "饼锅 2") : "饼锅") + " · " + model.PanStageAt(displayPan));
                SetFill(panFill, Mathf.Clamp01(model.BakeTimeAt(displayPan) / (game.settings.bakingStageSeconds * 4f)));
                SetText(panHint, model.CakeInPan(otherPan) == null ? "留意颜色和提示音，熟了及时取出" : (otherPan == Spot.Pan ? "饼锅 1" : "饼锅 2") + " · " + model.PanStageAt(otherPan));
            }

            // 5：未读只看评价账本，不从 served 推断，也不在此处清已读。
            SetActive(unreadDot, hasUnread);
            SetActive(unreadLabel, hasUnread);
            if (hasUnread) SetText(unreadLabel, "Tab · 新评价");
            }
            else
            {
                foreach (Transform child in frame)
                    if (child.name.StartsWith("Title") || child.name.StartsWith("Order") ||
                        child.name.StartsWith("Next") || child.name.StartsWith("Pan") || child.name.StartsWith("Unread"))
                        SetActive(child, false);
            }

            SetActive(crosshair, interaction);
            // The artist kitchen is waiting for replacement bottom HUD art.
            bool bottomHud = interaction && !game.world.usingKitchenArt;
            SetActive(interactionCard, bottomHud);
            SetActive(interactionCardShadow, bottomHud);
            SetActive(interactionTarget, bottomHud);
            SetActive(interactionHint, bottomHud);
            if (bottomHud)
            {
                SetText(interactionTarget, hud.target);
                SetText(interactionHint, hud.hint);
            }

            bool workVisible = interaction && hud.workVisible;
            SetActive(workTrack, workVisible);
            SetActive(workFill, workVisible);
            if (workVisible) SetFill(workFill, Mathf.Clamp01(hud.workProgress));

            SetActive(heldCard, bottomHud);
            SetActive(heldCardShadow, bottomHud);
            SetActive(heldCaption, bottomHud);
            SetActive(heldName, bottomHud);
            if (bottomHud)
            {
                SetText(heldCaption, "手里拿着");
                SetText(heldName, model.held == null ? "空手" : model.held.Name);
            }

            SetActive(controls, bottomHud);
            SetActive(message, bottomHud);
            if (bottomHud)
            {
                SetText(controls, "WASD 移动   鼠标转视角   F 拿放 / 按住加工   E 对折   Tab 平板（设置 / 评价 / 上新 / 订货 / 排行）   Esc 暂停   按住右键显示指针");
                SetText(message, model.message);
            }

            // 旧 OnGUI 的优先级：!started → menu → tablet → 失焦。平板由后安装的兄弟页覆盖，
            // 因此这里必须显式排除 tablet.IsOpen，不能只依赖 HUD 子树的 z 顺序。
            bool showFocus = game.started && !game.menuOpen && !game.tablet.IsOpen
                && !focused && !suppressForAutomated;
            SetActive(focusOverlay, showFocus);
            SetActive(focusScrim, showFocus);
            SetActive(focusCard, showFocus);
            SetActive(focusTitle, showFocus);
            SetActive(focusBody, showFocus);
            if (showFocus)
            {
                SetText(focusTitle, "已暂停 · 点击游戏窗口继续");
                SetText(focusBody, "切到其他窗口时，锅和加工计时都会停下。");
            }
        }

        void FitOrderRequest()
        {
            if (orderRequest == null) return;

            float maxHeight = HudLayout.OrderPriceRect.y - HudLayout.OrderRequestRect.y - 2f;
            int chosen = OrderRequestMaxFontSize;
            float preferred = 0f;
            for (int size = OrderRequestMaxFontSize; size >= OrderRequestMinFontSize; size--)
            {
                orderRequest.fontSize = size;
                preferred = orderRequest.preferredHeight;
                chosen = size;
                if (preferred <= maxHeight + 0.01f) break;
            }

            orderRequest.fontSize = chosen;
            float height = Mathf.Max(HudLayout.OrderRequestRect.height, Mathf.Ceil(preferred));
            orderRequestHeight = height;
            SetTopRect((RectTransform)orderRequest.transform, HudLayout.OrderRequestRect.x,
                HudLayout.OrderRequestRect.y, HudLayout.OrderRequestRect.width, height);

            // 已知最长订单若因字体度量差异超过预留高度，价格行跟着下移，页面仍完整显示全文。
            orderPriceTop = Mathf.Max(HudLayout.OrderPriceRect.y,
                HudLayout.OrderRequestRect.y + orderRequestHeight + 2f);
            SetTopRect((RectTransform)orderPrice.transform, HudLayout.OrderPriceRect.x,
                orderPriceTop, HudLayout.OrderPriceRect.width, HudLayout.OrderPriceRect.height);
            FitOrderPrice();
        }

        void FitOrderPrice()
        {
            if (orderPrice == null) return;
            float room = Mathf.Max(HudLayout.OrderPriceRect.height,
                HudLayout.OrderCardRect.yMax - orderPriceTop - 2f);
            int chosen = OrderPriceMaxFontSize;
            float preferred = 0f;
            for (int size = OrderPriceMaxFontSize; size >= OrderPriceMinFontSize; size--)
            {
                orderPrice.fontSize = size;
                preferred = orderPrice.preferredHeight;
                chosen = size;
                if (preferred <= room + 0.01f) break;
            }
            orderPrice.fontSize = chosen;
            SetTopRect((RectTransform)orderPrice.transform, HudLayout.OrderPriceRect.x,
                orderPriceTop, HudLayout.OrderPriceRect.width, Mathf.Max(HudLayout.OrderPriceRect.height, Mathf.Ceil(preferred)));
        }

        void ResolveReferences()
        {
            if (referencesResolved && frame != null) return;
            if (frame == null) frame = Find<RectTransform>(HudLayout.Frame);
            if (frame == null) return;

            string f = HudLayout.Frame + "/";
            titleText = Find<Text>(f + HudLayout.TitleText);
            titleMeta = Find<Text>(f + HudLayout.TitleMeta);

            orderCustomer = Find<Text>(f + HudLayout.OrderCustomer);
            orderRequest = Find<Text>(f + HudLayout.OrderRequest);
            orderPrice = Find<Text>(f + HudLayout.OrderPrice);

            nextCaption = Find<Text>(f + HudLayout.NextCaption);
            nextBody = Find<Text>(f + HudLayout.NextBody);

            panCard = Find<RectTransform>(f + HudLayout.PanCard);
            panCardShadow = Find<RectTransform>(f + HudLayout.PanCard + HudLayout.ShadowSuffix);
            panTitle = Find<Text>(f + HudLayout.PanTitle);
            panTrack = Find<RectTransform>(f + HudLayout.PanTrack);
            panHint = Find<Text>(f + HudLayout.PanHint);
            panFill = Find<Image>(f + HudLayout.PanFill);

            unreadDot = Find<RectTransform>(f + HudLayout.UnreadDot);
            unreadLabel = Find<Text>(f + HudLayout.UnreadLabel);

            crosshair = Find<RectTransform>(f + HudLayout.Crosshair);
            interactionCard = Find<RectTransform>(f + HudLayout.InteractionCard);
            interactionCardShadow = Find<RectTransform>(f + HudLayout.InteractionCard + HudLayout.ShadowSuffix);
            interactionTarget = Find<Text>(f + HudLayout.InteractionTarget);
            interactionHint = Find<Text>(f + HudLayout.InteractionHint);
            workTrack = Find<RectTransform>(f + HudLayout.WorkTrack);
            workFill = Find<Image>(f + HudLayout.WorkFill);

            heldCard = Find<RectTransform>(f + HudLayout.HeldCard);
            heldCardShadow = Find<RectTransform>(f + HudLayout.HeldCard + HudLayout.ShadowSuffix);
            heldCaption = Find<Text>(f + HudLayout.HeldCaption);
            heldName = Find<Text>(f + HudLayout.HeldName);
            controls = Find<Text>(f + HudLayout.Controls);
            message = Find<Text>(f + HudLayout.Message);

            focusOverlay = Find<RectTransform>(HudLayout.FocusOverlay);
            string o = HudLayout.FocusOverlay + "/";
            focusScrim = Find<RectTransform>(o + HudLayout.FocusScrim);
            focusCard = Find<RectTransform>(o + HudLayout.FocusCard);
            focusTitle = Find<Text>(o + HudLayout.FocusTitle);
            focusBody = Find<Text>(o + HudLayout.FocusBody);

            SetHudGraphicsNonRaycast();
            referencesResolved = true;
        }

        void SetHudGraphicsNonRaycast()
        {
            foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
            {
                // 唯一例外是失焦页的 scrim：它必须接收/阻挡指针，直到窗口重新获得焦点。
                bool isFocusScrim = focusScrim != null && graphic.transform == focusScrim;
                if (graphic.raycastTarget != isFocusScrim) graphic.raycastTarget = isFocusScrim;
            }
        }

        T Find<T>(string path) where T : Component
        {
            Transform node = transform.Find(path);
            return node == null ? null : node.GetComponent<T>();
        }

        static bool SetText(Text text, string value)
        {
            if (text == null || text.text == value) return false;
            text.text = value;
            return true;
        }

        static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
                component.gameObject.SetActive(active);
        }

        static void SetColor(Graphic graphic, Color color)
        {
            if (graphic != null && graphic.color != color) graphic.color = color;
        }

        static void SetFill(Image image, float amount)
        {
            if (image != null && !Mathf.Approximately(image.fillAmount, amount)) image.fillAmount = amount;
        }

        static void SetTopRect(RectTransform rect, float x, float y, float width, float height)
        {
            if (rect == null) return;
            Vector2 position = new Vector2(x, -y);
            Vector2 size = new Vector2(width, height);
            if (rect.anchoredPosition != position) rect.anchoredPosition = position;
            if (rect.sizeDelta != size) rect.sizeDelta = size;
        }
    }
}

