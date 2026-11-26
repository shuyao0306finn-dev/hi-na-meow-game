using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001 · S3：常驻 HUD 与失焦遮罩的设计矩形、节点名和审计清单唯一真源。
    ///
    /// 坐标空间沿用旧 <c>KitchenHud.OnGUI</c>：1440×900、左上角原点、y 向下。
    /// <c>FocusOverlay.prefab</c> 与 <c>Hud.prefab</c> 按这张表维护，<c>HudView</c> 按节点名取值，
    /// 验收程序再按 <see cref="AuditItems"/> 反查实际世界矩形，避免 prefab 与设计表漂移。
    /// </summary>
    public static class HudLayout
    {
        public const float DesignWidth = 1440f;
        public const float DesignHeight = 900f;

        // ── Hud.prefab 根层级 ──────────────────────────────────────────────
        public const string Root = "Hud";
        public const string Frame = "Frame";
        public const string FocusOverlay = "FocusOverlay";

        // ── 1. 标题卡 ────────────────────────────────────────────────────
        public const string TitleCard = "TitleCard";
        public const string TitleText = "TitleText";
        public const string TitleMeta = "TitleMeta";

        // ── 2. 订单卡 ────────────────────────────────────────────────────
        public const string OrderCard = "OrderCard";
        public const string OrderCustomer = "OrderCustomer";
        public const string OrderRequest = "OrderRequest";
        public const string OrderPrice = "OrderPrice";

        // ── 3. 可做卡 ────────────────────────────────────────────────────
        public const string NextCard = "NextCard";
        public const string NextCaption = "NextCaption";
        public const string NextBody = "NextBody";

        // ── 4. 饼锅卡 ────────────────────────────────────────────────────
        public const string PanCard = "PanCard";
        public const string PanTitle = "PanTitle";
        public const string PanTrack = "PanTrack";
        public const string PanFill = "PanFill";
        public const string PanHint = "PanHint";

        // ── 5. 未读红点 ──────────────────────────────────────────────────
        public const string UnreadDot = "UnreadDot";
        public const string UnreadLabel = "UnreadLabel";

        // ── 6. 交互提示卡 ────────────────────────────────────────────────
        public const string Crosshair = "Crosshair";
        public const string InteractionCard = "InteractionCard";
        public const string InteractionTarget = "InteractionTarget";
        public const string InteractionHint = "InteractionHint";
        public const string WorkTrack = "WorkTrack";
        public const string WorkFill = "WorkFill";

        // ── 7. 手持卡 ────────────────────────────────────────────────────
        public const string HeldCard = "HeldCard";
        public const string HeldCaption = "HeldCaption";
        public const string HeldName = "HeldName";

        // ── 8. 底部条 ────────────────────────────────────────────────────
        public const string Controls = "Controls";
        public const string Message = "Message";

        // ── 失焦遮罩页 ───────────────────────────────────────────────────
        public const string FocusScrim = "Scrim";
        public const string FocusCard = "FocusCard";
        public const string FocusTitle = "FocusTitle";
        public const string FocusBody = "FocusBody";

        public const string ShadowSuffix = "Shadow";

        public static readonly Rect FrameRect = new Rect(0f, 0f, DesignWidth, DesignHeight);

        // 8 块：卡框逐像素照搬旧 OnGUI。
        public static readonly Rect TitleCardRect = new Rect(28f, 24f, 470f, 87f);
        public static readonly Rect TitleTextRect = new Rect(46f, 36f, 435f, 35f);
        public static readonly Rect TitleMetaRect = new Rect(47f, 75f, 430f, 25f);

        public static readonly Rect OrderCardRect = new Rect(1100f, 24f, 312f, 132f);
        public static readonly Rect OrderCustomerRect = new Rect(1120f, 39f, 270f, 29f);
        public static readonly Rect OrderRequestRect = new Rect(1120f, 76f, 270f, 30f);
        public static readonly Rect OrderPriceRect = new Rect(1120f, 113f, 270f, 24f);

        public static readonly Rect NextCardRect = new Rect(28f, 126f, 470f, 102f);
        public static readonly Rect NextCaptionRect = new Rect(46f, 137f, 430f, 24f);
        public static readonly Rect NextBodyRect = new Rect(46f, 165f, 430f, 57f);

        public static readonly Rect PanCardRect = new Rect(1100f, 172f, 312f, 102f);
        public static readonly Rect PanTitleRect = new Rect(1120f, 185f, 272f, 30f);
        public static readonly Rect PanTrackRect = new Rect(1120f, 231f, 270f, 8f);
        public static readonly Rect PanHintRect = new Rect(1120f, 247f, 270f, 24f);

        public static readonly Rect UnreadDotRect = new Rect(1223f, 292f, 12f, 12f);
        public static readonly Rect UnreadLabelRect = new Rect(1242f, 284f, 170f, 30f);

        public static readonly Rect CrosshairRect = new Rect(716f, 446f, 8f, 8f);
        public static readonly Rect InteractionCardRect = new Rect(370f, 716f, 700f, 115f);
        public static readonly Rect InteractionTargetRect = new Rect(392f, 728f, 656f, 30f);
        public static readonly Rect InteractionHintRect = new Rect(392f, 768f, 656f, 30f);
        public static readonly Rect WorkTrackRect = new Rect(392f, 813f, 656f, 6f);

        public static readonly Rect HeldCardRect = new Rect(28f, 728f, 316f, 103f);
        public static readonly Rect HeldCaptionRect = new Rect(46f, 741f, 280f, 23f);
        public static readonly Rect HeldNameRect = new Rect(46f, 772f, 280f, 49f);

        public static readonly Rect ControlsRect = new Rect(30f, 844f, 1380f, 30f);
        public static readonly Rect MessageRect = new Rect(390f, 665f, 690f, 45f);

        // 失焦页：Scrim 与根都铺满画布；卡面和文字保持旧设计坐标。
        public static readonly Rect FocusScrimRect = FrameRect;
        public static readonly Rect FocusCardRect = new Rect(440f, 330f, 560f, 170f);
        public static readonly Rect FocusTitleRect = new Rect(480f, 360f, 480f, 44f);
        public static readonly Rect FocusBodyRect = new Rect(480f, 419f, 480f, 40f);

        /// <summary>
        /// 一项 prefab 布局审计记录。<see cref="path"/> 都相对 Hud.prefab 根节点解析。
        /// <see cref="canvasSpace"/> 为 true 时表示该节点故意铺满实际画布：Expand 模式下
        /// 实际画布可能大于 1440×900，验收应比锚点/世界矩形，而不能硬套设计框。
        /// </summary>
        public readonly struct AuditItem
        {
            public readonly string path;
            public readonly Rect rect;
            public readonly bool canvasSpace;

            public AuditItem(string path, Rect rect, bool canvasSpace = false)
            {
                this.path = path;
                this.rect = rect;
                this.canvasSpace = canvasSpace;
            }
        }

        /// <summary>
        /// Hud.prefab 的逐项布局基准。路径从 Hud 根开始，因此同时容纳 Frame 内的 8 块
        /// 与作为额外兄弟的 FocusOverlay；调用方不要先剥掉 Frame 前缀再查。
        /// </summary>
        public static IEnumerable<AuditItem> AuditItems()
        {
            yield return new AuditItem(Frame, FrameRect);

            yield return new AuditItem(Path(Frame, TitleCard), TitleCardRect);
            yield return new AuditItem(Path(Frame, TitleText), TitleTextRect);
            yield return new AuditItem(Path(Frame, TitleMeta), TitleMetaRect);

            yield return new AuditItem(Path(Frame, OrderCard), OrderCardRect);
            yield return new AuditItem(Path(Frame, OrderCustomer), OrderCustomerRect);
            yield return new AuditItem(Path(Frame, OrderRequest), OrderRequestRect);
            yield return new AuditItem(Path(Frame, OrderPrice), OrderPriceRect);

            yield return new AuditItem(Path(Frame, NextCard), NextCardRect);
            yield return new AuditItem(Path(Frame, NextCaption), NextCaptionRect);
            yield return new AuditItem(Path(Frame, NextBody), NextBodyRect);

            yield return new AuditItem(Path(Frame, PanCard), PanCardRect);
            yield return new AuditItem(Path(Frame, PanTitle), PanTitleRect);
            yield return new AuditItem(Path(Frame, PanTrack), PanTrackRect);
            yield return new AuditItem(Path(Frame, PanFill), PanTrackRect);
            yield return new AuditItem(Path(Frame, PanHint), PanHintRect);

            yield return new AuditItem(Path(Frame, UnreadDot), UnreadDotRect);
            yield return new AuditItem(Path(Frame, UnreadLabel), UnreadLabelRect);

            yield return new AuditItem(Path(Frame, Crosshair), CrosshairRect);
            yield return new AuditItem(Path(Frame, InteractionCard), InteractionCardRect);
            yield return new AuditItem(Path(Frame, InteractionTarget), InteractionTargetRect);
            yield return new AuditItem(Path(Frame, InteractionHint), InteractionHintRect);
            yield return new AuditItem(Path(Frame, WorkTrack), WorkTrackRect);
            yield return new AuditItem(Path(Frame, WorkFill), WorkTrackRect);

            yield return new AuditItem(Path(Frame, HeldCard), HeldCardRect);
            yield return new AuditItem(Path(Frame, HeldCaption), HeldCaptionRect);
            yield return new AuditItem(Path(Frame, HeldName), HeldNameRect);

            yield return new AuditItem(Path(Frame, Controls), ControlsRect);
            yield return new AuditItem(Path(Frame, Message), MessageRect);

            // FocusOverlay 是 Hud 根的最后一个子树；Scrim 与根按实际画布 stretch。
            yield return new AuditItem(FocusOverlay, FocusScrimRect, true);
            yield return new AuditItem(Path(FocusOverlay, FocusScrim), FocusScrimRect, true);
            yield return new AuditItem(Path(FocusOverlay, FocusCard), FocusCardRect);
            yield return new AuditItem(Path(FocusOverlay, FocusTitle), FocusTitleRect);
            yield return new AuditItem(Path(FocusOverlay, FocusBody), FocusBodyRect);
        }

        public static string Path(string parent, string child)
        {
            return string.IsNullOrEmpty(parent) ? child : parent + "/" + child;
        }
    }
}
