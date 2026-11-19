using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M2-U2（V10）：平板界面的<b>设计空间</b>布局表。所有矩形都以 1440×900 为基准，
    /// <see cref="KitchenHud"/> 用 <see cref="Scale(float,float)"/> + <see cref="OffsetX"/>/
    /// <see cref="OffsetY"/> 缩放到实际分辨率，检查入口用同一份表判断「有没有越界 / 被裁掉」。
    ///
    /// 把矩形放在这里而不是散在 OnGUI 里，是为了让 `V10` 能在无界面环境下算得出
    /// 「1280×720 与 1920×1080 各一轮、裁切遮挡 0」——不是靠肉眼看截图。
    /// </summary>
    public static class TabletLayout
    {
        public const float DesignWidth = 1440f;
        public const float DesignHeight = 900f;

        /// <summary>整个平板外框。</summary>
        public static readonly Rect Shell = new Rect(150f, 96f, 1140f, 708f);
        /// <summary>五个软件的方块区域（桌面页）。</summary>
        public static readonly Rect TileRow = new Rect(186f, 252f, 196f + 4f * 216f, 148f);
        /// <summary>软件页的内容卡。</summary>
        public static readonly Rect AppCard = new Rect(186f, 262f, 1090f, 470f);
        /// <summary>软件页右上角的「返回桌面」按钮。</summary>
        public static readonly Rect BackButton = new Rect(1044f, 206f, 232f, 44f);

        public static Rect Tile(int index) { return new Rect(186f + (index % 5) * 216f, 252f, 196f, 148f); }

        /// <summary>保持 1440×900 比例的最小缩放；窗口更宽或更高时由偏移居中。</summary>
        public static float Scale(float width, float height)
        {
            if (!IsFinite(width) || !IsFinite(height) || width <= 0f || height <= 0f) return 0f;
            return Mathf.Min(width / DesignWidth, height / DesignHeight);
        }

        public static float OffsetX(float width, float height)
        {
            float s = Scale(width, height);
            return s <= 0f ? 0f : (width - DesignWidth * s) * 0.5f;
        }

        public static float OffsetY(float width, float height)
        {
            float s = Scale(width, height);
            return s <= 0f ? 0f : (height - DesignHeight * s) * 0.5f;
        }

        /// <summary>设计空间矩形是否整个落进设计画布（任何一边出界就是被裁掉）。</summary>
        public static bool Inside(Rect rect)
        {
            return rect.xMin >= 0f && rect.yMin >= 0f
                && rect.xMax <= DesignWidth && rect.yMax <= DesignHeight
                && rect.width > 0f && rect.height > 0f;
        }

        /// <summary>实际像素空间里的可见矩形。用于判断缩放 + 居中之后还在不在屏幕内。</summary>
        public static Rect ToScreen(Rect rect, float width, float height)
        {
            float s = Scale(width, height);
            if (s <= 0f) return new Rect(0f, 0f, 0f, 0f);
            return new Rect(OffsetX(width, height) + rect.x * s, OffsetY(width, height) + rect.y * s, rect.width * s, rect.height * s);
        }

        /// <summary>矩形是否完整落在窗口像素范围内（留 0 容差，四边都不许露出去）。</summary>
        public static bool FitsOnScreen(Rect rect, float width, float height)
        {
            return ToScreen(rect, width, height).width > 0f
                && ToScreen(rect, width, height).xMin >= -0.001f
                && ToScreen(rect, width, height).yMin >= -0.001f
                && ToScreen(rect, width, height).xMax <= width + 0.001f
                && ToScreen(rect, width, height).yMax <= height + 0.001f;
        }

        static bool IsFinite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }

        /// <summary>
        /// S2：平板页<b>内部节点</b>的设计矩形与节点名。取值逐个抄自 S2 之前的 IMGUI 版
        /// （<c>KitchenHud.Tablet*</c>），所以 uGUI 版与旧界面对齐、不是重新设计。
        ///
        /// 放在这里的原因与 <see cref="TabletLayout"/> 本体相同（ADR §5.2）：prefab 由
        /// <c>S2UiBuilder</c> 按这张表生成，<c>LayoutAudit</c> 又按同一张表反查 prefab，
        /// 表与 prefab 只能有一处真源。builder 与运行时靠 <see cref="TabletUi"/> 里的节点名对上号，
        /// 名字改一处就编不过，不会静默错位。
        /// </summary>
        public static class TabletUi
        {
            // ── 层级路径（Tablet.prefab 内部）──────────────────────────────
            public const string Root = "Tablet";
            public const string Scrim = "Scrim";
            /// <summary>
            /// 居中的 1440×900 设计框。<c>CanvasScaler</c> 用 <c>Expand</c> 时画布可能比 1440×900
            /// 更宽或更高，把设计框钉在画布中心，才和旧 IMGUI 的 <c>OffsetX/OffsetY</c> 居中一致。
            /// </summary>
            public const string Frame = "Frame";
            public const string Shell = "Shell";
            public const string Title = "Title";
            public const string Hint = "Hint";
            public const string Back = "Back";
            public const string Desktop = "Desktop";
            public const string Page = "Page";
            public const string TilePrefix = "Tile";
            public const string TileName = "Name";
            public const string TileBadge = "Badge";

            public const string SettingsPage = "Settings";
            public const string ReviewsPage = "Reviews";
            public const string UnlocksPage = "Unlocks";
            public const string SupplyPage = "Supply";
            public const string RankingPage = "Ranking";

            public const string Card = "Card";
            public const string SectionTitle = "SectionTitle";
            public const string Caption = "Caption";
            public const string Footer = "Footer";
            public const string Label = "Label";
            public const string Background = "Bg";

            // ── 设置页 ────────────────────────────────────────────────────
            public const string LightButton = "LightButton";
            public const string BgmButton = "BgmButton";
            public const string VolumeCaption = "VolumeCaption";
            public const string VolumeBar = "VolumeBar";
            public const string VolumeFill = "VolumeFill";
            public const string VolumeText = "VolumeText";
            public const string Vol0 = "Vol0";
            public const string VolMinus = "VolMinus";
            public const string VolPlus = "VolPlus";
            public const string Vol100 = "Vol100";

            // ── 评价页（I-02 / I-07：完整文本 + ScrollRect）──────────────────
            public const string Summary = "Summary";
            public const string Scroll = "Scroll";
            public const string Viewport = "Viewport";
            public const string Content = "Content";
            public const string ReviewTemplate = "Template";
            public const string ReviewRow = "ReviewRow";
            public const string ReviewHead = "Head";
            public const string ReviewBody = "Body";

            // ── 上新页（I-05：已购 interactable=false）──────────────────────
            public const string RowPrefix = "Row";
            public const string RowName = "RowName";
            public const string RowStatus = "RowStatus";
            public const string RowAction = "RowAction";

            // ── 订货页（I-06：下单按钮真禁用）──────────────────────────────
            public const string RowPrice = "RowPrice";
            public const string RowStock = "RowStock";
            public const string RowMinus = "RowMinus";
            public const string RowQty = "RowQty";
            public const string RowPlus = "RowPlus";
            public const string Total = "Total";
            public const string Note = "Note";
            public const string Submit = "Submit";

            // ── 排行页 ────────────────────────────────────────────────────
            public const string Big = "Big";
            public const string Body = "Body";

            // ── 设计矩形（1440×900，左上原点、y 向下）──────────────────────
            public static readonly Rect FrameRect = new Rect(0f, 0f, DesignWidth, DesignHeight);
            public static readonly Rect ScrimRect = new Rect(0f, 0f, DesignWidth, DesignHeight);
            public static readonly Rect TitleRect = new Rect(186f, 118f, 600f, 40f);
            public static readonly Rect HintRect = new Rect(186f, 162f, 900f, 26f);

            public static readonly Rect SettingsTitle = new Rect(214f, 286f, 1034f, 34f);
            public static readonly Rect LightButtonRect = new Rect(214f, 342f, 320f, 52f);
            public static readonly Rect BgmButtonRect = new Rect(554f, 342f, 320f, 52f);
            public static readonly Rect VolumeCaptionRect = new Rect(214f, 414f, 1034f, 28f);
            public static readonly Rect VolumeBarRect = new Rect(214f, 452f, 760f, 26f);
            public static readonly Rect VolumeTextRect = new Rect(990f, 448f, 230f, 32f);
            public static readonly Rect Vol0Rect = new Rect(214f, 494f, 110f, 44f);
            public static readonly Rect VolMinusRect = new Rect(336f, 494f, 110f, 44f);
            public static readonly Rect VolPlusRect = new Rect(458f, 494f, 110f, 44f);
            public static readonly Rect Vol100Rect = new Rect(580f, 494f, 110f, 44f);
            public static readonly Rect SettingsFooterRect = new Rect(214f, 560f, 1034f, 150f);

            public static readonly Rect ReviewsSummaryRect = new Rect(214f, 330f, 1034f, 28f);
            public static readonly Rect ReviewsScrollRect = new Rect(214f, 372f, 1034f, 340f);

            public static readonly Rect UnlocksCaptionRect = new Rect(214f, 326f, 1034f, 28f);
            public static readonly Rect UnlocksFooterRect = new Rect(214f, 706f, 1034f, 26f);

            public static readonly Rect SupplyCaptionRect = new Rect(214f, 326f, 1034f, 26f);
            public static readonly Rect SupplyTotalRect = new Rect(214f, 668f, 700f, 28f);
            public static readonly Rect SupplyNoteRect = new Rect(214f, 700f, 1034f, 26f);
            public static readonly Rect SupplySubmitRect = new Rect(940f, 664f, 220f, 46f);

            public static readonly Rect RankingBigRect = new Rect(214f, 336f, 1034f, 60f);
            public static readonly Rect RankingBodyRect = new Rect(214f, 420f, 1034f, 220f);

            /// <summary>上新页第 <paramref name="index"/> 行（6 行：土豆 + 五项）。</summary>
            public static Rect UnlockRow(int index) { return new Rect(214f, 362f + index * 56f, 1034f, 50f); }
            /// <summary>订货页第 <paramref name="index"/> 行（7 行 SKU）。</summary>
            public static Rect SupplyRow(int index) { return new Rect(214f, 352f + index * 44f, 1034f, 42f); }

            /// <summary>
            /// 审计清单：prefab 里必须有对应节点、且屏幕矩形与表一致（容差 1px）。
            /// 路径以 <c>Frame</c> 为根：五个页面容器各占整个设计框，卡面 <c>Card</c> 才是
            /// <see cref="TabletLayout.AppCard"/>，这样页内控件可以直接用设计坐标摆放，不必逐个减去卡面原点。
            /// </summary>
            public static KeyValuePair<string, Rect>[] AuditItems()
            {
                var items = new List<KeyValuePair<string, Rect>>();
                string f = Frame + "/";
                items.Add(Pair(Frame, FrameRect));
                items.Add(Pair(f + Shell, TabletLayout.Shell));
                items.Add(Pair(f + Back, TabletLayout.BackButton));
                for (int i = 0; i < 5; i++)
                    items.Add(Pair(f + Desktop + "/" + TilePrefix + i, TabletLayout.Tile(i)));
                foreach (string page in Pages)
                    items.Add(Pair(f + page + "/" + Card, TabletLayout.AppCard));
                items.Add(Pair(f + SettingsPage + "/" + LightButton, LightButtonRect));
                items.Add(Pair(f + SettingsPage + "/" + BgmButton, BgmButtonRect));
                items.Add(Pair(f + SettingsPage + "/" + VolumeBar, VolumeBarRect));
                items.Add(Pair(f + SettingsPage + "/" + Vol0, Vol0Rect));
                items.Add(Pair(f + SettingsPage + "/" + Vol100, Vol100Rect));
                items.Add(Pair(f + ReviewsPage + "/" + Scroll, ReviewsScrollRect));
                items.Add(Pair(f + UnlocksPage + "/" + RowPrefix + "0", UnlockRow(0)));
                items.Add(Pair(f + UnlocksPage + "/" + RowPrefix + "5", UnlockRow(5)));
                items.Add(Pair(f + SupplyPage + "/" + RowPrefix + "0", SupplyRow(0)));
                items.Add(Pair(f + SupplyPage + "/" + RowPrefix + "6", SupplyRow(6)));
                items.Add(Pair(f + SupplyPage + "/" + Submit, SupplySubmitRect));
                items.Add(Pair(f + RankingPage + "/" + Big, RankingBigRect));
                return items.ToArray();
            }

            /// <summary>五个软件页的容器名，顺序与 <see cref="TabletState.Apps"/> 一致。</summary>
            public static readonly string[] Pages = { SettingsPage, ReviewsPage, UnlocksPage, SupplyPage, RankingPage };

            /// <summary>软件页容器名。</summary>
            public static string PageOf(TabletApp app)
            {
                switch (app)
                {
                    case TabletApp.Settings: return SettingsPage;
                    case TabletApp.Reviews: return ReviewsPage;
                    case TabletApp.Unlocks: return UnlocksPage;
                    case TabletApp.Supply: return SupplyPage;
                    case TabletApp.Ranking: return RankingPage;
                    default: return "";
                }
            }

            static KeyValuePair<string, Rect> Pair(string name, Rect rect) { return new KeyValuePair<string, Rect>(name, rect); }
        }
    }
}
