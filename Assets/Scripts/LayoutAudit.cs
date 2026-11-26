using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001 §5.2 / <c>I-01</c> / <c>I-17</c> / <c>I-48</c>：prefab 与 <see cref="TabletUi"/> 基准表的对账器。
    ///
    /// 为什么需要它：`V10` 的那 10 条布局算术判的是 <see cref="TabletLayout"/> 里的常量，
    /// 而迁移后真正画出来的是 prefab 上的 `RectTransform`。若两者漂移，`V10` 会变成
    /// 「测死代码的假绿」。所以每个节点都要**实测一遍 prefab**，与表逐项比对，容差 1 px。
    ///
    /// 单位换算（<c>I-48</c>）：<b>不假设</b>参考分辨率等于 1440×900，而是从 prefab 上的
    /// <c>CanvasScaler.referenceResolution</c> 读出来再反算 —— 该字段默认值是 (800,600)，
    /// 忘了设就会让所有比对假失败。设计坐标也因此一律由参考分辨率推出，不写死。
    ///
    /// 编辑器与运行时都能调（本文件不放 `Assets/Editor`）。
    /// </summary>
    public static class LayoutAudit
    {
        public sealed class Row
        {
            public string path;
            public string expect;
            public string actual;
            public bool ok;
        }

        /// <summary>
        /// 逐项对账。返回的列表顺序与 <see cref="TabletUi.AuditItems"/> 一致；
        /// <paramref name="missing"/> 收集 prefab 上找不到的节点（这类项无法比对，直接记失败）。
        /// </summary>
        public static List<Row> Run(RectTransform frame, CanvasScaler scaler, out List<string> missing)
        {
            var rows = new List<Row>();
            missing = new List<string>();

            if (frame == null)
            {
                rows.Add(new Row { path = "(Frame)", expect = "存在", actual = "缺失", ok = false });
                return rows;
            }
            if (scaler == null)
            {
                rows.Add(new Row { path = "(CanvasScaler)", expect = "存在", actual = "缺失", ok = false });
                return rows;
            }

            // I-48：设计尺寸从 prefab 的 referenceResolution 来，不写死 1440×900。
            Vector2 reference = scaler.referenceResolution;
            if (reference.x <= 0f || reference.y <= 0f)
            {
                rows.Add(new Row
                {
                    path = "(CanvasScaler.referenceResolution)",
                    expect = "正数（1440×900）",
                    actual = Fmt(reference.x) + "×" + Fmt(reference.y),
                    ok = false,
                });
                return rows;
            }

            foreach (KeyValuePair<string, Rect> item in TabletLayout.TabletUi.AuditItems())
            {
                // 清单里的路径以 Frame 为根（便于在 prefab 层级里读），而这里的 frame 就是 Frame 本身，
                // 所以要把前缀去掉再用 —— 否则 frame.Find("Frame/Shell") 会去找名为 Frame 的子节点。
                string key = item.Key;
                string prefix = TabletLayout.TabletUi.Frame + "/";
                if (key.StartsWith(prefix, StringComparison.Ordinal)) key = key.Substring(prefix.Length);

                Transform node = string.IsNullOrEmpty(key) || key == TabletLayout.TabletUi.Frame
                    ? frame
                    : frame.Find(key);
                if (node == null)
                {
                    missing.Add(item.Key);
                    rows.Add(new Row { path = item.Key, expect = Fmt(item.Value), actual = "节点缺失", ok = false });
                    continue;
                }

                RectTransform rt = node as RectTransform;
                if (rt == null)
                {
                    rows.Add(new Row { path = item.Key, expect = Fmt(item.Value), actual = "不是 RectTransform", ok = false });
                    continue;
                }

                Rect actual;
                if (!TryDesignRect(frame, rt, reference, out actual))
                {
                    rows.Add(new Row { path = item.Key, expect = Fmt(item.Value), actual = "坐标系不可读", ok = false });
                    continue;
                }

                bool ok = Mathf.Abs(actual.x - item.Value.x) <= 1f
                          && Mathf.Abs(actual.y - item.Value.y) <= 1f
                          && Mathf.Abs(actual.width - item.Value.width) <= 1f
                          && Mathf.Abs(actual.height - item.Value.height) <= 1f;
                rows.Add(new Row { path = item.Key, expect = Fmt(item.Value), actual = Fmt(actual), ok = ok });
            }
            return rows;
        }

        /// <summary>
        /// 把节点在画布空间里的实际矩形换回「设计坐标（左上原点、y 向下）」。
        /// 反算链：Frame 的世界角点 → 画布单位 → 除以 (Frame 参考尺寸 / 参考分辨率) → 设计坐标。
        /// </summary>
        static bool TryDesignRect(RectTransform frame, RectTransform node, Vector2 reference, out Rect design)
        {
            design = new Rect();
            float frameW = frame.rect.width;
            float frameH = frame.rect.height;
            if (frameW <= 0f || frameH <= 0f) return false;

            // Frame 在设计空间里就是参考分辨率那么大；画布单位与设计单位之间只有一个比例。
            float unitX = frameW / Mathf.Max(1f, reference.x);
            float unitY = frameH / Mathf.Max(1f, reference.y);
            if (unitX <= 0f || unitY <= 0f) return false;

            Vector3 center = frame.InverseTransformPoint(node.TransformPoint(node.rect.center));
            Vector2 size = node.rect.size;

            // Frame 的 pivot 在中心：local (0,0) == 设计 (reference.x/2, reference.y/2)。
            float cx = center.x / unitX + reference.x * 0.5f;
            float cy = reference.y * 0.5f - center.y / unitY;
            design = new Rect(cx - size.x * 0.5f / unitX, cy - size.y * 0.5f / unitY,
                              size.x / unitX, size.y / unitY);
            return true;
        }

        /// <summary>
        /// 额外一条：prefab 的缩放必须与 `CanvasScaler` + `referenceResolution` 的预测一致（<c>I-48</c>）。
        /// 返回空串表示通过，否则是失败原因。
        /// </summary>
        public static string CheckScale(CanvasScaler scaler, Canvas canvas, RectTransform frame)
        {
            if (scaler == null || canvas == null) return "Canvas/CanvasScaler 缺失";
            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                return "uiScaleMode=" + scaler.uiScaleMode;
            if (scaler.screenMatchMode != CanvasScaler.ScreenMatchMode.Expand)
                return "screenMatchMode=" + scaler.screenMatchMode;

            Vector2 reference = scaler.referenceResolution;
            float expectedScale = Mathf.Min(Screen.width / reference.x, Screen.height / reference.y);
            if (Mathf.Abs(canvas.scaleFactor - expectedScale) > 0.01f)
                return "scaleFactor=" + Fmt(canvas.scaleFactor) + " 预期 " + Fmt(expectedScale);

            if (frame != null)
            {
                Rect screenRect = WorldScreenRect(frame);
                float expectedW = reference.x * expectedScale;
                float expectedH = reference.y * expectedScale;
                if (Mathf.Abs(screenRect.width - expectedW) > 1.5f || Mathf.Abs(screenRect.height - expectedH) > 1.5f)
                    return "Frame 屏幕尺寸 " + Fmt(screenRect.width) + "×" + Fmt(screenRect.height);
                // Expand 会把设计框居中：左右 / 上下留白必须各分一半。
                float slackX = (Screen.width - expectedW) * 0.5f;
                float slackY = (Screen.height - expectedH) * 0.5f;
                if (Mathf.Abs(screenRect.xMin - slackX) > 1.5f || Mathf.Abs(screenRect.yMin - slackY) > 1.5f)
                    return "Frame 偏移 " + Fmt(screenRect.xMin) + "," + Fmt(screenRect.yMin);
            }
            return "";
        }

        /// <summary>RectTransform 在屏幕像素空间的矩形（Overlay 画布：世界坐标即屏幕坐标）。</summary>
        public static Rect WorldScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float xMin = Mathf.Min(Mathf.Min(corners[0].x, corners[1].x), Mathf.Min(corners[2].x, corners[3].x));
            float xMax = Mathf.Max(Mathf.Max(corners[0].x, corners[1].x), Mathf.Max(corners[2].x, corners[3].x));
            float yMin = Mathf.Min(Mathf.Min(corners[0].y, corners[1].y), Mathf.Min(corners[2].y, corners[3].y));
            float yMax = Mathf.Max(Mathf.Max(corners[0].y, corners[1].y), Mathf.Max(corners[2].y, corners[3].y));
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        public static string Report(List<Row> rows, List<string> missing)
        {
            int fail = 0;
            foreach (Row r in rows) if (!r.ok) fail++;
            var sb = new StringBuilder();
            sb.AppendLine("LayoutAudit: pass=" + (rows.Count - fail) + " fail=" + fail + " total=" + rows.Count
                          + (missing != null && missing.Count > 0 ? " missing=" + missing.Count : ""));
            foreach (Row r in rows)
                sb.AppendLine((r.ok ? "PASS " : "FAIL ") + r.path + " | 期望 " + r.expect + " | 实测 " + r.actual);
            return sb.ToString();
        }

        static string Fmt(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Fmt(Rect r)
        {
            return Fmt(r.x) + "," + Fmt(r.y) + "," + Fmt(r.width) + "×" + Fmt(r.height);
        }
    }
}
