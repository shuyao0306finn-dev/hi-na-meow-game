using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001 · S2（<c>I-02</c> / <c>I-05</c> / <c>I-06</c> / <c>I-07</c> / <c>I-43</c> / <c>I-44</c>）：
    /// 平板五软件的 uGUI 视图。挂在 <c>Assets/Resources/UI/Tablet.prefab</c> 的根上，
    /// 由 <see cref="KitchenUi"/> 在运行时实例化并注入 <see cref="KitchenGame"/>。
    ///
    /// 三条边界，写在这里是为了以后别顺手越过去：
    ///   1. **只读模型、只调公开入口**：设置页直调 <c>SetLights</c>/<c>SetBgm</c>/<c>SetMusicVolume</c>
    ///      （<c>I-44</c> 豁免，不包命令）；上新 / 订货只走 <c>CommerceState</c> 与 <c>TabletCart</c>；
    ///      平板的开合与翻页只走 <see cref="TabletState"/>。这里不新增第五个暂停源（<c>§2</c> 约束 4）。
    ///   2. **不画字进贴图**：所有中文都由 <c>world.chineseFont</c> 在运行时赋给 <c>Text.font</c>（`§5.4`）。
    ///   3. **节点名与设计矩形唯一真源在 <see cref="TabletLayout.TabletUi"/>**：本文件按名取节点，
    ///      名字改了会编译失败而不是静默错位。
    ///
    /// `V3` 的「逐条实际显示才清未读」在新框架里的等价物见 <see cref="MarkVisibleReviewsRead"/>：
    /// uGUI 没有「这一帧画了几行」的天然来源，改成「整行完全进入视口即算看见」（<c>I-02</c>）。
    /// </summary>
    public class TabletView : MonoBehaviour
    {
        // ── 依赖 ────────────────────────────────────────────────────────
        KitchenGame game;
        Font font;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform frame;
        RectTransform scrimRoot;
        RectTransform shell;
        Text titleText, hintText;
        RectTransform backRect;
        Button backButton;

        // 桌面
        RectTransform desktop;
        readonly RectTransform[] tiles = new RectTransform[5];
        readonly Text[] tileNames = new Text[5];
        readonly Text[] tileBadges = new Text[5];

        // 五页
        readonly Dictionary<TabletApp, RectTransform> pages = new Dictionary<TabletApp, RectTransform>();

        // 设置
        Button lightButton, bgmButton;
        Text lightLabel, bgmLabel, volumeText;
        RectTransform volumeFill;
        Button vol0, volMinus, volPlus, vol100;
        float volumeBarWidth;

        // 评价
        Text summaryText;
        ScrollRect scroll;
        RectTransform viewport, content;
        RectTransform reviewTemplate;
        readonly List<RectTransform> reviewRows = new List<RectTransform>();
        readonly List<string> reviewRowIds = new List<string>();
        bool reviewsDirty = true;
        int lastReviewCount = -1;
        int lastTypingReviewCount = -1;

        // 上新
        readonly RectTransform[] unlockRows = new RectTransform[6];
        readonly Text[] unlockNames = new Text[6];
        readonly Text[] unlockStatus = new Text[6];
        readonly Button[] unlockActions = new Button[6];

        // 订货
        readonly RectTransform[] supplyRows = new RectTransform[7];
        readonly Text[] supplyNames = new Text[7];
        readonly Text[] supplyStocks = new Text[7];
        readonly Text[] supplyQtys = new Text[7];
        readonly Button[] supplyMinus = new Button[7];
        readonly Button[] supplyPlus = new Button[7];
        Text supplyTotal, supplyNote;
        Button supplySubmit;

        // 排行
        Text rankingBig, rankingBody;

        /// <summary>门店配色，取自 <c>KitchenHud</c> 的 ink / muted / green / accent（M-06 观感一致）。</summary>
        static readonly Color Ink = new Color(0.18f, 0.25f, 0.22f);
        static readonly Color Muted = new Color(0.42f, 0.46f, 0.40f);
        static readonly Color Paper = new Color(0.99f, 0.97f, 0.90f, 0.97f);
        static readonly Color Accent = new Color(0.83f, 0.47f, 0.24f);
        static readonly Color Green = new Color(0.31f, 0.49f, 0.38f);
        static readonly Color Secondary = new Color(0.87f, 0.88f, 0.80f);
        static readonly Color TileColor = new Color(0.90f, 0.88f, 0.79f);
        static readonly Color Scrim = new Color(0.10f, 0.16f, 0.13f, 0.72f);

        /// <summary>与 IMGUI 版一致的六个食材顺序（土豆开局就会，其余五项教学解锁）。</summary>
        static readonly Ingredient[] UnlockOrder =
        {
            Ingredient.Potato, Ingredient.Ham, Ingredient.Floss,
            Ingredient.Strawberry, Ingredient.Chocolate, Ingredient.Cream,
        };

        /// <summary>审计入口：给 <see cref="LayoutAudit"/> 与验收探针用。</summary>
        public RectTransform Frame { get { return frame; } }
        public CanvasScaler Scaler { get { return scaler; } }
        public ScrollRect ReviewsScroll { get { return scroll; } }
        public int ReviewRowCount { get { return reviewRows.Count; } }

        // ── 绑定 ────────────────────────────────────────────────────────

        /// <summary>由 <see cref="KitchenUi"/> 注入。必须在 <c>Awake</c> 之后、第一次 <c>Refresh</c> 之前调用。</summary>
        public void Bind(KitchenGame owner, Canvas ownerCanvas, CanvasScaler ownerScaler)
        {
            game = owner;
            canvas = ownerCanvas;
            scaler = ownerScaler;
            font = owner != null && owner.world != null ? owner.world.chineseFont : null;
            CacheNodes();
            ApplyFonts();
            WireCallbacks();
            Refresh(true);
        }

        /// <summary>
        /// M3-D3：正式重开时清掉上一回合的评价行缓存。只复位本视图的显示状态：
        /// 销毁旧行与 reviewRowIds、把行数缓存置为 -1、要求下次打开时重建、滚动停惯性归顶、
        /// 隐藏平板与遮罩，并清掉只属于本平板子树的键盘选择。这里不读模型、不标已读、
        /// 不写保存，也不改正常 <see cref="Refresh(bool)"/> 的语义。旧模式的重开不调用本方法。
        /// </summary>
        public void ResetRoundView()
        {
            for (int i = 0; i < reviewRows.Count; i++)
            {
                if (reviewRows[i] == null) continue;
                reviewRows[i].gameObject.SetActive(false);
                Destroy(reviewRows[i].gameObject);
            }
            reviewRows.Clear();
            reviewRowIds.Clear();
            lastReviewCount = -1;
            lastTypingReviewCount = -1;
            reviewsDirty = true;
            if (game != null) game.StopReviewTyping();

            if (content != null)
            {
                // 内容高度先回到初始值；下次重建评价行时会按实际条目重新加高。
                float minHeight = viewport != null ? viewport.rect.height : 0f;
                content.sizeDelta = new Vector2(0f, Mathf.Max(0f, minHeight));
            }
            if (scroll != null)
            {
                scroll.StopMovement();
                scroll.velocity = Vector2.zero;
                scroll.horizontalNormalizedPosition = 0f;
                scroll.verticalNormalizedPosition = 1f;
            }

            if (frame != null) frame.gameObject.SetActive(false);
            if (scrimRoot != null) scrimRoot.gameObject.SetActive(false);

            // 只在焦点位于平板子树内时清 selection；别的页面的键盘焦点保持不动。
            EventSystem events = EventSystem.current;
            if (events != null)
            {
                GameObject selected = events.currentSelectedGameObject;
                if (selected != null && selected.transform.IsChildOf(transform))
                    events.SetSelectedGameObject(null);
            }
        }

        void CacheNodes()
        {
            frame = Find<RectTransform>(TabletLayout.TabletUi.Frame);
            scrimRoot = Find<RectTransform>(TabletLayout.TabletUi.Scrim);
            shell = Find<RectTransform>(TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Shell);
            titleText = Find<Text>(TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Title);
            hintText = Find<Text>(TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Hint);
            backButton = Find<Button>(TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Back);
            backRect = backButton != null ? backButton.transform as RectTransform : null;

            string f = TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Desktop;
            desktop = Find<RectTransform>(TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Desktop);
            for (int i = 0; i < 5; i++)
            {
                string tile = f + "/" + TabletLayout.TabletUi.TilePrefix + i;
                tiles[i] = Find<RectTransform>(tile);
                tileNames[i] = Find<Text>(tile + "/" + TabletLayout.TabletUi.TileName);
                tileBadges[i] = Find<Text>(tile + "/" + TabletLayout.TabletUi.TileBadge);
            }

            foreach (TabletApp app in TabletState.Apps)
            {
                string p = TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.PageOf(app);
                pages[app] = Find<RectTransform>(p);
            }

            string st = PagePath(TabletApp.Settings);
            lightButton = Find<Button>(st + "/" + TabletLayout.TabletUi.LightButton);
            bgmButton = Find<Button>(st + "/" + TabletLayout.TabletUi.BgmButton);
            lightLabel = FindLabel(lightButton);
            bgmLabel = FindLabel(bgmButton);
            volumeText = Find<Text>(st + "/" + TabletLayout.TabletUi.VolumeText);
            volumeFill = Find<RectTransform>(st + "/" + TabletLayout.TabletUi.VolumeBar + "/" + TabletLayout.TabletUi.VolumeFill);
            vol0 = Find<Button>(st + "/" + TabletLayout.TabletUi.Vol0);
            volMinus = Find<Button>(st + "/" + TabletLayout.TabletUi.VolMinus);
            volPlus = Find<Button>(st + "/" + TabletLayout.TabletUi.VolPlus);
            vol100 = Find<Button>(st + "/" + TabletLayout.TabletUi.Vol100);
            RectTransform bar = Find<RectTransform>(st + "/" + TabletLayout.TabletUi.VolumeBar);
            volumeBarWidth = bar != null ? bar.rect.width : 0f;

            string rv = PagePath(TabletApp.Reviews);
            summaryText = Find<Text>(rv + "/" + TabletLayout.TabletUi.Summary);
            scroll = Find<ScrollRect>(rv + "/" + TabletLayout.TabletUi.Scroll);
            viewport = Find<RectTransform>(rv + "/" + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport);
            content = Find<RectTransform>(rv + "/" + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport + "/" + TabletLayout.TabletUi.Content);
            reviewTemplate = Find<RectTransform>(rv + "/" + TabletLayout.TabletUi.Scroll + "/" + TabletLayout.TabletUi.Viewport + "/" + TabletLayout.TabletUi.Content + "/" + TabletLayout.TabletUi.ReviewTemplate);

            string un = PagePath(TabletApp.Unlocks);
            for (int i = 0; i < 6; i++)
            {
                string row = un + "/" + TabletLayout.TabletUi.RowPrefix + i;
                unlockRows[i] = Find<RectTransform>(row);
                unlockNames[i] = Find<Text>(row + "/" + TabletLayout.TabletUi.RowName);
                unlockStatus[i] = Find<Text>(row + "/" + TabletLayout.TabletUi.RowStatus);
                unlockActions[i] = Find<Button>(row + "/" + TabletLayout.TabletUi.RowAction);
            }

            string sp = PagePath(TabletApp.Supply);
            for (int i = 0; i < 7; i++)
            {
                string row = sp + "/" + TabletLayout.TabletUi.RowPrefix + i;
                supplyRows[i] = Find<RectTransform>(row);
                supplyNames[i] = Find<Text>(row + "/" + TabletLayout.TabletUi.RowName);
                supplyStocks[i] = Find<Text>(row + "/" + TabletLayout.TabletUi.RowStock);
                supplyQtys[i] = Find<Text>(row + "/" + TabletLayout.TabletUi.RowQty);
                supplyMinus[i] = Find<Button>(row + "/" + TabletLayout.TabletUi.RowMinus);
                supplyPlus[i] = Find<Button>(row + "/" + TabletLayout.TabletUi.RowPlus);
            }
            supplyTotal = Find<Text>(sp + "/" + TabletLayout.TabletUi.Total);
            supplyNote = Find<Text>(sp + "/" + TabletLayout.TabletUi.Note);
            supplySubmit = Find<Button>(sp + "/" + TabletLayout.TabletUi.Submit);

            string rk = PagePath(TabletApp.Ranking);
            rankingBig = Find<Text>(rk + "/" + TabletLayout.TabletUi.Big);
            rankingBody = Find<Text>(rk + "/" + TabletLayout.TabletUi.Body);

            if (reviewTemplate != null) reviewTemplate.gameObject.SetActive(false);
        }

        static string PagePath(TabletApp app)
        {
            return TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.PageOf(app);
        }

        T Find<T>(string path) where T : Component
        {
            Transform t = string.IsNullOrEmpty(path) ? null : transform.Find(path);
            return t == null ? null : t.GetComponent<T>();
        }

        static Text FindLabel(Button button)
        {
            if (button == null) return null;
            Transform t = button.transform.Find(TabletLayout.TabletUi.Label);
            return t == null ? null : t.GetComponent<Text>();
        }

        /// <summary>ADR §5.4：中文一律运行时注入，prefab 里 <c>Text.font</c> 是空的。</summary>
        void ApplyFonts()
        {
            if (font == null) return;
            foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = font;
        }

        // ── 回调接线（唯一的一处：所有点击都在这里）─────────────────────

        void WireCallbacks()
        {
            if (backButton != null) backButton.onClick.AddListener(() => { if (game != null) game.tablet.Back(); });
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                Button b = tiles[i] != null ? tiles[i].GetComponentInChildren<Button>(true) : null;
                if (b != null) b.onClick.AddListener(() => { if (game != null) game.tablet.OpenApp(TabletState.Apps[index]); });
            }

            // I-44：设置页 6 个控件直调 public setter，不经过命令层。
            if (lightButton != null) lightButton.onClick.AddListener(() => { if (game != null) game.SetLights(!game.pref.lightsOn); });
            if (bgmButton != null) bgmButton.onClick.AddListener(() => { if (game != null) game.SetBgm(!game.pref.bgmOn); });
            if (vol0 != null) vol0.onClick.AddListener(() => { if (game != null) game.SetMusicVolume(0); });
            if (volMinus != null) volMinus.onClick.AddListener(() => { if (game != null) game.SetMusicVolume(Mathf.Max(0, game.pref.musicVolume - 10)); });
            if (volPlus != null) volPlus.onClick.AddListener(() => { if (game != null) game.SetMusicVolume(Mathf.Min(100, game.pref.musicVolume + 10)); });
            if (vol100 != null) vol100.onClick.AddListener(() => { if (game != null) game.SetMusicVolume(100); });

            // I-05：已购项按钮 interactable=false，点击不可能发生；这里只给未购项挂解锁。
            for (int i = 0; i < 6; i++)
            {
                int index = i;
                if (unlockActions[i] != null)
                    unlockActions[i].onClick.AddListener(() => UnlockAt(index));
            }

            // 订货页：加减只动购物车；下单只走 TabletCart.TrySubmit → CommerceState。
            for (int i = 0; i < 7; i++)
            {
                int index = i;
                if (supplyMinus[i] != null) supplyMinus[i].onClick.AddListener(() => { if (game != null) game.cart.Remove((SupplySku)index); });
                if (supplyPlus[i] != null) supplyPlus[i].onClick.AddListener(() => { if (game != null) game.cart.Add((SupplySku)index); });
            }
            if (supplySubmit != null) supplySubmit.onClick.AddListener(SubmitOrder);
        }

        void UnlockAt(int index)
        {
            if (game == null || index < 0 || index >= UnlockOrder.Length) return;
            Ingredient id = UnlockOrder[index];
            IngredientDef def = Ingredients.Of(id);
            string why;
            if (!game.model.commerce.TryUnlock(id, out why) && !string.IsNullOrEmpty(why)) game.model.message = why;
            else game.model.message = def.name + "学会了；现在可以在订货页买它。";
        }

        void SubmitOrder()
        {
            if (game == null) return;
            // I-06：已有待收箱时按钮是禁用的，走不到这里；模型层仍会再拒一次（V7 模型用例保留）。
            string why;
            if (game.cart.TrySubmit(game.model.commerce, out why))
                game.model.message = "下单成功；去补货窗对着箱子按 F。";
            else game.model.message = why;
        }

        // ── 每帧刷新 ────────────────────────────────────────────────────

        void LateUpdate()
        {
            if (game == null) return;
            Refresh(false);
        }

        /// <summary>
        /// 一次刷新只做「状态 → 文字 / interactable」的映射，不创建销毁节点
        /// （评价行是唯一例外，按条数变化重建）。
        /// </summary>
        public void Refresh(bool force)
        {
            if (game == null) return;
            TabletState tablet = game.tablet;

            bool open = tablet.IsOpen;
            bool opening = open && frame != null && !frame.gameObject.activeSelf;
            // 只开关子节点，不关自己：关掉根节点会让 LateUpdate 停摆，平板再也打不开。
            if (scrimRoot != null && scrimRoot.gameObject.activeSelf != open) scrimRoot.gameObject.SetActive(open);
            if (frame != null && frame.gameObject.activeSelf != open) frame.gameObject.SetActive(open);
            if (!open) { if (game != null) game.StopReviewTyping(); return; }
            if (opening && TryGetComponent(out Animator pageMotion)) pageMotion.Play("Enter", 0, 0f);
            if (tablet.Current != TabletApp.Reviews && game != null) game.StopReviewTyping();

            bool desktopOpen = tablet.Current == TabletApp.Desktop;
            if (desktop != null && desktop.gameObject.activeSelf != desktopOpen) desktop.gameObject.SetActive(desktopOpen);
            foreach (TabletApp app in TabletState.Apps)
            {
                RectTransform page;
                if (!pages.TryGetValue(app, out page) || page == null) continue;
                bool show = tablet.Current == app;
                if (page.gameObject.activeSelf != show) page.gameObject.SetActive(show);
            }
            if (backButton != null)
            {
                // 桌面没有「返回桌面」可回，隐藏掉（软件内才显示）。
                bool showBack = !desktopOpen;
                if (backButton.gameObject.activeSelf != showBack) backButton.gameObject.SetActive(showBack);
            }

            if (titleText != null) titleText.text = desktopOpen ? "平板" : TabletState.Label(tablet.Current);
            if (hintText != null) hintText.text = "Tab 关平板　·　Esc 返回桌面";

            if (desktopOpen) RefreshDesktop();
            else if (tablet.Current == TabletApp.Settings) RefreshSettings();
            else if (tablet.Current == TabletApp.Reviews) RefreshReviews(force);
            else if (tablet.Current == TabletApp.Unlocks) RefreshUnlocks();
            else if (tablet.Current == TabletApp.Supply) RefreshSupply();
            else if (tablet.Current == TabletApp.Ranking) RefreshRanking();
        }

        void RefreshDesktop()
        {
            for (int i = 0; i < 5; i++)
            {
                TabletApp app = TabletState.Apps[i];
                if (tileNames[i] != null) tileNames[i].text = TabletState.Label(app);
                if (tileBadges[i] != null) tileBadges[i].text = Badge(app);
            }
        }

        string Badge(TabletApp app)
        {
            switch (app)
            {
                case TabletApp.Settings: return (game.pref.lightsOn ? "灯 开" : "灯 关") + "\n音量 " + game.pref.musicVolume + "%";
                case TabletApp.Reviews: return "共 " + game.model.reviews.Count + " 条\n均分 " + game.model.reviews.AverageStarsText;
                case TabletApp.Unlocks: return "五项配方\n教学后开放";
                case TabletApp.Supply: return "原料补货\n下单即到箱";
                case TabletApp.Ranking: return "本地排行\n第三单固定 999";
                default: return "";
            }
        }

        void RefreshSettings()
        {
            if (lightLabel != null) lightLabel.text = game.pref.lightsOn ? "店灯：开（点此关灯）" : "店灯：关（点此开灯）";
            if (bgmLabel != null) bgmLabel.text = game.pref.bgmOn ? "环境音乐：开（点此关）" : "环境音乐：关（点此开）";
            if (volumeText != null) volumeText.text = game.pref.musicVolume + " %";
            if (volumeFill != null)
            {
                float width = volumeBarWidth > 0f ? volumeBarWidth : 760f;
                Vector2 size = volumeFill.sizeDelta;
                size.x = width * Mathf.Clamp01(game.pref.musicVolume / 100f);
                volumeFill.sizeDelta = size;
            }
            // 音量到边界时把对应档位按钮置灰，避免点了没反应（与 IMGUI 版语义一致但更明确）。
            if (vol0 != null) vol0.interactable = game.pref.musicVolume > 0;
            if (volMinus != null) volMinus.interactable = game.pref.musicVolume > 0;
            if (volPlus != null) volPlus.interactable = game.pref.musicVolume < 100;
            if (vol100 != null) vol100.interactable = game.pref.musicVolume < 100;
        }

        void RefreshReviews(bool force)
        {
            int count = game.model.reviews.Count;
            if (force || count != lastReviewCount) { reviewsDirty = true; lastReviewCount = count; }
            if (reviewsDirty) RebuildReviews();
            if (game.model.reviews.HasUnread && count != lastTypingReviewCount)
            {
                lastTypingReviewCount = count;
                game.PlayReviewTyping();
            }

            if (summaryText != null)
                summaryText.text = "共 " + count + " 条　·　均分 " + game.model.reviews.AverageStarsText
                                   + (game.model.reviews.HasUnread ? "　·　有新评价" : "");
        }

        /// <summary>
        /// I-07：不截断、不限条数。每行高度由 <c>Text.preferredHeight</c> 实测决定，
        /// 整列总高写回 <c>Content</c>，由 <c>ScrollRect</c> 纵向滚动。
        /// </summary>
        void RebuildReviews()
        {
            reviewsDirty = false;
            if (content == null) return;
            for (int i = 0; i < reviewRows.Count; i++)
                if (reviewRows[i] != null) Destroy(reviewRows[i].gameObject);
            reviewRows.Clear();
            reviewRowIds.Clear();

            IReadOnlyList<ReviewEntry> entries = game.model.reviews.Entries;
            float width = content.rect.width;
            if (width <= 0f) width = TabletLayout.TabletUi.ReviewsScrollRect.width;

            float y = 0f;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                ReviewEntry e = entries[i];
                var rowGo = new GameObject("ReviewRow", typeof(RectTransform));
                var row = (RectTransform)rowGo.transform;
                row.SetParent(content, false);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -y);
                row.sizeDelta = new Vector2(0f, 0f);

                var head = NewText(row, TabletLayout.TabletUi.ReviewHead, 18, Ink);
                head.text = e.customerName + "　·　" + e.stars + " / 5 星　·　" + e.CopiedCakeIngredientsText;
                head.rectTransform.anchorMin = new Vector2(0f, 1f);
                head.rectTransform.anchorMax = new Vector2(1f, 1f);
                head.rectTransform.pivot = new Vector2(0.5f, 1f);
                head.rectTransform.anchoredPosition = Vector2.zero;
                head.rectTransform.sizeDelta = new Vector2(0f, 26f);
                head.horizontalOverflow = HorizontalWrapMode.Wrap;
                head.verticalOverflow = VerticalWrapMode.Truncate;

                var body = NewText(row, TabletLayout.TabletUi.ReviewBody, 15, Muted);
                body.rectTransform.anchorMin = new Vector2(0f, 1f);
                body.rectTransform.anchorMax = new Vector2(1f, 1f);
                body.rectTransform.pivot = new Vector2(0.5f, 1f);
                body.rectTransform.anchoredPosition = new Vector2(0f, -28f);
                body.rectTransform.sizeDelta = new Vector2(0f, 0f);
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.verticalOverflow = VerticalWrapMode.Overflow;
                body.text = string.IsNullOrEmpty(e.comment) ? "（没有留言）" : e.comment;

                // 宽度先固定，preferredHeight 才是这个宽度下的真实换行高度。
                float bodyHeight = Mathf.Max(0f, body.preferredHeight);
                body.rectTransform.sizeDelta = new Vector2(0f, bodyHeight);

                float rowHeight = 28f + bodyHeight + 10f;
                row.sizeDelta = new Vector2(0f, rowHeight);

                reviewRows.Add(row);
                reviewRowIds.Add(e.reviewId);
                y += rowHeight;
            }

            // 列表内容至少铺满视口，否则 ScrollRect 会在视口下方留一条空白。
            // 注意不能用 content.rect.height 当下限：那是上一轮写进去的值，会越滚越高清不掉。
            float minHeight = viewport != null ? viewport.rect.height : 0f;
            content.sizeDelta = new Vector2(0f, Mathf.Max(y, minHeight));
            if (scroll != null)
            {
                scroll.content = content;
                scroll.vertical = true;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 20f;
            }
        }

        Text NewText(RectTransform parent, string name, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            return text;
        }

        /// <summary>
        /// `I-02`：uGUI 里「这一帧画了几条」没有直接来源，改成
        /// **整行完全落在视口内即标已读**（部分露出的不算，必须滚动到看全）。
        /// 打开桌面 / 打开别的软件都不会调用它，所以不会误清未读。
        /// </summary>
        void MarkVisibleReviewsRead()
        {
            if (game == null || viewport == null) return;
            Rect vp = LayoutAudit.WorldScreenRect(viewport);
            for (int i = 0; i < reviewRows.Count; i++)
            {
                if (reviewRows[i] == null) continue;
                Rect r = LayoutAudit.WorldScreenRect(reviewRows[i]);
                if (FullyInside(vp, r))
                    game.model.MarkReviewRead(reviewRowIds[i]);
            }
        }

        /// <summary>
        /// 行宽与视口宽在设计上相等，边界必然重合；<c>Rect.Contains</c> 对上边界是开区间，
        /// 直接用会把所有行都判成「没看全」，未读永远清不掉。所以边界留 1 px 容差。
        /// </summary>
        static bool FullyInside(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 1f && inner.xMax <= outer.xMax + 1f
                   && inner.yMin >= outer.yMin - 1f && inner.yMax <= outer.yMax + 1f;
        }

        void RefreshUnlocks()
        {
            bool economy = game.model.EconomyEnabled;
            for (int i = 0; i < 6; i++)
            {
                Ingredient id = UnlockOrder[i];
                IngredientDef def = Ingredients.Of(id);
                bool owned = economy && game.model.commerce.Unlocked(id);
                if (unlockNames[i] != null)
                    unlockNames[i].text = def.name + (id == Ingredient.Potato ? "（开局就会）" : "");
                if (unlockStatus[i] != null)
                    unlockStatus[i].text = !economy ? "旧试作模式：直接给好"
                        : owned ? "✓ 已购买" : "教学解锁 · 0 条";
                if (unlockActions[i] == null) continue;
                var label = FindLabel(unlockActions[i]);
                if (label != null) label.text = owned ? "—" : "学会";
                // I-05：已购就是真禁用（Disabled 触发器 + 不接收点击），不再是空回调占位。
                unlockActions[i].interactable = economy && !owned;
            }
        }

        void RefreshSupply()
        {
            bool economy = game.model.EconomyEnabled;
            for (int i = 0; i < 7; i++)
            {
                SupplySku sku = (SupplySku)i;
                int packs = game.cart.PacksOf(sku);
                // S2 截图复核发现的漏项：builder 建了 RowName 节点，但这里从没写过内容，
                // 七行首列全是空白（vision 读图时首列读不出商品名）。名称是静态的，写一次即可。
                if (supplyNames[i] != null) supplyNames[i].text = CommerceState.NameOf(sku);
                if (supplyStocks[i] != null)
                    supplyStocks[i].text = economy ? "库存 " + game.model.commerce.StockOf(sku) : "旧模式无库存";
                if (supplyQtys[i] != null) supplyQtys[i].text = packs + " 包";
                if (supplyMinus[i] != null) supplyMinus[i].interactable = economy && packs > 0;
                if (supplyPlus[i] != null) supplyPlus[i].interactable = economy && packs < CommerceState.MaxPacksPerLine;
            }

            string why;
            long total = game.cart.Total(out why);
            if (supplyTotal != null)
                supplyTotal.text = total < 0
                    ? "合计 —　·　现有 " + game.model.balance + " 条"
                    : "合计 " + total + " 条　·　现有 " + game.model.balance + " 条";

            bool blocked = economy && game.model.commerce.BoxWaiting;
            if (supplyNote != null)
            {
                supplyNote.text = !economy ? "当前是旧试作模式，没有订货流程。"
                    : blocked ? "已有待收的箱子：先去补货窗按 F 收掉，再下新的单。"
                    : "面粉 1 包 20 条 · 可用 4 次；其余 1 包 20 条 · 可用 2 次。";
            }
            if (supplySubmit != null)
            {
                var label = FindLabel(supplySubmit);
                if (label != null) label.text = blocked ? "先收现有箱子" : "下单";
                // I-06：真禁用。旧版是可点、靠 TrySubmit 拒绝。
                supplySubmit.interactable = economy && !blocked && total > 0;
            }
        }

        void RefreshRanking()
        {
            if (rankingBig != null)
                rankingBig.text = game.model.ranking > 0
                    ? "本次排名　第 " + game.model.ranking + " 名"
                    : "还没上榜：交付第三单的瞬间会记下名次。";
            if (rankingBody != null)
                rankingBody.text = "这是本机的固定展示：第三单交付的瞬间就记 999，不等末款到手，也不联网比对。\n"
                                   + "重开本轮会清空订单、余额、解锁、评价与排行，但保留音量设置和你已经保存的照片。";
        }

        void Update()
        {
            // 已读判定必须发生在布局算完之后（LateUpdate 刷过一轮），所以放在 Update 里读上一帧结果。
            if (game == null || !game.tablet.IsOpen || game.tablet.Current != TabletApp.Reviews) return;
            MarkVisibleReviewsRead();
        }
    }
}
