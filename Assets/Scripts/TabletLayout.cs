using System;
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
    }
}
