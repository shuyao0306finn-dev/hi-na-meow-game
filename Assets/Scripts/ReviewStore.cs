using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MeowKitchen
{
    public enum ReviewSourceChannel { DineIn, Takeaway }
    /// <summary>
    /// M2-B2：店铺档案。店名与封面由同一份数据驱动；命名输入流程归 M3，本期只给默认值并允许注入。
    /// </summary>
    [Serializable]
    public class ShopProfile
    {
        public const string DefaultName = "我的蛋烘糕店";
        public const string DefaultCoverKey = "shop.cover";

        public const string DefaultOwnerName = "新老板";
        public string shopName = DefaultName;
        public string coverKey = DefaultCoverKey;
        /// <summary>M4-T1：老板名与店名同属店铺档案，文本占位符从这里取同一份真源。</summary>
        public string ownerName = DefaultOwnerName;

        public ShopProfile() { }

        public ShopProfile(string name, string cover)
        {
            shopName = string.IsNullOrEmpty(name) ? DefaultName : name;
            coverKey = string.IsNullOrEmpty(cover) ? DefaultCoverKey : cover;
        }
    }

    /// <summary>
    /// M2-B2：一条顾客评价的不可变快照。字段按主文档冻结点②冻结：
    /// reviewId / orderId / customerId / customerName / stars / comment / photoKey /
    /// wrong / burnt / late / waitingSeconds / deliveredSequence / copiedCakeIngredients[]。
    /// 回复文字与回执另行保存；不记录阅读状态。
    /// 食品安全事实在「清盘之前」深拷贝进来，交付后盘里的饼被清空、被丢弃或换下一单都不影响这条记录。
    /// </summary>
    public sealed class ReviewEntry
    {
        /// <summary>本回合ID + orderId；同一有效交付幂等，重开换回合即换 ID。</summary>
        public readonly string reviewId;
        public readonly string orderId;
        /// <summary>与冻结点⑤角色 ID 同口径：Customer01 / Customer02 / Customer03。</summary>
        public readonly string customerId;
        public readonly string customerName;
        public readonly int stars;
        public readonly string comment;
        /// <summary>预制照片键，只由订单号派生，不读盘对象也不读运行期实例 id，因此清盘 / 重开都不漂移。</summary>
        public readonly string photoKey;
        public readonly bool wrong;
        public readonly bool burnt;
        public readonly bool late;
        public readonly float waitingSeconds;
        /// <summary>本回合第几条有效交付，从 1 开始。</summary>
        public readonly int deliveredSequence;
        /// <summary>每份饼一份料表（与交付时的一一对应），是深拷贝而不是盘里 List 的引用。</summary>
        public readonly Ingredient[][] copiedCakeIngredients;
        /// <summary>Legacy view alias for reply completion. Reading never changes this value.</summary>
        public bool isRead => Replied;
        public string replyText="";
        public int businessDay=1;
        public int minuteOfDay, replyDay, replyMinuteOfDay;
        public string replyRequestId="";
        public ReviewSourceChannel channel;
        public bool Replied=>!string.IsNullOrWhiteSpace(replyText);

        public ReviewEntry(string reviewId, string orderId, string customerId, string customerName,
                           int stars, string comment, string photoKey,
                           bool wrong, bool burnt, bool late, float waitingSeconds,
                           int deliveredSequence, Ingredient[][] copiedCakeIngredients, bool isRead)
        {
            this.reviewId = reviewId;
            this.orderId = orderId;
            this.customerId = customerId;
            this.customerName = customerName;
            this.stars = stars;
            this.comment = comment;
            this.photoKey = photoKey;
            this.wrong = wrong;
            this.burnt = burnt;
            this.late = late;
            this.waitingSeconds = waitingSeconds;
            this.deliveredSequence = deliveredSequence;
            this.copiedCakeIngredients = copiedCakeIngredients ?? new Ingredient[0][];
        }

        /// <summary>证据用：把快照里的食品事实摊平成 "Ham+Potato+Floss / Strawberry+Cream"。</summary>
        public string CopiedCakeIngredientsText
        {
            get
            {
                if (copiedCakeIngredients.Length == 0) return "";
                var parts = new string[copiedCakeIngredients.Length];
                for (int i = 0; i < copiedCakeIngredients.Length; i++)
                {
                    Ingredient[] cake = copiedCakeIngredients[i];
                    if (cake == null || cake.Length == 0) { parts[i] = ""; continue; }
                    var names = new string[cake.Length];
                    for (int k = 0; k < cake.Length; k++) names[k] = cake[k].ToString();
                    parts[i] = string.Join("+", names);
                }
                return string.Join(" / ", parts);
            }
        }

        /// <summary>证据用：一行 JSON（字段名与冻结点②一一对应）。</summary>
        public string ToJson()
        {
            return "{\"reviewId\":" + ReviewStore.Q(reviewId)
                 + ",\"orderId\":" + ReviewStore.Q(orderId)
                 + ",\"customerId\":" + ReviewStore.Q(customerId)
                 + ",\"customerName\":" + ReviewStore.Q(customerName)
                 + ",\"stars\":" + stars
                 + ",\"comment\":" + ReviewStore.Q(comment)
                 + ",\"photoKey\":" + ReviewStore.Q(photoKey)
                 + ",\"wrong\":" + ReviewStore.B(wrong)
                 + ",\"burnt\":" + ReviewStore.B(burnt)
                 + ",\"late\":" + ReviewStore.B(late)
                 + ",\"waitingSeconds\":" + waitingSeconds.ToString("0.###", CultureInfo.InvariantCulture)
                 + ",\"deliveredSequence\":" + deliveredSequence
                 + ",\"copiedCakeIngredients\":" + ReviewStore.Q(CopiedCakeIngredientsText)
                 + ",\"replyText\":" + ReviewStore.Q(replyText) + ",\"replyState\":" + ReviewStore.Q(Replied?"已回复":"等待回复") + "}";
        }
    }

    /// <summary>
    /// 评价账本保存评价、一次性回复与最近二十条平均分，不保存阅读状态。
    /// 规则：有效交付恰追加一条；同 reviewId 幂等；重开清空并换回合 ID；无条目不虚造星。
    /// </summary>
    public sealed class ReviewStore
    {
        public const string EmptyAverageText = "暂无评分";

        readonly List<ReviewEntry> entries = new List<ReviewEntry>();
        string roundId = "R1";

        public string RoundId { get { return roundId; } }
        public IReadOnlyList<ReviewEntry> Entries { get { return entries; } }
        public int Count { get { return entries.Count; } }
        public int CurrentDay {get;private set;}=1;
        public int Version {get;private set;}
        public int CurrentMinute {get;set;}
        public Action Changed;
        public void BeginDay(string id,int day){roundId=id;CurrentDay=day;CurrentMinute=0;}
        public bool TryReply(string reviewId,string text){var e=Find(reviewId);if(e==null||e.Replied||!MailboxReplyRules.Validate(text,out var cleaned,out _))return false;e.replyText=cleaned;Version++;Changed?.Invoke();return true;}
        internal void SavedReplyChanged(){Version++;}
        public int WaitingReplyCount {get {int n=0;foreach(var entry in entries)if(!entry.Replied)n++;return n;}}

        /// <summary>最近一条（没有则 null）。旧单页评价面板读它。</summary>
        public ReviewEntry Latest { get { return entries.Count == 0 ? null : entries[entries.Count - 1]; } }

        public int UnreadCount
        {
            get { return WaitingReplyCount; }
        }

        /// <summary>Legacy notification alias: true while any review still awaits a reply.</summary>
        public bool HasUnread { get { return UnreadCount > 0; } }

        public void Reset(string newRoundId)
        {
            entries.Clear();
            Version++;
            roundId = string.IsNullOrEmpty(newRoundId) ? "R1" : newRoundId;
        }

        public string ReviewIdOf(string orderId) { return roundId + "-" + orderId; }

        /// <summary>照片键只由订单号决定，与盘对象、实例 id、渲染结果都无关。</summary>
        public static string PhotoKeyOf(string orderId) { return "review/" + orderId; }

        /// <summary>ORDER-01 → Customer01，与冻结点⑤的角色 ID 同口径。</summary>
        public static string CustomerIdOf(string orderId)
        {
            if (string.IsNullOrEmpty(orderId)) return "Customer";
            int dash = orderId.LastIndexOf('-');
            string tail = dash >= 0 ? orderId.Substring(dash + 1) : orderId;
            return "Customer" + tail;
        }

        /// <summary>
        /// 用一次交付的事实造快照。plate 必须在清盘之前传进来，这里会逐份饼逐种料复制，
        /// 之后盘里的 List 被清空也不会影响这条记录。
        /// </summary>
        public ReviewEntry Build(OrderDef order, RatingFacts facts, Item plate, int sequence, string comment) =>
            BuildFromCakes(order, facts, plate?.cakes, sequence, comment);

        internal ReviewEntry BuildFromCakes(OrderDef order, RatingFacts facts, IReadOnlyList<Item> cakes, int sequence, string comment)
        {
            if (order == null || facts == null) return null;
            int cakeCount = cakes?.Count ?? 0;
            var copied = new Ingredient[cakeCount][];
            for (int i = 0; i < cakeCount; i++)
            {
                Item cake = cakes[i];
                List<Ingredient> got = cake == null ? null : cake.contents;
                if (got == null) { copied[i] = new Ingredient[0]; continue; }
                var one = new Ingredient[got.Count];
                for (int k = 0; k < got.Count; k++) one[k] = got[k];
                copied[i] = one;
            }
            return new ReviewEntry(
                ReviewIdOf(order.id), order.id, CustomerIdFor(order), order.customer,
                facts.stars, comment ?? "", PhotoKeyOf(order.id),
                facts.wrong, facts.burnt, facts.late, facts.waitingSeconds,
                sequence, copied, false){businessDay=CurrentDay,minuteOfDay=CurrentMinute};
        }

        static string CustomerIdFor(OrderDef order)
        {
            for(int i=0;i<Orders.All.Length;i++)
                if(Orders.All[i].customer==order.customer)return "Customer"+(i+1).ToString("00");
            return CustomerIdOf(order.id);
        }

        /// <summary>追加。同 reviewId 已存在则不加、返回 false —— 交付重入不会多出一条评价。</summary>
        public bool Add(ReviewEntry entry)
        {
            if (entry == null) return false;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].reviewId == entry.reviewId || (!string.IsNullOrEmpty(entry.orderId)&&entries[i].orderId==entry.orderId&&entries[i].businessDay==entry.businessDay)) return false;
            entries.Add(entry);
            Version++;
            return true;
        }

        public ReviewEntry Find(string reviewId)
        {
            if (string.IsNullOrEmpty(reviewId)) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].reviewId == reviewId) return entries[i];
            return null;
        }

        /// <summary>Compatibility entry for old views; read-state mutation has been removed.</summary>
        public bool MarkRead(string reviewId)
        {
            return false;
        }

        public bool MarkLatestRead()
        {
            return false;
        }

        /// <summary>
        /// Old views may report visible rows; visibility no longer changes business data.
        /// </summary>
        public int MarkReadUpTo(int visibleCount)
        {
            return 0;
        }

        public double AverageStars
        {
            get
            {
                if (entries.Count == 0) return 0d;
                double sum = 0;
                var recent=entries.OrderByDescending(e=>e.deliveredSequence).ThenByDescending(e=>e.businessDay).ThenByDescending(e=>e.minuteOfDay).ThenBy(e=>e.reviewId,StringComparer.Ordinal).Take(20).ToArray();
                foreach(var entry in recent)sum+=entry.stars;
                return sum/recent.Length;
            }
        }

        /// <summary>两渠道最新最多二十条有效评价的均值；无条目为“暂无评分”。</summary>
        public string AverageStarsText
        {
            get { return entries.Count == 0 ? EmptyAverageText : FormatAverage(AverageStars); }
        }

        /// <summary>十进制一位小数；中点 AwayFromZero（3.25 → 3.3），与冻结点②一致。</summary>
        public static string FormatAverage(double value)
        {
            return Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture);
        }

        /// <summary>JSON 字符串转义（只处理证据文件需要的部分）。</summary>
        public static string Q(string s)
        {
            if (s == null) return "null";
            var sb = new System.Text.StringBuilder();
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') { sb.Append('\\'); sb.Append(c); }
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static string B(bool v) { return v ? "true" : "false"; }
    }
}
