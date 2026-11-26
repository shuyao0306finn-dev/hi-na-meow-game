using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    /// <summary>教程叠层的一条只读卡面信息；不持有模型，也不写已播集合。</summary>
    public sealed class TutorialCardInfo
    {
        public readonly string id;
        public readonly string title;
        public readonly string hint;
        public readonly string target;

        public TutorialCardInfo(string id, string title, string hint, string target)
        {
            this.id = id ?? string.Empty;
            this.title = title ?? string.Empty;
            this.hint = hint ?? string.Empty;
            this.target = target ?? string.Empty;
        }
    }

    /// <summary>
    /// T3/T4：ID 到顶部任务标题、补充提示和单目标的只读映射。
    /// 文本 ID 只来自 C2 冻结集合与 T3 的 TXT-SUP-01..06；这里不新增或改号。
    /// </summary>
    public static class TutorialPresentationCatalog
    {
        static readonly Dictionary<string, TutorialCardInfo> Cards = Build();

        public static TutorialCardInfo Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            TutorialCardInfo card;
            return Cards.TryGetValue(id, out card) ? card : null;
        }

        public static IReadOnlyCollection<string> Ids { get { return Cards.Keys; } }

        static Dictionary<string, TutorialCardInfo> Build()
        {
            var map = new Dictionary<string, TutorialCardInfo>(StringComparer.Ordinal);
            Add(map, "TUT-01", "拿起面糊盆吧！", "对准盆，短按 F", "空面糊盆");
            Add(map, "TUT-02", "给面粉接点水！", "按住 F 2 秒，松手保留进度", "水槽接水交互区");
            Add(map, "TUT-03", "请把面糊倒入锅中吧！", "对准空饼锅，短按 F 倒糊", "空饼锅倒糊交互区");
            Add(map, "TUT-04", "准备土豆丝", "取土豆 → 菜板切丝 → 炒锅炒熟", "菜板 / 炒锅");
            Add(map, "TUT-05", "饼熟啦，快拿出来！", "先空出双爪，再对准锅短按 F", "熟饼所在饼锅");
            Add(map, "TUT-07A", "先给双爪腾个空", "把手中物件放到台面", "可用台面放置点");
            Add(map, "TUT-05B", "把饼装进白色圆盘子", "一盘一饼，装盘后再加料", "白色圆盘装盘点");
            Add(map, "TUT-06", "给饼加上土豆丝", "端熟丝小碗，对盘内饼短按 F", "盘内展开饼");
            Add(map, "TUT-07", "把这一盘交给客人吧！", "端成品圆盘，对出餐口短按 F", "出餐口交付点");
            Add(map, "TUT-08", "收起金色小鱼干吧！", "靠近出餐口桌上的钱，短按 F", "未收取的桌面小鱼干");
            Add(map, "TUT-09", "打开「店铺评价」看看", "平板红点提示有新消息", "平板 → 店铺评价");

            Add(map, "TUT-00A", "在厨房走两步吧！", "按 W、A、S、D 移动，再转动鼠标", "厨房");
            Add(map, "TUT-00B", "开工前先练一手", "调面糊、烙饼、装盘加料再对折", "练习工位");
            Add(map, "TUT-00C", "把练习饼放到回收点", "对准回收点短按 F", "回收点");
            Add(map, "TUT-00D", "准备好就开门营业吧！", "对准店门，短按 F", "店门内侧开门交互区");
            Add(map, "TUT-COLD-01", "去冷冻柜拿一颗草莓", "空手取用；库存不足可订货", "仓库冷冻柜草莓卡");
            Add(map, "TUT-COLD-02", "把草莓送进神奇的冰箱", "短按 F 放入，再按住 F 2 秒", "厨房神奇冰箱");

            Add(map, "TXT-SUP-01", "打开平板的「上新」", "跟大锤学五种新配菜", "平板 → 上新图标");
            Add(map, "TXT-SUP-02", "打开平板的「上新」", "点「上新」进入免费教学", "平板 → 上新图标");
            Add(map, "TXT-SUP-03", "把五项配方都学会", "点每一项的免费学习", "上新页五项学习按钮");
            Add(map, "TXT-SUP-04", "选好原料，再确认下单", "在订货页加包数并确认下单", "平板 → 订货页");
            Add(map, "TXT-SUP-05", "去补货处收货吧！", "关平板后对箱子短按 F", "补货窗本次货箱");
            Add(map, "TXT-SUP-06", "收下到货的食材", "对准箱子，短按 F", "补货窗本次货箱");
            return map;
        }

        static void Add(Dictionary<string, TutorialCardInfo> map, string id, string title, string hint, string target)
        {
            map[id] = new TutorialCardInfo(id, title, hint, target);
        }
    }

    /// <summary>T4：营业中教程输入矩阵的纯判据；F/E 不被叠层消费。</summary>
    public static class TutorialInputRules
    {
        public static bool SpaceAdvancesBusinessBubble(bool paused)
        {
            return !paused;
        }

        public static bool SceneActionAllowedInBusiness(bool paused)
        {
            return !paused;
        }
    }

    /// <summary>
    /// T4：业务提示的「／」气泡状态。空格只推进气泡；ID 或文本变化时从第一句重新开始。
    /// 该类只存显示事实，不读模型、不写已播集合。
    /// </summary>
    public sealed class TutorialBubbleState
    {
        string sourceId = string.Empty;
        string sourceText = string.Empty;
        string[] bubbles = Array.Empty<string>();
        int index;

        public string SourceId { get { return sourceId; } }
        public int Count { get { return bubbles.Length; } }
        public int Index { get { return index; } }
        public string CurrentText
        {
            get
            {
                if (bubbles.Length == 0) return string.Empty;
                return bubbles[Math.Min(index, bubbles.Length - 1)];
            }
        }
        public string FullText { get { return sourceText; } }

        public void Set(string id, string text)
        {
            string nextId = id ?? string.Empty;
            string nextText = text ?? string.Empty;
            if (string.Equals(nextId, sourceId, StringComparison.Ordinal)
                && string.Equals(nextText, sourceText, StringComparison.Ordinal))
                return;

            sourceId = nextId;
            sourceText = nextText;
            bubbles = FirstDayDirector.SplitBubbles(nextText);
            index = 0;
        }

        public bool Advance()
        {
            if (index + 1 >= bubbles.Length) return false;
            index++;
            return true;
        }

        public void Clear()
        {
            sourceId = string.Empty;
            sourceText = string.Empty;
            bubbles = Array.Empty<string>();
            index = 0;
        }
    }
}