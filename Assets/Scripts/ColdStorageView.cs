using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M4-S1：冷冻柜整页的程序合同壳。只负责页面结构、三张卡、滚动、返回、暂停与光标接管；
    /// 图标用占位色块，拿取/放下按钮保持禁用，S2 再接 TryTakeCold/TryPutBackCold。
    /// </summary>
    public sealed class ColdStorageView : MonoBehaviour
    {
        public const string RootName = "ColdStorage";

        sealed class Card
        {
            public ColdSku sku;
            public Ingredient ingredient;
            public Text stock;
            public Button take;
            public Button put;
        }

        static readonly ColdSku[] Skus = { ColdSku.Ham, ColdSku.Strawberry, ColdSku.Cream };
        static readonly string[] Labels = { "整段火腿", "整颗草莓", "淡奶油" };
        static readonly string[] Descriptions = {
            "冷冻柜原料，取出后到菜板切碎。",
            "冷冻柜原料，送到神奇的冰箱加工。",
            "冷冻柜原料，用空小碗接取。",
        };
        static readonly Color[] IconColors = {
            new Color(0.78f, 0.42f, 0.36f, 1f),
            new Color(0.82f, 0.18f, 0.25f, 1f),
            new Color(0.95f, 0.90f, 0.72f, 1f),
        };

        readonly List<Card> cards = new List<Card>();
        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        Font font;
        ScrollRect scroll;
        Text footer;
        Text status;
        bool built;

        public bool IsOpen { get { return gameObject.activeSelf; } }

        public void Bind(KitchenGame owner, Canvas host, CanvasScaler scale)
        {
            game = owner;
            canvas = host;
            scaler = scale;
            Build();
            gameObject.SetActive(false);
        }

        public void Open()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            RefreshCards();
            SetDefaultStatus();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            if (game != null) game.NotifyColdStorageOpened();
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            if (game != null) game.NotifyColdStorageClosed();
        }

        /// <summary>S2 完成取放后调用；S1 只在打开时刷新库存文字。</summary>
        public void RefreshCards()
        {
            if (!built) return;
            for (int i = 0; i < cards.Count; i++)
            {
                Card card = cards[i];
                int have = game != null && game.model != null ? game.model.ColdStockOf(card.ingredient) : 0;
                int reserved = game != null && game.model != null ? game.model.ColdReservedOf(card.ingredient) : 0;
                if (card.stock != null)
                    card.stock.text = "剩余 " + have + " / " + KitchenModel.ColdCapacityPerItem
                        + (reserved > 0 ? "　·　待收 " + reserved : "");

                string reason;
                bool canTake = game != null && game.model != null && game.model.commerce != null
                    && game.model.commerce.CanTakeCold(card.ingredient, out reason);
                if (card.take != null) card.take.interactable = canTake;

                bool canPut = false;
                if (game != null && game.model != null && game.model.commerce != null && game.model.held != null)
                {
                    Ingredient heldId;
                    if (Ingredients.TryFromKind(game.model.held.kind, out heldId) && heldId == card.ingredient)
                        canPut = game.model.commerce.CanPutBackCold(game.model.held, out reason);
                }
                if (card.put != null) card.put.interactable = canPut;
            }
        }

        public void SetStatus(string message)
        {
            if (status != null) status.text = message ?? string.Empty;
        }

        void SetDefaultStatus()
        {
            if (game == null || game.model == null)
            {
                SetStatus("冷柜尚未就绪。");
                return;
            }
            if (game.model.held == null)
            {
                SetStatus("选择要拿取的原料；淡奶油需要先拿空小碗。");
                return;
            }
            Ingredient heldId;
            if (Ingredients.TryFromKind(game.model.held.kind, out heldId) && IntroduceAndFridgeContract.IsCold(heldId))
                SetStatus("手持 " + game.model.held.Name + "；可放回对应货位。");
            else
                SetStatus("手里拿着非冷柜原料；先放下再取料。");
        }

        void OnTake(ColdSku sku)
        {
            if (game == null) return;
            string reason;
            if (!game.TryTakeColdFromStorage(sku, out reason))
            {
                SetStatus(reason);
                RefreshCards();
                return;
            }
            SetStatus("已取出" + LabelOf(sku) + "。");
            RefreshCards();
        }

        void OnPut()
        {
            if (game == null) return;
            string reason;
            if (!game.TryPutBackColdFromStorage(out reason))
            {
                SetStatus(reason);
                RefreshCards();
                return;
            }
            SetStatus("已放回冷柜。");
            RefreshCards();
        }

        static string LabelOf(ColdSku sku)
        {
            for (int i = 0; i < Skus.Length; i++)
                if (Skus[i] == sku) return Labels[i];
            return "原料";
        }

        void Build()
        {
            if (built) return;
            built = true;

            var background = gameObject.AddComponent<Image>();
            background.sprite = WhiteSprite();
            background.color = new Color(0.03f, 0.04f, 0.06f, 0.82f);
            background.raycastTarget = true;

            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            RectTransform panel = CreateRect("Panel", transform);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(1120f, 720f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.sprite = WhiteSprite();
            panelImage.color = new Color(0.10f, 0.11f, 0.14f, 0.98f);

            Text title = CreateText(panel, "Title", "仓库冷冻柜", 30, TextAnchor.MiddleLeft, Color.white);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.offsetMin = new Vector2(40f, -88f);
            title.rectTransform.offsetMax = new Vector2(-220f, -28f);

            Text subtitle = CreateText(panel, "Subtitle", "整段火腿、整颗草莓、淡奶油 · 每种最多 10 份", 16,
                TextAnchor.MiddleLeft, new Color(0.72f, 0.76f, 0.82f, 1f));
            subtitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            subtitle.rectTransform.pivot = new Vector2(0f, 1f);
            subtitle.rectTransform.offsetMin = new Vector2(40f, -126f);
            subtitle.rectTransform.offsetMax = new Vector2(-220f, -94f);

            Button back = CreateButton(panel, "Back", "返回", new Vector2(140f, 46f), new Color(0.22f, 0.25f, 0.31f, 1f));
            RectTransform backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(1f, 1f);
            backRect.pivot = new Vector2(1f, 1f);
            backRect.anchoredPosition = new Vector2(-36f, -34f);
            back.onClick.AddListener(Close);

            RectTransform scrollRoot = CreateRect("ScrollRoot", panel);
            scrollRoot.anchorMin = new Vector2(0f, 0f);
            scrollRoot.anchorMax = new Vector2(1f, 1f);
            scrollRoot.offsetMin = new Vector2(40f, 104f);
            scrollRoot.offsetMax = new Vector2(-96f, -142f);

            scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = CreateRect("Viewport", scrollRoot);
            Stretch(viewport);
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.sprite = WhiteSprite();
            viewportImage.color = new Color(1f, 1f, 1f, 0.015f);
            viewportImage.raycastTarget = true;
            var mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            RectTransform content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            RectTransform barRect = CreateRect("Scrollbar", panel);
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.anchoredPosition = new Vector2(-34f, -38f);
            barRect.sizeDelta = new Vector2(18f, -220f);
            var barImage = barRect.gameObject.AddComponent<Image>();
            barImage.sprite = WhiteSprite();
            barImage.color = new Color(0.18f, 0.20f, 0.25f, 1f);
            var bar = barRect.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.targetGraphic = barImage;

            RectTransform handle = CreateRect("Handle", barRect);
            Stretch(handle);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = WhiteSprite();
            handleImage.color = new Color(0.65f, 0.72f, 0.80f, 1f);
            bar.handleRect = handle;
            bar.size = 0.3f;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            for (int i = 0; i < Skus.Length; i++)
            {
                Card card = CreateCard(content, Skus[i], Labels[i], Descriptions[i], IconColors[i]);
                cards.Add(card);
            }

            status = CreateText(panel, "Status", "", 15, TextAnchor.MiddleLeft,
                new Color(0.92f, 0.78f, 0.45f, 1f));
            status.rectTransform.anchorMin = new Vector2(0f, 0f);
            status.rectTransform.anchorMax = new Vector2(1f, 0f);
            status.rectTransform.pivot = new Vector2(0f, 0f);
            status.rectTransform.offsetMin = new Vector2(40f, 62f);
            status.rectTransform.offsetMax = new Vector2(-40f, 96f);

            footer = CreateText(panel, "Footer", "Esc 返回　·　取放只处理 1 份；火腿/草莓需空手，淡奶油需空小碗", 14,
                TextAnchor.MiddleLeft, new Color(0.62f, 0.66f, 0.72f, 1f));
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0f, 0f);
            footer.rectTransform.offsetMin = new Vector2(40f, 18f);
            footer.rectTransform.offsetMax = new Vector2(-40f, 52f);
        }

        Card CreateCard(Transform parent, ColdSku sku, string label, string description, Color iconColor)
        {
            RectTransform cardRect = CreateRect("Card_" + sku, parent);
            cardRect.sizeDelta = new Vector2(0f, 172f);
            var layoutElement = cardRect.gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 172f;
            var cardImage = cardRect.gameObject.AddComponent<Image>();
            cardImage.sprite = WhiteSprite();
            cardImage.color = new Color(0.16f, 0.18f, 0.22f, 1f);

            RectTransform icon = CreateRect("Icon", cardRect);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(26f, 0f);
            icon.sizeDelta = new Vector2(92f, 92f);
            var iconImage = icon.gameObject.AddComponent<Image>();
            iconImage.sprite = WhiteSprite();
            iconImage.color = iconColor;
            Text iconText = CreateText(icon, "IconText", label.Substring(0, 1), 28, TextAnchor.MiddleCenter, Color.white);
            Stretch(iconText.rectTransform);

            Text name = CreateText(cardRect, "Name", label, 24, TextAnchor.MiddleLeft, Color.white);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0f, 1f);
            name.rectTransform.offsetMin = new Vector2(140f, -54f);
            name.rectTransform.offsetMax = new Vector2(-290f, -16f);

            Text desc = CreateText(cardRect, "Desc", description, 16, TextAnchor.UpperLeft,
                new Color(0.72f, 0.76f, 0.82f, 1f));
            desc.rectTransform.anchorMin = new Vector2(0f, 1f);
            desc.rectTransform.anchorMax = new Vector2(1f, 1f);
            desc.rectTransform.pivot = new Vector2(0f, 1f);
            desc.rectTransform.offsetMin = new Vector2(140f, -108f);
            desc.rectTransform.offsetMax = new Vector2(-290f, -58f);

            Text stock = CreateText(cardRect, "Stock", "剩余 0 / 10", 16, TextAnchor.MiddleLeft,
                new Color(0.88f, 0.78f, 0.46f, 1f));
            stock.rectTransform.anchorMin = new Vector2(0f, 0f);
            stock.rectTransform.anchorMax = new Vector2(0f, 0f);
            stock.rectTransform.pivot = new Vector2(0f, 0f);
            stock.rectTransform.anchoredPosition = new Vector2(140f, 22f);
            stock.rectTransform.sizeDelta = new Vector2(240f, 30f);

            Button take = CreateButton(cardRect, "Take", "拿取", new Vector2(108f, 44f), new Color(0.30f, 0.36f, 0.45f, 1f));
            RectTransform takeRect = (RectTransform)take.transform;
            takeRect.anchorMin = takeRect.anchorMax = new Vector2(1f, 0.5f);
            takeRect.pivot = new Vector2(1f, 0.5f);
            takeRect.anchoredPosition = new Vector2(-142f, 0f);
            take.interactable = false;

            Button put = CreateButton(cardRect, "Put", "放下", new Vector2(108f, 44f), new Color(0.30f, 0.36f, 0.45f, 1f));
            RectTransform putRect = (RectTransform)put.transform;
            putRect.anchorMin = putRect.anchorMax = new Vector2(1f, 0.5f);
            putRect.pivot = new Vector2(1f, 0.5f);
            putRect.anchoredPosition = new Vector2(-22f, 0f);
            put.interactable = false;

            take.onClick.AddListener(() => OnTake(sku));
            put.onClick.AddListener(OnPut);

            return new Card { sku = sku, ingredient = IngredientOf(sku), stock = stock, take = take, put = put };
        }

        static Ingredient IngredientOf(ColdSku sku)
        {
            Ingredient id;
            IntroduceAndFridgeContract.TryIngredientOf(sku, out id);
            return id;
        }

        Button CreateButton(Transform parent, string name, string label, Vector2 size, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = WhiteSprite();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text text = CreateText(rect, "Label", label, 18, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        Text CreateText(Transform parent, string name, string value, int size, TextAnchor alignment, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Sprite whiteSprite;
        static Sprite WhiteSprite()
        {
            if (whiteSprite != null) return whiteSprite;
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            whiteSprite.name = "ColdStorageWhite";
            return whiteSprite;
        }
    }
}
