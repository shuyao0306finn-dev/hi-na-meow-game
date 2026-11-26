using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001 · S4：开场页与暂停菜单的设计矩形、节点名和审计清单唯一真源。
    ///
    /// 坐标沿用旧 <c>KitchenHud.Intro/Menu</c>：1440×900、左上原点、y 向下。
    /// Intro.prefab 与 Pause.prefab 共用 <see cref="ShiftMenuView"/>，由 prefab 上的
    /// serialized bool 区分模式；两张设计框都居中，Scrim 则铺满实际画布。
    /// </summary>
    public static class ShiftMenuLayout
    {
        public const float DesignWidth = 1440f;
        public const float DesignHeight = 900f;

        public const string IntroRoot = "Intro";
        public const string PauseRoot = "Pause";
        public const string Scrim = "Scrim";
        public const string Frame = "Frame";
        public const string Label = "Label";
        public const string Card = "Card";
        public const string CardShadow = Card + "Shadow";

        // Intro / Open 页。
        public const string Open = "Open";
        public const string IntroGuestCount = "GuestCount";
        public const string IntroTitle = "Title";
        public const string IntroRequest = "Request";
        public const string IntroControls = "Controls";
        public const string IntroRecipe = "Recipe";
        public const string IntroStartButton = "StartButton";
        public const string IntroQuitButton = "QuitButton";

        // Pause / Menu 与 Confirm 两套互斥子块。
        public const string Menu = "Menu";
        public const string Confirm = "Confirm";
        public const string MenuTitle = "Title";
        public const string MenuBody = "Body";
        public const string MenuResumeButton = "ResumeButton";
        public const string MenuRestartButton = "RestartButton";
        public const string MenuQuitButton = "QuitButton";
        public const string ConfirmTitle = "Title";
        public const string ConfirmBody = "Body";
        public const string ConfirmConfirmButton = "ConfirmButton";
        public const string ConfirmCancelButton = "CancelButton";

        public static readonly Rect FrameRect = new Rect(0f, 0f, DesignWidth, DesignHeight);
        public static readonly Rect ScrimRect = FrameRect;

        public static readonly Rect IntroCardRect = new Rect(390f, 236f, 660f, 456f);
        public static readonly Rect IntroGuestCountRect = new Rect(430f, 268f, 580f, 28f);
        public static readonly Rect IntroTitleRect = new Rect(430f, 307f, 580f, 55f);
        public static readonly Rect IntroRequestRect = new Rect(430f, 378f, 580f, 86f);
        public static readonly Rect IntroControlsRect = new Rect(430f, 478f, 580f, 70f);
        public static readonly Rect IntroRecipeRect = new Rect(430f, 552f, 580f, 48f);
        public static readonly Rect IntroStartButtonRect = new Rect(430f, 615f, 350f, 47f);
        public static readonly Rect IntroQuitButtonRect = new Rect(800f, 615f, 210f, 47f);

        public static readonly Rect PauseCardRect = new Rect(480f, 244f, 480f, 407f);
        public static readonly Rect MenuTitleRect = new Rect(520f, 280f, 400f, 45f);
        public static readonly Rect MenuBodyRect = new Rect(520f, 342f, 400f, 54f);
        public static readonly Rect MenuResumeButtonRect = new Rect(520f, 421f, 400f, 47f);
        public static readonly Rect MenuRestartButtonRect = new Rect(520f, 485f, 400f, 47f);
        public static readonly Rect MenuQuitButtonRect = new Rect(520f, 549f, 400f, 47f);

        public static readonly Rect ConfirmTitleRect = new Rect(520f, 280f, 400f, 45f);
        public static readonly Rect ConfirmBodyRect = new Rect(520f, 350f, 400f, 85f);
        public static readonly Rect ConfirmConfirmButtonRect = new Rect(520f, 457f, 400f, 47f);
        public static readonly Rect ConfirmCancelButtonRect = new Rect(520f, 527f, 400f, 47f);

        /// <summary>
        /// 一项 prefab 布局审计记录。<see cref="path"/> 相对当前 ShiftMenuView 根节点解析；
        /// <see cref="canvasSpace"/> 为 true 表示节点故意跟随实际画布尺寸。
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

        /// <summary>根据 serialized introPage 模式返回对应 prefab 的逐项设计基准。</summary>
        public static IEnumerable<AuditItem> AuditItems(bool introPage)
        {
            yield return new AuditItem(Scrim, ScrimRect, true);
            yield return new AuditItem(Frame, FrameRect);

            if (introPage)
            {
                yield return new AuditItem(Path(Frame, Open), FrameRect);
                yield return new AuditItem(Path(Frame, Open, CardShadow), Shadow(IntroCardRect));
                yield return new AuditItem(Path(Frame, Open, Card), IntroCardRect);
                yield return new AuditItem(Path(Frame, Open, IntroGuestCount), IntroGuestCountRect);
                yield return new AuditItem(Path(Frame, Open, IntroTitle), IntroTitleRect);
                yield return new AuditItem(Path(Frame, Open, IntroRequest), IntroRequestRect);
                yield return new AuditItem(Path(Frame, Open, IntroControls), IntroControlsRect);
                yield return new AuditItem(Path(Frame, Open, IntroRecipe), IntroRecipeRect);
                yield return new AuditItem(Path(Frame, Open, IntroStartButton), IntroStartButtonRect);
                yield return new AuditItem(Path(Frame, Open, IntroStartButton, Label), IntroStartButtonRect);
                yield return new AuditItem(Path(Frame, Open, IntroQuitButton), IntroQuitButtonRect);
                yield return new AuditItem(Path(Frame, Open, IntroQuitButton, Label), IntroQuitButtonRect);
                yield break;
            }

            yield return new AuditItem(Path(Frame, CardShadow), Shadow(PauseCardRect));
            yield return new AuditItem(Path(Frame, Card), PauseCardRect);
            yield return new AuditItem(Path(Frame, Menu), FrameRect);
            yield return new AuditItem(Path(Frame, Menu, MenuTitle), MenuTitleRect);
            yield return new AuditItem(Path(Frame, Menu, MenuBody), MenuBodyRect);
            yield return new AuditItem(Path(Frame, Menu, MenuResumeButton), MenuResumeButtonRect);
            yield return new AuditItem(Path(Frame, Menu, MenuResumeButton, Label), MenuResumeButtonRect);
            yield return new AuditItem(Path(Frame, Menu, MenuRestartButton), MenuRestartButtonRect);
            yield return new AuditItem(Path(Frame, Menu, MenuRestartButton, Label), MenuRestartButtonRect);
            yield return new AuditItem(Path(Frame, Menu, MenuQuitButton), MenuQuitButtonRect);
            yield return new AuditItem(Path(Frame, Menu, MenuQuitButton, Label), MenuQuitButtonRect);

            yield return new AuditItem(Path(Frame, Confirm), FrameRect);
            yield return new AuditItem(Path(Frame, Confirm, ConfirmTitle), ConfirmTitleRect);
            yield return new AuditItem(Path(Frame, Confirm, ConfirmBody), ConfirmBodyRect);
            yield return new AuditItem(Path(Frame, Confirm, ConfirmConfirmButton), ConfirmConfirmButtonRect);
            yield return new AuditItem(Path(Frame, Confirm, ConfirmConfirmButton, Label), ConfirmConfirmButtonRect);
            yield return new AuditItem(Path(Frame, Confirm, ConfirmCancelButton), ConfirmCancelButtonRect);
            yield return new AuditItem(Path(Frame, Confirm, ConfirmCancelButton, Label), ConfirmCancelButtonRect);
        }

        public static string Path(params string[] parts)
        {
            return parts == null ? string.Empty : string.Join("/", parts);
        }

        static Rect Shadow(Rect card)
        {
            return new Rect(card.x + 3f, card.y + 4f, card.width, card.height);
        }
    }
}
