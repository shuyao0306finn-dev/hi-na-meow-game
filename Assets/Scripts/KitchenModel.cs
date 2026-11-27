using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    public enum Kind { Bowl, FlourBowl, WetBowl, Batter, Mixer, Potato, CutPotato, CookedPotato, SmallBowl, OpenCake, FoldedCake, Plate, Extinguisher, Ham, ChoppedHam, FlossJar, StrawberryJar, Chocolate, ChoppedChocolate, CreamBottle, WhippedCream, CreamJar, Strawberry }
    /// <summary>
    /// 工位。M2-E2 只在末尾追加：<c>Trash</c> 必须继续是第 18 个，M0 的
    /// <c>(int)Spot.Trash + 1 == 18</c> 冻结断言才不会被动到。
    /// </summary>
    public enum Spot { Flour, BowlShelf, Water, Mixing, PotatoShelf, HamShelf, ChocolateShelf, Board, Stove, Pan, Filling, Filling2, PlateShelf, Delivery, ToolShelf, Spare, ExtinguisherShelf, Trash,
        FlossShelf, StrawberryShelf, CreamShelf, SupplyWindow, DishSink, Pan2, Stove2, BatterShelf }
    public enum BowlType { None, Terracotta, WhiteFilling }

    /// <summary>M1-D1a：食材是数据，不是分支。加一种料＝往 Ingredients.All 里加一行，不改任何 switch。</summary>
    public enum Ingredient { Potato, Ham, Floss, Strawberry, Chocolate, Cream }

    /// <summary>
    /// 食材定义。与排期表 M1 计划 §4.1 的差异及原因：
    /// ① 计划里的单个 <c>prepSpot</c> 换成 <c>prepPath</c> 有序路径——土豆是「菜板→炒锅」两步，
    ///    单工位字段表达不了，而两步路径是 D1b 查表加工的直接输入；
    /// ② 追加 <c>rawKind</c> / <c>stepKinds</c>：手持物是 Kind，食材是 Ingredient，两者的对应关系
    ///    本身也是数据，否则 D1b／D1c 又会写出一张新 switch；
    /// ③ 追加 <c>readyName</c>：加工完成后手持物的叫法（「熟…」）与原料名不同，属于文案数据；
    /// ④ D1b 追加 <c>stepVerbs</c>：每一步的动作词（切／炒熟／打发／装）原本写死在 WorkName 的
    ///    <c>case Spot.Board: return "切" + …</c> 里，加一种料就得多一个分支，同样属于数据；
    /// ⑤ D1b 追加 <c>jarStock</c>：一份原料成品容器能加几次料（碗 1 次、酱罐 20 次、奶油罐 5 次）。
    /// </summary>
    public class IngredientDef
    {
        public readonly Ingredient id;
        public readonly string name;        // 材料名／加料后的叫法基准
        public readonly string readyName;   // 可以往饼上加料时，手持物的叫法
        public readonly Kind rawKind;       // 从货架拿起的形态
        public readonly Spot[] prepPath;    // 依次经过的工位；空＝直接取用
        public readonly Kind[] stepKinds;   // 每完成一步变成的形态，长度与 prepPath 相同
        public readonly string[] stepVerbs; // 每一步的动作词，长度与 prepPath 相同
        public readonly int initialStock;   // 首批余量（策划案：各 20）
        public readonly int jarStock;       // 成品容器可加料次数
        public readonly Kind? processedKind; // 非空：特殊工位（如神奇的冰箱）产出的成品形态

        public IngredientDef(Ingredient id, string name, string readyName, Kind rawKind, Spot[] prepPath, Kind[] stepKinds, string[] stepVerbs, int initialStock, int jarStock, Kind? processedKind = null)
        {
            this.id = id; this.name = name; this.readyName = readyName; this.rawKind = rawKind;
            this.prepPath = prepPath; this.stepKinds = stepKinds; this.stepVerbs = stepVerbs;
            this.initialStock = initialStock; this.jarStock = jarStock; this.processedKind = processedKind;
        }

        public bool NeedsPrep { get { return prepPath.Length > 0; } }
        public Kind readyKind { get { return processedKind.HasValue ? processedKind.Value : stepKinds.Length > 0 ? stepKinds[stepKinds.Length - 1] : rawKind; } }

        /// <summary>这个工位在加工路径上的第几步；不经过该工位返回 -1。</summary>
        public int StepAt(Spot spot)
        {
            for (int i = 0; i < prepPath.Length; i++) if (prepPath[i] == spot) return i;
            return -1;
        }

        public Kind[] AllKinds
        {
            get {
                var list = new List<Kind>(stepKinds.Length + 2) { rawKind };
                list.AddRange(stepKinds);
                if (processedKind.HasValue && !list.Contains(processedKind.Value)) list.Add(processedKind.Value);
                return list.ToArray();
            }
        }
    }

    public static class Ingredients
    {
        public static readonly IngredientDef[] All = {
            // id                         名称        加料时叫法   货架形态            加工路径                         每步产物                                     每步动作词            首批 成品可加次数
            new IngredientDef(Ingredient.Potato,     "土豆丝",   "熟土豆丝",   Kind.Potato,        new[]{ Spot.Board, Spot.Stove }, new[]{ Kind.CutPotato, Kind.CookedPotato }, new[]{ "切", "炒熟" }, 20, 1),
            new IngredientDef(Ingredient.Ham,        "火腿碎",   "火腿碎",     Kind.Ham,           new[]{ Spot.Board },             new[]{ Kind.ChoppedHam },                   new[]{ "切" },         20, 1),
            new IngredientDef(Ingredient.Floss,      "肉松",     "肉松",       Kind.FlossJar,      new Spot[0],                     new Kind[0],                                new string[0],         20, 20),
            new IngredientDef(Ingredient.Strawberry, "草莓酱",   "草莓酱",     Kind.Strawberry,    new Spot[0],                     new Kind[0],                                new string[0],         20, 20, Kind.StrawberryJar),
            new IngredientDef(Ingredient.Chocolate,  "巧克力碎", "巧克力碎",   Kind.Chocolate,     new[]{ Spot.Board },             new[]{ Kind.ChoppedChocolate },              new[]{ "切" },         20, 1),
            new IngredientDef(Ingredient.Cream,      "淡奶油",   "奶油罐",     Kind.CreamBottle,   new[]{ Spot.Mixing, Spot.Filling2 }, new[]{ Kind.WhippedCream, Kind.CreamJar }, new[]{ "打发", "装罐" }, 20, 5),
        };

        static readonly Dictionary<Ingredient, IngredientDef> byId = new Dictionary<Ingredient, IngredientDef>();
        static readonly Dictionary<Kind, Ingredient> byKind = new Dictionary<Kind, Ingredient>();

        static Ingredients()
        {
            foreach (IngredientDef def in All) {
                byId[def.id] = def;
                foreach (Kind kind in def.AllKinds) byKind[kind] = def.id;
            }
        }

        public static IngredientDef Of(Ingredient id) { return byId[id]; }

        public static bool TryFromKind(Kind kind, out Ingredient id) { return byKind.TryGetValue(kind, out id); }

        /// <summary>
        /// D1b：这个工位对台上（或手持）这个形态是否还有一步加工，返回步骤号。
        /// 这是「加工管线是数据」的唯一入口——加一种料只要表里写清 prepPath，Work/CanHold 都不用改。
        /// </summary>
        public static bool StepAt(Spot spot, Kind present, out IngredientDef def, out int step)
        {
            if (spot == Spot.Stove2) spot = Spot.Stove;
            foreach (IngredientDef d in All) {
                int i = d.StepAt(spot);
                if (i < 0) continue;
                Kind input = i == 0 ? d.rawKind : d.stepKinds[i - 1];
                if (input == present) { def = d; step = i; return true; }
            }
            def = null; step = -1; return false;
        }

        // D1b：货架 → 食材。加一个货架只要在这张表里加一行，Press／Hint 都不用改。
        static readonly Dictionary<Spot, Ingredient> shelf = new Dictionary<Spot, Ingredient> {
            { Spot.PotatoShelf, Ingredient.Potato },
            { Spot.HamShelf, Ingredient.Ham },
            { Spot.ChocolateShelf, Ingredient.Chocolate },
        };

        /// <summary>
        /// M4-I1：正式模式只保留常温货架。火腿、草莓、淡奶油改由冷柜/场景工位处理，
        /// 不再从 formalShelf 直接取料；legacy 的三架表保持不动。
        /// </summary>
        static readonly Dictionary<Spot, Ingredient> formalShelf = new Dictionary<Spot, Ingredient> {
            { Spot.PotatoShelf, Ingredient.Potato },
            { Spot.ChocolateShelf, Ingredient.Strawberry },
            { Spot.FlossShelf, Ingredient.Floss },
        };

        public static bool TryFromShelf(Spot spot, out IngredientDef def)
        {
            Ingredient id;
            if (shelf.TryGetValue(spot, out id)) { def = Of(id); return true; }
            def = null; return false;
        }

        /// <summary>正式模式的取货入口；新加的三架只在这张表里。</summary>
        public static bool TryFromFormalShelf(Spot spot, out IngredientDef def)
        {
            Ingredient id;
            if (formalShelf.TryGetValue(spot, out id)) { def = Of(id); return true; }
            def = null; return false;
        }

        public static bool FormalShelfOf(Ingredient id, out Spot spot)
        {
            foreach (KeyValuePair<Spot, Ingredient> pair in formalShelf)
                if (pair.Value == id) { spot = pair.Key; return true; }
            spot = Spot.Spare; return false;
        }

        public static Spot[] FormalShelfSpots
        {
            get { var list = new List<Spot>(formalShelf.Keys); list.Sort(); return list.ToArray(); }
        }

        /// <summary>反向查：这种食材摆在哪个货架上（D3 用例按表遍历，不再逐个写死 Spot）。</summary>
        public static bool ShelfOf(Ingredient id, out Spot spot)
        {
            foreach (KeyValuePair<Spot, Ingredient> pair in shelf)
                if (pair.Value == id) { spot = pair.Key; return true; }
            spot = Spot.Spare; return false;
        }

        public static Spot[] ShelfSpots { get { var list = new List<Spot>(shelf.Keys); list.Sort(); return list.ToArray(); } }

        /// <summary>工位在玩家语言里叫什么（提示文案用，避免每处写死「菜板」「炒锅」）。</summary>
        public static string SpotName(Spot spot)
        {
            switch (spot) {
                case Spot.Board: return "菜板";
                case Spot.Stove: return "炒锅";
                case Spot.Mixing: return "面糊台";
                case Spot.Filling2: return "装罐台";
                default: return spot.ToString();
            }
        }

        /// <summary>货架上摆着的那一坨叫什么（土豆、火腿、巧克力），与加料叫法不是一个词。</summary>
        public static string RawName(Ingredient id) { return new Item(Of(id).rawKind).Name; }

        /// <summary>把 contents 渲染成「火腿碎、肉松」这样的可读串（同名多次则带 ×N）。</summary>
        public static string Describe(List<Ingredient> list)
        {
            if (list == null || list.Count == 0) return "还没加料";
            var order = new List<Ingredient>();
            var counts = new Dictionary<Ingredient, int>();
            foreach (Ingredient item in list) {
                if (!counts.ContainsKey(item)) { order.Add(item); counts[item] = 0; }
                counts[item]++;
            }
            var parts = new List<string>(order.Count);
            foreach (Ingredient item in order) parts.Add(counts[item] > 1 ? Of(item).name + " ×" + counts[item] : Of(item).name);
            return string.Join("、", parts.ToArray());
        }
    }

    [Serializable] public class Item
    {
        public Kind kind;
        public int batchServings=1,selectedServings=1;
        public float progress;
        public string task;
        public bool burnt;
        public readonly List<Ingredient> contents = new List<Ingredient>();  // 取代旧的 int fillings
        public int stock;                                                    // 罐类余量；非罐类恒为 0
        /// <summary>M4-I3：这个物件是否由冷柜取出且尚未加工；放回时用它区分原料与成品。</summary>
        public bool coldRaw;
        public readonly List<Item> cakes = new List<Item>();
        public readonly bool sharedBowl;
        public BowlType bowlType;
        public string instanceId;
        public int bowlCapacity=1;
        public Item(Kind value, bool sharedBowl = false) { kind = value; this.sharedBowl = sharedBowl; instanceId=Guid.NewGuid().ToString("N");bowlType=sharedBowl?BowlType.WhiteFilling:value==Kind.Bowl||value==Kind.FlourBowl||value==Kind.WetBowl||value==Kind.Batter?BowlType.Terracotta:BowlType.None; }

        /// <summary>兼容属性：M0 的九组断言与 HUD 都还在读它，语义等价于加料次数。</summary>
        public int fillings { get { return contents.Count; } }

        public bool Has(Ingredient id) { return contents.Contains(id); }

        public string JarName()
        {
            Ingredient id;
            if (!Ingredients.TryFromKind(kind, out id)) return "料罐";
            return Ingredients.Of(id).name + (stock > 0 ? "罐（" + stock + " 份）" : "空罐");
        }

        /// <summary>装加工产物的小碗叫什么，也由食材表推出来，避免每加一种料就多一处文案分支。</summary>
        string BowlName(Kind k)
        {
            Ingredient id;
            if (!Ingredients.TryFromKind(k, out id)) return "料碗";
            IngredientDef def = Ingredients.Of(id);
            if (!def.NeedsPrep) return def.name + "小碗";
            if (k == def.readyKind) return def.prepPath.Length > 1 ? def.readyName + "碗" : def.name + "小碗";
            return "生" + def.name + "碗";
        }

        public string Name {
            get {
                switch (kind) {
                    case Kind.Bowl: return "空陶土面糊碗";
                    case Kind.FlourBowl: return "陶土碗 · 面粉";
                    case Kind.WetBowl: return "陶土碗 · 待搅拌的粉水";
                    case Kind.Batter: return "陶土碗 · 面糊（"+batchServings+"份）";
                    case Kind.Mixer: return "手动搅拌器";
                    case Kind.Potato: return "土豆";
                    case Kind.Ham: return "火腿";
                    case Kind.Strawberry: return "整颗草莓";
                    case Kind.Chocolate: return "巧克力";
                    case Kind.CreamBottle: return "白色配料碗 · 稀奶油";
                    case Kind.WhippedCream: return "打发好的奶油";
                    case Kind.CutPotato:
                    case Kind.CookedPotato:
                    case Kind.ChoppedHam:
                    case Kind.ChoppedChocolate: return BowlName(kind);
                    case Kind.FlossJar:
                    case Kind.StrawberryJar:
                    case Kind.CreamJar: return sharedBowl ? BowlName(kind) : JarName();
                    case Kind.SmallBowl: return "空白色小碗（配料碗）";
                    case Kind.OpenCake: return (burnt ? "焦饼" : "熟饼") + " · " + Ingredients.Describe(contents);
                    case Kind.FoldedCake: return (burnt ? "焦" : "") + "对折饼 · " + Ingredients.Describe(contents);
                    case Kind.Plate: return cakes.Count == 0 ? "白色空圆盘" : "白色圆盘 · " + cakes.Count + " 份饼（" + (cakes.Exists(c => c.kind == Kind.OpenCake) ? "有待对折" : "已对折") + "）";
                    case Kind.Extinguisher: return "灭火器";
                    default: return kind.ToString();
                }
            }
        }
    }

    /// <summary>
    /// M1-D2a：一张订单就是一条数据。售价、久等阈值、每份饼要的配菜、点单与收餐台词、四条评论文本
    /// 全部在这里，按下单顺序排进 <see cref="Orders.All"/>；玩家不按顺序做都不影响，但交付哪一单只看
    /// <see cref="OrderBook.Current"/>。配菜数组是多重集：顺序不重要，种类与数量才重要。
    /// </summary>
    [Serializable] public class OrderDef
    {
        public string id, customer, orderLine, takeLine, goodLine, waitLine, wrongLine, burntLine;
        public int price;
        public float waitSeconds;
        public Ingredient[][] cakes;
        public int CakeCount { get { return cakes == null ? 0 : cakes.Length; } }

        /// <summary>M1-D2a：订单卡与场景订单牌共用这一句「N 份饼 / 料 ×N」，别再各自手写。</summary>
        public string RequestLine()
        {
            if (CakeCount == 0) return "没有待做的饼";
            var perCake = new List<string>();
            for (int i = 0; i < CakeCount; i++) {
                var counts = new List<Ingredient>();
                foreach (Ingredient id in cakes[i]) if (!counts.Contains(id)) counts.Add(id);
                var parts = new List<string>();
                foreach (Ingredient id in counts) {
                    int times = 0;
                    foreach (Ingredient seen in cakes[i]) if (seen == id) times++;
                    parts.Add(Ingredients.Of(id).name + " × " + times);
                }
                perCake.Add(string.Join(" + ", parts.ToArray()));
            }
            return CakeCount + " 份饼  /  " + string.Join("　·　", perCake.ToArray());
        }
    }

    /// <summary>
    /// M2-B1：一次交付的评分事实。星级、主句、追加句全部由这几个布尔 + 等待时间决定，
    /// 因此"谁算星""谁写评论""谁存快照"都必须读同一份 facts，不许各算一套。
    /// </summary>
    [Serializable] public class RatingFacts
    {
        /// <summary>合法交付（白圆盘 / 饼数对 / 全对折）。false 表示这条盘根本不该被收，也不该产生评价。</summary>
        public bool legal;
        public bool wrong;   // 两侧配料多重集不存在一一匹配
        public bool burnt;   // 任一饼焦
        public bool late;    // waitingSeconds > order.waitSeconds
        public float waitingSeconds;
        public int stars;
    }

    /// <summary>三张订单的台账，顺序即下单顺序（策划案 ORDER-01 → 02 → 03）。</summary>
    public static class Orders
    {
        public static readonly OrderDef[] All = {
            new OrderDef {
                id = "ORDER-01", customer = "周一困", price = 100, waitSeconds = 180,
                orderLine = "老板，来个土豆丝的。咦，这家终于又开门啦？那我可赶上第一锅了。",
                takeLine = "好嘞，钱放这儿了。我先去上班，回头给你写个评价！",
                goodLine = "这家终于又开门了！土豆丝香香的，上班路上又多了一个盼头。新老板，明天见。",
                waitLine = "等得我从周一困变成周二困了，好在土豆丝没让我白等。新店慢慢来，下回见！",
                wrongLine = "我点的是土豆丝，到手却和订单不太一样。第一天开店能理解，下次可要看清楚呀。",
                burntLine = "早饭拿到一份焦的，吃起来发苦，上班的困劲儿都给我整没了。希望店家认真处理。",
                cakes = new[] { new[] { Ingredient.Potato } },
            },
            new OrderDef {
                id = "ORDER-02", customer = "甄会烙", price = 160, waitSeconds = 240,
                orderLine = "我隔壁也是做吃的。来份火腿、土豆丝、肉松的，尝尝新老板的手艺。别紧张，我第一天也找不着锅铲。",
                takeLine = "钱放桌上。小店重新开门不容易，有事招呼一声，街坊同行都在。",
                goodLine = "同行来尝了尝，火腿、土豆丝、肉松都齐。这条街又亮起一家店的灯，往后有事招呼一声。",
                waitLine = "味道和配料没问题，出餐还能再顺一点。我刚开店也常手忙脚乱，多做几回就熟了。",
                wrongLine = "开店不容易，不过客人点的配菜还是得对上。把订单放在眼前慢慢核，咱同行一起进步。",
                burntLine = "同是做吃的，更得说实话：这份烤焦了，不能因为忙就直接出餐。重做一份，客人愿意等。",
                cakes = new[] { new[] { Ingredient.Ham, Ingredient.Potato, Ingredient.Floss } },
            },
            new OrderDef {
                id = "ORDER-03", customer = "米吃饱", price = 240, waitSeconds = 300,
                orderLine = "我要两个！一个草莓酱加奶油，一个巧克力碎加奶油。分两个盘子装哦，我要带去分享！",
                takeLine = "两份都到齐啦！小鱼干在这里，我先带走咯！",
                goodLine = "两种口味都收到啦！我喜欢草莓的，朋友喜欢巧克力的。下次我们一起过来，老板要记住我们哦！",
                waitLine = "我们等到把门口的地砖都数了一遍！两份口味都对，下次可以快一点点嘛？",
                wrongLine = "说好一份草莓奶油、一份巧克力奶油，拿到却对不上。老板下次帮我们分清楚好不好？",
                burntLine = "打开有焦焦黑黑的，吃起来苦苦的。我们想分着吃甜的，这次有点难过。",
                cakes = new[] {
                    new[] { Ingredient.Strawberry, Ingredient.Cream },
                    new[] { Ingredient.Chocolate, Ingredient.Cream },
                },
            },
        };
    }

    /// <summary>当前走到第几单。Reset() 归零；交付并收完钱才前进一步。</summary>
    public class OrderBook
    {
        public OrderDef[] orders {get;private set;}
        public int index;
        public OrderBook(OrderDef[] all) { orders = all ?? Orders.All; }
        public OrderDef Current { get { return orders.Length == 0 ? null : orders[Math.Min(index, orders.Length - 1)]; } }
        public bool Done { get { return index >= orders.Length; } }
        public bool Next() { if (Done) return false; index++; return !Done; }
        public void Reset() { index = 0; }
        public void Replace(OrderDef[] all){orders=all??Orders.All;index=0;}
    }

    [Serializable] public class PrototypeConfig
    {
        public float processingSeconds = 2;
        public float bakingStageSeconds = 5;
        // M1-D2a：售价与久等阈值改成订单里的数据（OrderDef.price / waitSeconds），这里不再留副本，
        // 否则三单共用 100 与 180 秒，第二单的 160／240 秒会被悄悄吃掉。
        public int initialBalance = 200;
        /// <summary>
        /// 试作期每种货架食材只放这么几份（策划案正式首批是各 20，见 IngredientDef.initialStock；
        /// 试作只够做一单，采购/补货归 M2）。M0 断言 potatoStock==4 依赖这个值。
        /// </summary>
        public int prototypeShelfStock = 4;
    }

    public partial class KitchenModel
    {
        /// <summary>M2-E1：正式模式开局货架（v1.7 §12.2）——土豆 4 份，其余五种 0，面粉 8。</summary>
        public const int EconomyPotatoStock = 4;

        public readonly PrototypeConfig config;
        /// <summary>M2-E1：本模型是否走正式经济模式；旧模式恒 false，所有采购命令都不生效。</summary>
        readonly bool economy;
        /// <summary>M1-D2a：三单台账。Reset() 回到 ORDER-01，交付并收完钱才前进一单。</summary>
        public readonly OrderBook book;
        public readonly Dictionary<Spot, Item> slots = new Dictionary<Spot, Item>();
        public readonly List<Item> onFloor = new List<Item>();
        public Item held;
        public static readonly Spot[] BakingSpots = { Spot.Pan, Spot.Pan2 };
        sealed class BakingPan
        {
            public Item Cake;
            public float Elapsed;
            public void Clear() { Cake = null; Elapsed = 0f; }
        }
        readonly BakingPan firstPan = new BakingPan();
        readonly BakingPan secondPan = new BakingPan();
        BakingPan PanState(Spot spot) => spot == Spot.Pan2 ? secondPan : firstPan;
        public static bool IsBakingSpot(Spot spot) => spot == Spot.Pan || spot == Spot.Pan2;
        /// <summary>M4：仓库冷冻柜的唯一入口；厨房冰箱的 StrawberryShelf/CreamShelf 不在此列。</summary>
        // Keep the serialized station ID stable; its former chocolate basket is now the strawberry basket.
        public const Spot StrawberryStockSpot = Spot.ChocolateShelf;
        public static bool IsColdStorageEntry(Spot spot) => spot == Spot.HamShelf;
        /// <summary>M4：厨房冰箱的两个层位；F1 的神奇冰箱从这里接入。</summary>
        public static bool IsKitchenFridge(Spot spot) => spot == Spot.StrawberryShelf || spot == Spot.CreamShelf;
        internal static bool IsStove(Spot spot) => spot == Spot.Stove || spot == Spot.Stove2;

        // Existing callers of the original baking station keep the same model API.
        public Item pan { get => firstPan.Cake; set => firstPan.Cake = value; }
        public float bakeTime { get => firstPan.Elapsed; set => firstPan.Elapsed = value; }
        public Item CakeInPan(Spot spot) => PanState(spot).Cake;
        public float BakeTimeAt(Spot spot) => PanState(spot).Elapsed;
        public int PanPhase(Spot spot) => CakeInPan(spot) == null ? -1 : Math.Min(4,(int)(BakeTimeAt(spot)/config.bakingStageSeconds));
        public bool FireAt(Spot spot) => PanPhase(spot) == 4;
        public float waitingTime;
        public bool WaitingForCustomer { get; internal set; }
        public bool AutoCustomerFlow { get; internal set; }
        public sealed class PendingPayment {
            public string orderId, customer;
            public int amount;
        }
        readonly List<PendingPayment> pendingPayments = new List<PendingPayment>();
        public IReadOnlyList<PendingPayment> PendingPayments => pendingPayments;
        public bool AdvanceCustomerAfterServing() {
            if (!AutoCustomerFlow || !served || book.Done) return false;
            book.Next(); served = false; settled = false; waitingTime = 0;
            WaitingForCustomer = !book.Done;
            FinishBusinessDay();
            return true;
        }
        bool TryCollectPendingPayment() {
            if (held != null || pendingPayments.Count == 0) return false;
            var payment = pendingPayments[0];
            if(Business!=null&&!Business.Collect(payment.orderId,payment.amount))return false;
            pendingPayments.RemoveAt(0);
            if(Business==null)balance += payment.amount;
            moneyOnTable -= payment.amount; RecordIncome(payment.amount);FinishBusinessDay();
            message = "收下了" + payment.customer + "的 " + payment.amount + " 条小鱼干。";
            return true;
        }
        /// <summary>M4-D1：当日开店/门事实。旧模式 economy=false 不读 dayOpen。</summary>
        public DayRuntime dayRuntime;
        public bool DayOpen { get { return dayRuntime.dayOpen; } }
        public bool DayOpenedOnce { get { return dayRuntime.openedOnce; } }
        public int flourStock, balance, moneyOnTable, stars;
        public long TodayReceipts { get; private set; }
        /// <summary>M4-T3：首日最小账本。进货按成功下单的实付总额累计，不重复计入收箱。</summary>
        public int TodayPurchases { get; private set; }
        /// <summary>M4-T3：练习实际耗用的面粉/土豆成本；标准各一份为 15，未用不记。</summary>
        public int TeachingCost { get; private set; }
        // 标准练习各用一份 = 15；拆分只用于“只用了其中一种”的据实记账。
        public const int TeachingFlourUnitCost = 5;
        public const int TeachingPotatoUnitCost = 10;
        /// <summary>M4-T3：经营利润只按实收、成功采购和练习耗用计算；教学成本不额外扣现金。</summary>
        public long TodayProfit { get { return Business!=null&&Business.data.summary!=null&&Business.data.summary.day==BusinessDay ? Business.data.summary.profit : TodayReceipts - TodayPurchases - TeachingCost; } }
        /// <summary>M4-T2：被丢进回收点/垃圾桶的对折饼累计数；导演只读此事实判断练习回收。</summary>
        public int TrashedFoldedCakeCount { get; private set; }
        // This playable slice contains the first business day; replay restarts that day.
        public int BusinessDay => Math.Max(1,dayRuntime.dayIndex);
        public bool useChilledFoodLayout;
        readonly bool useSharedBowl;
        readonly List<Item> deliveredCakes = new List<Item>();
        public int PendingDeliveredPlateCount => deliveredCakes.Count;
        public Ingredient[] PendingDeliveredIngredients(int index) => deliveredCakes[index].contents.ToArray();
        // Display the same accepted plates in the HUD and cookbook. The order's
        // ingredient matcher ignores ingredient order and accounts for repeated fillings.
        internal bool[] ReadDeliveredOrderLines()
        {
            var order = Order;
            var lines = new bool[order?.CakeCount ?? 0];
            if (served)
            {
                for (int line = 0; line < lines.Length; line++) lines[line] = true;
                return lines;
            }
            foreach (var cake in deliveredCakes)
            {
                int firstRemaining = -1;
                int match = -1;
                for (int line = 0; line < lines.Length; line++)
                {
                    if (lines[line]) continue;
                    if (firstRemaining < 0) firstRemaining = line;
                    if (!SameIngredients(order.cakes[line], cake.contents)) continue;
                    match = line;
                    break;
                }
                // An incorrect cake still occupies a delivered plate under the existing rules.
                int accepted = match >= 0 ? match : firstRemaining;
                if (accepted >= 0) lines[accepted] = true;
            }
            return lines;
        }

        int PlateCapacity => useSharedBowl ? 1 : 2;
        public bool MustWashPlates => useSharedBowl;
        bool HasEmptySharedBowl => held?.bowlType == BowlType.WhiteFilling && held.kind == Kind.SmallBowl;
        bool CanTakeFlour => held?.bowlType==BowlType.Terracotta && IsHeld(Kind.Bowl);
        /// <summary>D1b：每种货架食材的剩余份数。加火腿架／巧克力架只是多两个键。</summary>
        public readonly Dictionary<Ingredient, int> shelfStock = new Dictionary<Ingredient, int>();

        /// <summary>M4-I1：正式模式冷冻柜三料库存；旧模式保持空表，不参与旧六键库存。</summary>
        public readonly Dictionary<Ingredient, int> coldStock = new Dictionary<Ingredient, int>();
        public const int ColdCapacityPerItem = IntroduceAndFridgeContract.ColdCapacityPerItem;

        /// <summary>冷冻柜库存只读入口；非冷料返回 0，不建键。</summary>
        public int ColdStockOf(Ingredient id)
        {
            if (!IntroduceAndFridgeContract.IsCold(id)) return 0;
            int n;
            return coldStock.TryGetValue(id, out n) ? n : 0;
        }

        /// <summary>
        /// M4-I1：待收箱对冷柜的预留份数。I2 接收箱路由后继续复用此口径；
        /// 没有箱子、非冷料或旧模式时返回 0。
        /// </summary>
        public int ColdReservedOf(Ingredient id)
        {
            SupplySku sku;
            if (!TrySupplySkuOf(id, out sku)) return 0;
            if (commerce == null || !commerce.BoxWaiting || commerce.Box == null) return 0;
            return commerce.Box.PacksOf(sku) * IntroduceAndFridgeContract.ColdUnitsPerPack;
        }

        static bool TrySupplySkuOf(Ingredient id, out SupplySku sku)
        {
            switch (id)
            {
                case Ingredient.Ham: sku = SupplySku.Ham; return true;
                case Ingredient.Strawberry: sku = SupplySku.Strawberry; return true;
                case Ingredient.Cream: sku = SupplySku.Cream; return true;
                default: sku = SupplySku.Flour; return false;
            }
        }
        /// <summary>兼容属性：M0 的断言还在读 potatoStock（等价于 shelfStock[Potato]）。</summary>
        public int potatoStock {
            get { int n; return shelfStock.TryGetValue(Ingredient.Potato, out n) ? n : 0; }
            set { shelfStock[Ingredient.Potato] = value; }
        }
        /// <summary>served＝本单已交付；settled＝本单的钱已收（之后按 F 才招呼下一位客人）。</summary>
        public bool served, settled;

        /// <summary>
        /// M2-B2：本回合的评价账本。每次有效交付追加一条不可变快照，重开清空并换回合 ID。
        /// 只放数据与事件，可见性判断归 U2。
        /// </summary>
        public readonly ReviewStore reviews = new ReviewStore();
        /// <summary>M2-B2：店名与封面。命名输入流程归 M3，本期只给默认值并允许注入。</summary>
        public ShopProfile shop = new ShopProfile();
        int roundCount;

        /// <summary>
        /// M2-W1：洗碗演出状态（进行中 + 剩余营业秒）。水槽内的 4 个脏盘是固定场景摆设，
        /// 不进这里，所以洗多少次都不会改变它们。产出白盘仍由本模型负责，保持单一真源。
        /// </summary>
        public readonly WashState wash = new WashState();
        /// <summary>M4-F1：厨房冰箱的神奇加工槽；StrawberryShelf/CreamShelf 共用同一份状态。</summary>
        public readonly MagicFridgeState magicFridge = new MagicFridgeState();

        /// <summary>
        /// M1 兼容：旧 HUD / 旧烟测读写的「最新一条评价已读」。
        /// 写入 true 等价于把最新一条标已读；写入 false 不清任何东西（清空只走 Reset）。
        /// </summary>
        public bool reviewRead
        {
            get { ReviewEntry latest = reviews.Latest; return latest != null && latest.isRead; }
            set { if (value) reviews.MarkLatestRead(); }
        }
        /// <summary>二级红点共用条件：任一条未读。</summary>
        public bool HasUnreadReviews { get { return reviews.HasUnread; } }
        public string AverageStarsText { get { return reviews.AverageStarsText; } }
        /// <summary>M2-B2：唯一写已读入口；不存在或已读返回 false 且不动其他条目。</summary>
        public bool MarkReviewRead(string reviewId) { return reviews.MarkRead(reviewId); }
        /// <summary>
        /// M2-U2（V3）：平板评价页「真正画出来才算已读」的唯一入口。
        /// <paramref name="visibleCount"/> 是这一帧实际绘制出来的条数，从最新往前数。
        /// 打开桌面、打开别的软件、反复绘制都不应该调用它来清未读。
        /// </summary>
        public int MarkReadUpTo(int visibleCount) { return reviews.MarkReadUpTo(visibleCount); }
        /// <summary>D2c：刚交付那单的订单。收钱后 book 会前进到下一单，评价页必须读它而不是 book.Current。</summary>
        public OrderDef rated;
        public string message, review = "";
        /// <summary>
        /// M2-E1（冻结点④）：正式经济模式的唯一命令入口。默认构造下 Enabled 为 false，
        /// 所有 Try* 一律返回 false 且不改任何字段，旧 25 组与 -prototype-smoke 走这条。
        /// </summary>
        public readonly CommerceState commerce;
        /// <summary>
        /// 单一构造：第三个参数默认 false，因此 <c>new KitchenModel()</c>、
        /// <c>new KitchenModel(settings)</c>、<c>new KitchenModel(settings, orders)</c> 全部照旧走旧模式。
        /// 不能再另加一个 (settings, orderList) 重载——两个全可选签名会让所有既有调用点 CS0121 二义。
        /// </summary>
        public KitchenModel(PrototypeConfig settings = null, OrderDef[] orderList = null, bool enableEconomy = false, bool shareSingleBowl = false)
        {
            useSharedBowl = shareSingleBowl;
            config = settings ?? new PrototypeConfig();
            book = new OrderBook(orderList ?? Orders.All);
            economy = enableEconomy;
            commerce = new CommerceState(this, enableEconomy);
            Reset();
        }
        /// <summary>正式模式（enableEconomy=true）与旧试作模式的分叉点；旧模式恒 false。</summary>
        public bool EconomyEnabled { get { return commerce != null && commerce.Enabled; } }
        /// <summary>当前该做的这一单；三单都交付收完钱后为最后一单（Done 为真）。</summary>
        public OrderDef Order { get { return book.Current; } }
        public string CustomerName { get { OrderDef o = Order; return o == null ? "客人" : o.customer; } }

        /// <summary>D1c 装罐时用：按表里的首批余量造一个料罐。</summary>
        public static Item NewJar(Ingredient id)
        {
            IngredientDef def = Ingredients.Of(id);
            var jar = new Item(def.readyKind);
            jar.stock = def.initialStock;
            return jar;
        }

        public void Reset()
        {
            deliveredCakes.Clear(); pendingPayments.Clear();
            terracottaBowl=null;whiteFillingBowl=null;slots.Clear(); onFloor.Clear(); foreach (Spot s in Enum.GetValues(typeof(Spot))) slots[s] = null;
            ResetPermanentBowls();
            slots[Spot.ToolShelf] = new Item(Kind.Mixer);
            slots[Spot.PlateShelf] = useSharedBowl ? null : new Item(Kind.Plate);
            slots[Spot.ExtinguisherShelf] = new Item(Kind.Extinguisher);
            firstPan.Clear(); secondPan.Clear();
            held = null; waitingTime = 0; WaitingForCustomer = false; flourStock = 8;
            shelfStock.Clear();
            coldStock.Clear();
            if (economy) {
                // M2-E1（冻结点④）：正式模式初始 粉8 / 土豆4 / 其余0（v1.7 §12.2）。
                // M4-I1：火腿/草莓/奶油另立冷柜账，首日各 0；常温室只保留土豆/肉松/巧克力。
                foreach (IngredientDef def in Ingredients.All)
                    shelfStock[def.id] = def.id == Ingredient.Potato ? EconomyPotatoStock : 0;
                coldStock[Ingredient.Ham] = 0;
                coldStock[Ingredient.Chocolate] = 0;
                coldStock[Ingredient.Cream] = 0;
            } else {
                foreach (IngredientDef def in Ingredients.All) shelfStock[def.id] = config.prototypeShelfStock;
            }
            balance = config.initialBalance; moneyOnTable = stars = 0; served = settled = false; review = "";
            TodayReceipts = 0;
            TodayPurchases = 0;
            TeachingCost = 0;
            TrashedFoldedCakeCount = 0;
            dayRuntime = default(DayRuntime);
            dayRuntime.dayIndex = 1;
            // M2-B2：重开清空本回合评价并换回合 ID（reviewId = 回合ID + orderId），
            // 这样即使复用同三单，也不会把上一轮的评价误认成同一份交付。
            roundCount++;
            reviews.Reset("R" + roundCount);
            // M2-E1：箱子 / 解锁 / 事件计数一起回初始；回合 ID 与评价共用，便于对账。
            commerce.Reset("R" + roundCount);
            // M2-W1：洗碗演出也必须归零，否则重开后残留的 2 秒会计进新一局。
            wash.Reset();
            magicFridge.ResetDay();
            rated = null;
            ranking = 0;
            book.Reset();
            InitializeBusinessRules();
            message = OrderLine();
        }
        /// <summary>下一单的点单台词，前面带上谁在等。</summary>
        public string OrderLine()
        {
            OrderDef o = book.Current;
            return o == null ? "今天没有客人了。" : o.customer + "：" + o.orderLine;
        }
        /// <summary>
        /// M1-D2a：订单匹配用多重集比较——饼数一致、每份都已对折、每份的配菜种类与数量一致。
        /// 顺序不算错（策划案只要求「一份草莓奶油、一份巧克力奶油」，没说哪份先做）。
        /// 重复加同一种料在这里自然变成错配：多重集里多了一个元素就配不上。
        /// </summary>
        public static bool Matched(OrderDef order, Item plate)
        {
            if (order == null || plate == null || plate.kind != Kind.Plate) return false;
            return MatchesOrder(order, plate.cakes);
        }

        static bool MatchesOrder(OrderDef order, IReadOnlyList<Item> cakes)
        {
            if (cakes.Count != order.CakeCount) return false;
            for (int i = 0; i < cakes.Count; i++)
                if (cakes[i] == null || cakes[i].kind != Kind.FoldedCake) return false;
            // M2-B1：一一对应，而不是"第 i 份订单饼必须配第 i 份实际饼"。
            // 旧写法按 order.cakes[i] 逐下标绑定，ORDER-03 的两饼互换口味就被判错配，
            // 与上面注释写的"顺序不算错"自相矛盾。这里退回回溯匹配：每份实际饼只能被用一次。
            bool[] used = new bool[cakes.Count];
            return MatchCakes(order, cakes, 0, used);
        }
        static bool MatchCakes(OrderDef order, IReadOnlyList<Item> cakes, int index, bool[] used)
        {
            if (index >= order.CakeCount) return true;
            for (int j = 0; j < cakes.Count; j++)
            {
                if (used[j]) continue;
                if (!SameIngredients(order.cakes[index], cakes[j].contents)) continue;
                used[j] = true;
                if (MatchCakes(order, cakes, index + 1, used)) return true;
                used[j] = false;
            }
            return false;
        }
        static bool SameIngredients(Ingredient[] want, List<Ingredient> got)
        {
            int need = want == null ? 0 : want.Length;
            if (got.Count != need) return false;
            for (int i = 0; i < need; i++) {
                int uses = 0;
                for (int j = 0; j < need; j++) if (want[j] == want[i]) uses++;
                int have = 0;
                foreach (Ingredient g in got) if (g == want[i]) have++;
                if (have != uses) return false;
            }
            return true;
        }
        /// <summary>
        /// 星级基础5，错配−2、焦饼−2、久等−1，各类一次；支持-5至5。
        /// M2-B1：把事实与算术收进 <see cref="Evaluate"/>，本方法只做"用当前等待时间求值"。
        /// </summary>
        public int Score(OrderDef order, Item plate)
        {
            return Evaluate(order, plate, waitingTime).stars;
        }

        /// <summary>
        /// M2-B1：一次交付的全部评分事实。纯函数——不看 held、不看 book，只看入参与盘子。
        /// 交付路径与 <see cref="Score"/> 共用这一处，避免"卡片算一套、评价算另一套"。
        /// 非法盘（空盘 / 未折 / 数量不符 / 空引用）不抛异常，返回 legal=false 与 1 星，
        /// 由交付路径先拒收，绝不因此生成评价或款项。
        /// </summary>
        public RatingFacts Evaluate(OrderDef order, Item plate, float waitingSeconds)
        {
            if (!IsLegalDelivery(order, plate)) return new RatingFacts { wrong = true, stars = 1, waitingSeconds = waitingSeconds };
            return EvaluateDeliveredCakes(order, plate.cakes, waitingSeconds);
        }

        static RatingFacts EvaluateDeliveredCakes(OrderDef order, List<Item> cakes, float waitingSeconds)
        {
            var facts = new RatingFacts { legal = true, waitingSeconds = waitingSeconds };
            if (float.IsNaN(waitingSeconds) || float.IsInfinity(waitingSeconds) || waitingSeconds < 0f)
                throw new ArgumentOutOfRangeException("waitingSeconds", waitingSeconds, "等待时间必须是有限非负数");

            facts.wrong = !MatchesOrder(order, cakes);
            facts.burnt = cakes.Exists(c => c.burnt);
            facts.late = waitingSeconds > order.waitSeconds;
            facts.stars = Math.Max(-5, Math.Min(5,5-(facts.wrong?2:0)-(facts.burnt?2:0)-(facts.late?1:0)));
            return facts;
        }

        /// <summary>合法交付 = 白圆盘、饼数等于订单、每份都已对折。数量与折叠不合法的不算"错配"，是直接不收。</summary>
        public static bool IsLegalDelivery(OrderDef order, Item plate)
        {
            if (order == null || plate == null || plate.kind != Kind.Plate) return false;
            if (plate.cakes.Count != order.CakeCount) return false;
            for (int i = 0; i < plate.cakes.Count; i++)
                if (plate.cakes[i] == null || plate.cakes[i].kind != Kind.FoldedCake) return false;
            return true;
        }

        /// <summary>
        /// 正式文案按顾客身份与整单事实组成；支持久等加焦饼专用文案。
        /// 非法盘没有评论，跨日订单号不改变顾客文案身份。
        /// </summary>
        public string BuildReview(OrderDef order, RatingFacts facts)
        {
            if (facts == null || !facts.legal || order == null) return "";
            return BusinessReviewCopy.Compose(order,facts,shop.shopName);
        }
        public string PanStage => PanStageAt(Spot.Pan);
        public string PanStageAt(Spot spot)
        {
            int phase = PanPhase(spot);
            return phase < 0 ? "空锅" : phase == 0 ? "倒糊转锅" : phase == 1 ? "起泡 · 未熟"
                : phase == 2 ? "熟了 · 及时出锅" : phase == 3 ? "已经焦了 · 可出锅" : "起火 · 需要灭火";
        }
        public bool IsFire => FireAt(Spot.Pan);
        public bool Pouring => PanPhase(Spot.Pan) == 0 || PanPhase(Spot.Pan2) == 0;
        /// <summary>M1-D2a：当前这一单已交付并已收钱。保持旧义（「单订单跑完」），全三单看 AllOrdersDone。</summary>
        public bool Finished => served && moneyOnTable == 0;
        /// <summary>三张订单都交付并收完钱。</summary>
        public bool AllOrdersDone => book.Done && moneyOnTable == 0;
        /// <summary>
        /// M2-U2（V9 / 冻结点⑤）：本机固定排行名次。第三单<b>交付的瞬间</b>就记 999，
        /// 不等末款收齐；0 表示还没上榜。重开清零。不联网、不比价。
        /// </summary>
        public const int TopRankingPosition = 999;
        public int ranking;
        public void Tick(float dt, bool paused)
        {
            if (paused || !CanOperateBusiness) return;
            if(economy&&dayRuntime.dayOpen&&dt>0&&!float.IsNaN(dt)&&!float.IsInfinity(dt))BusinessElapsedSeconds+=dt;
            // M4-D1：开店前只推进烘饼/加工/洗碗；待客计时必须等店门真正打开。
            if (!served && !WaitingForCustomer && (!economy || dayRuntime.dayOpen)) waitingTime += dt;
            foreach (Spot spot in BakingSpots)
            {
                BakingPan oven = PanState(spot);
                if (oven.Cake == null) continue;
                oven.Elapsed += dt;
                oven.Cake.burnt = oven.Elapsed >= config.bakingStageSeconds * 3;
            }
            // M2-W1（边界③）：洗碗演出同样吃「营业 dt」——暂停时 dt 已经是 0，整段演出跟着冻结，
            // 恢复后从原处接着走，既不会提前产盘，也不会重复产盘。
            if (wash.Tick(dt)) {
                held = new Item(Kind.Plate);
                message = "盘子在手里了；再按一次 F 还能洗一个。";
            }
        }

        /// <summary>
        /// M2-W1：水槽短按 F 的入口。写成独立方法而不是塞进 CanHold / Press，
        /// 因为 Water 已经占了长按、Filling2 已经占了短按，混进去会把两套语义搅在一起。
        /// 返回 true 表示这一次按键被水槽消费（成功启动或给出提示）。
        /// </summary>
        public bool StartWash()
        {
            if (held != null) { message = "先放下手里的东西再洗碗。"; return false; }
            if (wash.Running) { message = "水还在响，等盘洗完再按。"; return false; }
            if (!wash.Start()) return false;
            message = "洗碗中；两秒后盘子会出现在手里。";
            return true;
        }
        public Item At(Spot s) => slots[s];
        bool IsHeld(Kind k) => held != null && held.kind == k;
        bool SlotIs(Spot s, Kind k) => At(s) != null && At(s).kind == k;

        /// <summary>手持物对应哪一种食材（加料提示、任务名、罐子余量都要用）。</summary>
        static string HeldFillingName(Item item)
        {
            Ingredient id;
            return item != null && Ingredients.TryFromKind(item.kind, out id) ? Ingredients.Of(id).name : "料";
        }

        public bool CanHold(Spot s)
        {
            if(!CanOperateBusiness)return false;
            if (IsKitchenFridge(s)) return magicFridge.phase == MagicFridgePhase.Loaded || magicFridge.phase == MagicFridgePhase.Working;
            if (!useSharedBowl && CanWorkPlate(At(s))) return true;
            if (s == Spot.Water) return held?.bowlType==BowlType.Terracotta&&IsHeld(Kind.FlourBowl);
            if (s == Spot.Mixing) return CanMix(At(s));
            if (s == Spot.Board || IsStove(s)) {
                // D1b：菜板认土豆／火腿／巧克力，炒锅只认切好的土豆——都由食材表的 prepPath 决定，不再写死 Kind。
                IngredientDef def; int step;
                return held == null && At(s) != null && Ingredients.StepAt(s, At(s).kind, out def, out step);
            }
            if (IsBakingSpot(s)) return FireAt(s) && IsHeld(Kind.Extinguisher);
            return false;
        }
        Item WorkItem(Spot s) => s == Spot.Mixing || s == Spot.Board || IsStove(s) ? At(s) : IsBakingSpot(s) ? CakeInPan(s) : held;
        public float Progress(Spot s)
        {
            if (IsKitchenFridge(s)) return magicFridge.Progress01(config.processingSeconds);
            return CanHold(s) ? (CanWorkPlate(At(s)) ? held.progress/config.processingSeconds : WorkItem(s).progress/ProcessingDuration(WorkItem(s))) : 0;
        }
        public string WorkName(Spot s)
        {
            if (IsKitchenFridge(s)) return "草莓变身中";
            if (CanWorkPlate(At(s))) return "给第 " + TargetIndex(At(s)) + " 份饼添加" + HeldFillingName(held);
            if (s == Spot.Water) return "接水";
            if (s == Spot.Mixing && CanMix(At(s))) return MixWorkName(At(s));
            Item onTable = At(s);
            IngredientDef workDef; int workStep;
            if (onTable != null && Ingredients.StepAt(s, onTable.kind, out workDef, out workStep)) return workDef.stepVerbs[workStep] + workDef.name;
            if (IsBakingSpot(s)) return "灭火";
            return "添加" + HeldFillingName(held);
        }
        public void Work(Spot s, float dt)
        {
            if(!CanOperateBusiness)return;
            if (IsKitchenFridge(s)) { WorkMagicFridge(dt); return; }
            if (!useSharedBowl && CanWorkPlate(At(s))) { WorkPlate(At(s), dt); return; }
            if (s == Spot.Mixing) { WorkMix(At(s), dt); return; }
            if (!CanHold(s)) return;
            Item item = WorkItem(s);
            string task = WorkName(s);
            if (!FinishWork(item, task, dt)) return;
            IngredientDef madeDef; int madeStep;
            switch (s) {
                case Spot.Water: held.kind = Kind.WetBowl; break;
                case Spot.Board:
                case Spot.Stove:
                case Spot.Stove2:
                    if (Ingredients.StepAt(s, item.kind, out madeDef, out madeStep)) item.kind = madeDef.stepKinds[madeStep];
                    break;
                case Spot.Pan:
                case Spot.Pan2: PanState(s).Clear(); break;
            }
            message = task + "完成；先松开 F，再进行下一次操作。";
        }

        public bool CanMix(Item item) => IsHeld(Kind.Mixer) && item != null &&
            (item.kind == Kind.WetBowl&&item.bowlType==BowlType.Terracotta || item.bowlType==BowlType.WhiteFilling&&Ingredients.StepAt(Spot.Mixing, item.kind, out _, out _));

        public string MixWorkName(Item item)
        {
            if (item.kind == Kind.WetBowl) return "搅拌面糊";
            return Ingredients.StepAt(Spot.Mixing, item.kind, out IngredientDef def, out int step)
                ? def.stepVerbs[step] + def.name : "搅拌";
        }

        public void WorkMix(Item item, float dt)
        {
            if (!CanMix(item)) return;
            string task = MixWorkName(item);
            if (!FinishWork(item, task, dt)) return;
            if (item.kind == Kind.WetBowl) item.kind = Kind.Batter;
            else if (Ingredients.StepAt(Spot.Mixing, item.kind, out IngredientDef def, out int step)) item.kind = def.stepKinds[step];
            message = task + "完成；先松开 F，再进行下一次操作。";
        }

        bool FinishWork(Item item, string task, float dt)
        {
            if (item.task != task) { item.task = task; item.progress = 0; }
            item.progress += dt;
            if (item.progress + .0001f < ProcessingDuration(item)) return false;
            item.progress = 0;
            item.task = null;
            return true;
        }
        public bool Press(Spot s)
        {
            if(Business!=null&&(Business.Bankrupt||Business.SaveBlocked||(Business.Closed&&s!=Spot.SupplyWindow))){message=Business.Bankrupt?"小店暂时歇业啦。":"当前不能操作食材。";return false;}
            // M4-D1：开门前禁止交付、收款和招呼下一位；失败不改变任何营业事实。
            if (economy && s == Spot.Delivery && !dayRuntime.dayOpen)
            {
                message = "还没开门营业，先到店门按 F 开门。";
                return false;
            }
            if (s == Spot.PlateShelf && useSharedBowl && At(s) == null)
            {
                message = "这里是脏盘子。先空手对准洗碗水槽按 F，洗好后才有干净盘子。";
                return false;
            }
            if (TryTapFilling(At(s))) return true;
            if (CanHold(s)) return false;
            if(s==Spot.Water&&held?.bowlType==BowlType.WhiteFilling){message="面糊要请陶土碗出场喵！";return false;}
            if (IsKitchenFridge(s)) return PressMagicFridge(s);
            if (IsBakingSpot(s)) {
                BakingPan oven = PanState(s);
                if (oven.Cake == null && IsHeld(Kind.Batter)&&held.bowlType==BowlType.Terracotta) {
                    oven.Cake = new Item(Kind.OpenCake);
                    oven.Elapsed = 0f;
                    if(held.batchServings>1)held.batchServings--;
                    else {held.kind = Kind.Bowl;held.progress=0;held.task=null;held.batchServings=held.selectedServings=1;}
                    message = "已倒入面糊，锅会自动烘饼。可以先去准备配菜。"; return true;
                }
                if (oven.Cake != null && !FireAt(s) && PanPhase(s) >= 2) {
                    if (held != null) { message = "先把手里的东西放下，再出锅。"; return false; }
                    held = oven.Cake;
                    oven.Clear();
                    message = "饼已拿在手上；放进白色圆盘后才能加料和对折，也可先暂放桌上或地上。"; return true;
                }
                message = FireAt(s) ? "拿灭火器，对准起火的锅按住 F。" : oven.Cake != null ? "还没熟；" + (config.bakingStageSeconds * 2).ToString("0.#") + " 秒起可以出锅。" : "需要一盆搅拌好的面糊。";
                return false;
            }
            if (s == Spot.Flour) {
                if (!CanTakeFlour) { message = "面糊要请陶土碗出场喵！"; return false; }
                int portions=Math.Max(1,held.selectedServings);
                if(portions>held.bowlCapacity){message="这只陶土碗本批最多调"+held.bowlCapacity+"份喵。";return false;}
                if (flourStock < portions) { message = "面粉见底啦！去平板「订货」买需要的份数，再到订货窗口收箱喵。"; return false; }
                held.kind = Kind.FlourBowl;
                held.batchServings=portions;
                flourStock-=portions;
                message = "已取面粉，拿到水池接水。";
                return true;
            }
            if (s == Spot.Water) {
                message = "拿已经装好面粉的容器来接水。"; return false;
            }
            IngredientDef shelfDef;
            // M2-E2：正式模式走六架 active shelf 表，旧模式仍走原三架表。
            if ((economy || useSharedBowl ? Ingredients.TryFromFormalShelf(s, out shelfDef) : Ingredients.TryFromShelf(s, out shelfDef))) {
                bool loadIntoBowl = ShelfNeedsSharedBowl(shelfDef);
                if (loadIntoBowl && !HasEmptySharedBowl) { message = "拿空的白色小碗来装" + shelfDef.name + "。"; return false; }
                if (!loadIntoBowl && held != null) { message = "一次只能拿一个物件，先放下手持物。"; return false; }
                int left; shelfStock.TryGetValue(shelfDef.id, out left);
                if (left <= 0) { message = "本次试作的" + Ingredients.RawName(shelfDef.id) + "已用完；按 Esc 重新体验。"; return false; }
                bool readyChocolate = (useChilledFoodLayout || useSharedBowl) && shelfDef.id == Ingredient.Chocolate;
                Kind portion = readyChocolate ? Kind.ChoppedChocolate : shelfDef.rawKind;
                if (loadIntoBowl) SetBowlContents(portion, IsJar(portion) ? 1 : 0);
                else held = new Item(portion);
                shelfStock[shelfDef.id] = left - 1;
                // E2 边界③：零工序原料（肉松、草莓酱）的 prepPath 为空，不能写下标 0 的动作词。
                message = shelfDef.id == Ingredient.Strawberry
                    ? "拿整颗草莓到厨房神奇的冰箱，放入后按住 F 两秒做草莓酱。"
                    : useChilledFoodLayout && shelfDef.id == Ingredient.Cream
                    ? "把淡奶油放到空台面，拿搅拌器对准小碗按住 F 打发。"
                    : shelfDef.NeedsPrep && !readyChocolate
                    ? "把" + Ingredients.RawName(shelfDef.id) + "放到" + Ingredients.SpotName(shelfDef.prepPath[0]) + "，再按住 F " + shelfDef.stepVerbs[0] + "。"
                    : "把" + Ingredients.RawName(shelfDef.id) + "对准盘里的饼" + FillingControl + "加料。";
                return true;
            }
            bool? transferred = useSharedBowl ? TransferSharedBowlAt(s) : null;
            if (transferred.HasValue) return transferred.Value;
            if (s == Spot.Filling2) {
                if (useSharedBowl) { message = "打发好的奶油可以直接用小碗加料。"; return false; }
                // D1b：装罐台。手持打发好的奶油按 F → 奶油罐（一次 5 份）。
                if (held == null) { message = "装罐台上按 F 需要先拿着打发好的奶油。"; return false; }
                IngredientDef jarDef; int jarStep;
                if (!Ingredients.StepAt(s, held.kind, out jarDef, out jarStep)) { message = "这里不是它的加工工位；装罐台只收打发好的奶油。"; return false; }
                held = new Item(jarDef.stepKinds[jarStep]); held.stock = jarDef.jarStock;
                message = "奶油已装罐（" + held.stock + " 份）；对准盘里的饼按住 F 加料。"; return true;
            }
            if (s == Spot.Delivery) {
                if (AutoCustomerFlow && TryCollectPendingPayment()) return true;
                if (WaitingForCustomer && !settled && !served) { message = "顾客正在走向点单台，请稍等。"; return false; }
                if (settled) {
                    // 本单的款已收：按 F 接待下一位客人。
                    if (book.Done) { message = "今天已收工，可以查看今日账本，或开始下一天。"; return false; }
                    if (held != null) { message = "先把手里的东西放下，再招呼客人。"; return false; }
                    settled = false; served = false; waitingTime = 0;
                    message = OrderLine();
                    return true;
                }
                if (AutoCustomerFlow && served) { message = "顾客已收到餐，正在离开。"; return false; }
                if (served) {
                    if (moneyOnTable == 0) { message = "这一单已经结算过啦。"; return false; }
                    if (held != null) { message = "空出手来收小鱼干。"; return false; }
                    string paidBy = CustomerName;
                    int paid = moneyOnTable;
                    if(Business!=null){var payment=Business.data.payments.Find(p=>p.day==BusinessDay&&p.id.EndsWith(":"+book.Current.id,StringComparison.Ordinal));if(payment==null||!Business.Collect(payment.id,paid))return false;}
                    else balance += paid;
                    moneyOnTable = 0;
                    RecordIncome(paid);
                    settled = true; book.Next();
                    FinishBusinessDay();
                    message = "收下了" + paidBy + "的 " + paid + " 条小鱼干。" + (book.Done ? "本日餐费已收齐，日结准备好了。" : "按 F 招呼下一位客人。");
                    return true;
                }
                OrderDef order = book.Current;
                if (order == null) { message = "今天没有客人了。"; return false; }
                int required = useSharedBowl ? 1 : order.CakeCount;
                if (!IsHeld(Kind.Plate) || held.cakes.Count != required) {
                    message = !useSharedBowl && order.CakeCount > 1
                        ? "请交付装齐整单成品的圆盘。"
                        : "需要白色圆盘，盘内装一份已对折的饼。";
                    return false;
                }
                if (held.cakes.Exists(c => c == null || c.kind != Kind.FoldedCake)) { message = "展开饼还不能交付，先按 E 对折。"; return false; }
                deliveredCakes.AddRange(held.cakes);
                if (deliveredCakes.Count < order.CakeCount) {
                    ReleaseDeliveredPlate();
                    message = "已交 " + deliveredCakes.Count + " / " + order.CakeCount + " 盘。请用另一只圆盘送来剩下的蛋烘糕。";
                    return true;
                }
                RatingFacts facts = EvaluateDeliveredCakes(order, deliveredCakes, waitingTime);
                var paymentResult=Business?.Settle(order,deliveredCakes,waitingTime);
                stars = facts.stars;
                review = BuildReview(order, facts);
                // M2-B2：必须在清盘之前把这块盘的食品事实深拷贝进评价快照，
                // 否则 held.cakes.Clear() 之后历史评价里的配料会跟着变空。
                reviews.CurrentMinute=BusinessMinute;
                ReviewEntry entry = reviews.BuildFromCakes(order, facts, deliveredCakes, reviews.Count + 1, review);
                deliveredCakes.Clear();
                reviews.Add(entry);
                // D2c：评价留在「刚交付的这单」上。收钱后 book 会前进到下一单，
                // 评价页若读 book.Current 就会把下一位顾客的名字挂到这一单的评语上。
                rated = order;
                served = true;
                int payable=paymentResult!=null?paymentResult.actual:order.price;
                if (AutoCustomerFlow) {
                    if(payable>0)pendingPayments.Add(new PendingPayment {orderId=paymentResult!=null?paymentResult.id:order.id,customer=order.customer,amount=payable});
                    moneyOnTable += payable;
                } else moneyOnTable = payable;
                if(payable==0&&!AutoCustomerFlow){settled=true;book.Next();FinishBusinessDay();}
                ReleaseDeliveredPlate();
                message = order.customer + "：" + order.takeLine + "　空手按 F 收钱。"; return true;
            }
            if (s == Spot.Trash) {
                if (held == null) { message = "手里没有要丢弃的东西。"; return false; }
                if(held.bowlType==BowlType.Terracotta){if(held.kind==Kind.Bowl){message="陶土碗还要继续用，放回台面喵。";return false;}ClearBowl(held);message="已清空陶土碗，器具保留。";return true;}
                if (held.sharedBowl) {
                    if (HasEmptySharedBowl) { message = "把空碗放回台面，下一次还要用。"; return false; }
                    SetBowlContents(Kind.SmallBowl);
                    message = "已倒掉碗里的材料，空碗可以继续使用。"; return true;
                }
                if (IsHeld(Kind.Mixer) || IsHeld(Kind.Extinguisher) || IsHeld(Kind.Bowl)) { message = "工具可以放回台面，先留着。"; return false; }
                if (IsHeld(Kind.Plate)) { TrashedFoldedCakeCount += CountFoldedCakes(held); held.cakes.Clear(); message = "盘内食物已丢弃，盘子保留。"; return true; }
                if (IsHeld(Kind.FoldedCake)) { TrashedFoldedCakeCount++; held = null; message = "对折饼已丢进回收点。"; return true; }
                if (IsHeld(Kind.FlourBowl) || IsHeld(Kind.WetBowl) || IsHeld(Kind.Batter)) { held.kind = Kind.Bowl; held.progress = 0; held.task = null; }
                else held = null;
                message = "已经丢弃；消耗的原料不会退回。"; return true;
            }
            if (s == Spot.SupplyWindow) {
                // M2-U2：补货窗只做「对箱按 F 收货」这一个动作，不承担下单（下单在平板）。
                if (!economy) { message = "旧试作模式没有订货箱。"; return false; }
                if (!commerce.BoxWaiting) { message = "现在没有待收的箱子；订货要先在平板的「订货」里下单。"; return false; }
                string why;
                if (!commerce.TryReceiveBox(out why)) { message = why; return false; }
                message = "这一车原料已经上架了，箱子收走。"; return true;
            }
            Item slot = At(s);
            if (slot != null && slot.kind == Kind.Plate && IsCake(held)) return PutInPlate(slot);
            if (IsHeld(Kind.Plate) && IsCake(slot)) {
                if (!PutCakeInHeldPlate(slot)) return false;
                slots[s] = null;
                return true;
            }
            if (slot != null && slot.kind == Kind.OpenCake && IsHeld(Kind.CookedPotato)) {
                message = "这是桌上单独放的饼。先把饼放进白色圆盘，才能加料和对折。"; return false;
            }
            if (slot == null && held != null) { slots[s] = held; held = null; message = s == Spot.ExtinguisherShelf ? "已放到墙边；对准它按 F 可以拿回。" : "已放到台面；对准它按 F 可以拿回。"; return true; }
            if (slot != null && held == null) { held = slot; slots[s] = null; message = "拿起了" + held.Name; return true; }
            message = slot != null ? "这里已有物件，先空出手或换一个台面。" : "这里是空的；可以放手持物。"; return false;
        }
        void ReleaseDeliveredPlate()
        {
            Item emptyPlate = held;
            held = null;
            emptyPlate.cakes.Clear();
            if (!economy && !(useSharedBowl && Order.CakeCount > 1) && !ReturnItem(emptyPlate, Spot.PlateShelf)) held = emptyPlate;
        }

        bool TryFitCake(Item plate)
        {
            if (plate.cakes.Count < PlateCapacity) return true;
            message = useSharedBowl ? "一只圆盘只能装一份蛋烘糕，请再拿一只圆盘。" : "圆盘最多装两份。";
            return false;
        }

        bool ShelfNeedsSharedBowl(IngredientDef ingredient) => useSharedBowl &&
            ingredient.id != Ingredient.Potato && ingredient.id != Ingredient.Ham && ingredient.id != Ingredient.Strawberry;

        void SetBowlContents(Kind kind, int stock = 0)
        {
            held.batchServings=held.selectedServings=1;
            held.kind = kind;
            held.stock = stock;
            held.progress = 0f;
            held.task = null;
        }

        bool? TransferSharedBowlAt(Spot spot)
        {
            if (spot != Spot.Board && !IsStove(spot)) return null;
            Item portion = At(spot);
            if (portion == null && IsStove(spot) && held?.sharedBowl == true && held.kind == Kind.CutPotato)
            {
                slots[spot] = new Item(Kind.CutPotato);
                SetBowlContents(Kind.SmallBowl);
                message = "土豆丝已倒进锅里。放下空碗后按住 F 炒熟。";
                return true;
            }

            if (!IsPreparedPortion(spot, portion)) return null;
            if (!HasEmptySharedBowl) { message = "拿空的白色小碗来装" + portion.Name.TrimEnd('碗') + "。"; return false; }
            SetBowlContents(portion.kind);
            slots[spot] = null;
            message = "已装入小碗。";
            return true;
        }

        static bool IsPreparedPortion(Spot spot, Item portion) => portion != null && (spot == Spot.Board
            ? portion.kind == Kind.CutPotato || portion.kind == Kind.ChoppedHam || portion.kind == Kind.ChoppedChocolate
            : IsStove(spot) && portion.kind == Kind.CookedPotato);

        bool ReturnItem(Item item, Spot preferred)
        {
            Spot[] surfaces = { preferred, Spot.Spare, Spot.Filling2, Spot.Filling, Spot.BowlShelf, Spot.ToolShelf, Spot.Mixing, Spot.Board, Spot.Stove, Spot.ExtinguisherShelf };
            foreach (Spot s in surfaces) if (At(s) == null) { slots[s] = item; return true; }
            return false;
        }
        public bool Fold(Spot s)
        {
            return FoldPlate(At(s));
        }
        public bool PutCakeInHeldPlate(Item cake)
        {
            if (!IsHeld(Kind.Plate) || !IsCake(cake)) return false;
            if (!TryFitCake(held)) return false;
            held.cakes.Add(cake);
            message = "饼已装盘；把盘子放在台面上，就能拿配菜来加料。";
            return true;
        }
        public static bool IsCake(Item i) => i != null && (i.kind == Kind.OpenCake || i.kind == Kind.FoldedCake);
        public Item OpenInPlate(Item plate) => plate != null && plate.kind == Kind.Plate ? plate.cakes.Find(c => c.kind == Kind.OpenCake) : null;
        public static bool IsJar(Kind k) => k == Kind.FlossJar || k == Kind.StrawberryJar || k == Kind.CreamJar;

        /// <summary>
        /// D1c：加料目标锁死为「第一份未对折的饼」，返回 1 基序号（0 表示盘内没有展开饼）。
        /// ORDER-03 是两饼同盘，若不锁死，玩家没法知道手里的料会落到哪一份上。
        /// </summary>
        public static int TargetIndex(Item plate)
        {
            if (plate == null || plate.kind != Kind.Plate) return 0;
            return plate.cakes.FindIndex(c => c.kind == Kind.OpenCake) + 1;
        }

        /// <summary>D1c：现在不能加料的原因，null 表示可以加。只读，不产生副作用，HUD 每帧调用安全。</summary>
        public string AddFillingReason(Item plate)
        {
            Item target = OpenInPlate(plate);
            if (target == null) return plate != null && plate.kind == Kind.Plate && plate.cakes.Count > 0 ? "盘里的饼都折好了，不能再加料。" : null;
            if (held == null) return null;
            if (useSharedBowl && !held.sharedBowl) return "要用白色小碗装好配料，再给饼加料。";
            Ingredient added;
            if (!Ingredients.TryFromKind(held.kind, out added)) return "手里的东西不能当配菜。";
            IngredientDef def = Ingredients.Of(added);
            // 只认 readyKind：生土豆、生火腿、没打发的淡奶油都不能直接上饼。
            if (!IsReadyFilling(def)) return def.name + "还没加工好，先取" + def.name + "去" + Ingredients.SpotName(def.prepPath[0]) + "。";
            if (IsJar(held.kind) && held.stock <= 0) return "罐子空了，先换一罐。";
            return null;
        }

        /// <summary>
        /// D1c：重复加同一种料不硬拦，只提醒。
        /// 原因是 M0 冻结断言（KitchenChecks 第 72-78 行）要求同一份饼连加两次熟土豆丝后 `fillings==2`，
        /// 硬去重会让那条用例变红；而「加了重复料交付时算错配」由 D2a 的 `Matched` 多重集比较兜住。
        /// </summary>
        public string DuplicateWarning(Item plate)
        {
            Item target = OpenInPlate(plate);
            Ingredient added;
            if (target == null || held == null || !Ingredients.TryFromKind(held.kind, out added)) return null;
            if (!IsReadyFilling(Ingredients.Of(added))) return null;
            return target.Has(added) ? "第 " + TargetIndex(plate) + " 份饼已经有" + Ingredients.Of(added).name + "了；加重复的料交付时算错配。" : null;
        }

        /// <summary>D1b：任何已经加工好的食材都能往盘里展开饼上加，不再写死土豆丝。D1c：加了去重。</summary>
        public bool CanHoldFilling(Item plate) => !useSharedBowl && CanWorkPlate(plate);
        string FillingControl => useSharedBowl ? "按 F " : "按住 F ";

        public bool TryTapFilling(Item plate)
        {
            if (!useSharedBowl || !CanWorkPlate(plate)) return false;
            AddFilling(plate);
            return true;
        }

        public bool CanWorkPlate(Item plate) => held != null && OpenInPlate(plate) != null && AddFillingReason(plate) == null;
        bool IsReadyFilling(IngredientDef def) => def.readyKind == held.kind ||
            (useChilledFoodLayout || useSharedBowl) && def.id == Ingredient.Cream && held.kind == Kind.WhippedCream;
        public bool PutInPlate(Item plate)
        {
            if (plate == null || plate.kind != Kind.Plate || !IsCake(held)) return false;
            if (!TryFitCake(plate)) return false;
            plate.cakes.Add(held); held = null;
            message = "饼已装盘。拿加工好的配料，对准盘子" + FillingControl + "加料，再按 E 对折。"; return true;
        }
        public void WorkPlate(Item plate, float dt)
        {
            if (!CanHoldFilling(plate) || !FinishWork(held, "添加" + HeldFillingName(held), dt)) return;
            AddFilling(plate);
        }

        void AddFilling(Item plate)
        {
            int target = TargetIndex(plate);
            Item cake = OpenInPlate(plate);
            Ingredients.TryFromKind(held.kind, out Ingredient added);
            cake.contents.Add(added);
            if (useSharedBowl) {
                SetBowlContents(Kind.SmallBowl);
                message = "第 " + target + " 份饼已加好配料，小碗可以继续使用。";
                return;
            }
            if (IsJar(held.kind)) {
                // 罐类用完一份还有剩，用到空才变空碗（策划案：奶油罐一次 5 份、酱罐 20 份）。
                held.stock--;
                held.progress = 0; held.task = null;
                if (held.stock > 0) {
                    message = "第 " + target + " 份饼已加好" + Ingredients.Describe(cake != null ? cake.contents : null) + "；" + held.JarName() + "，还能加 " + held.stock + " 份。" + (DuplicateWarning(plate) ?? "");
                    return;
                }
                held.kind = Kind.SmallBowl; held.stock = 0;
                message = "第 " + target + " 份饼已加好" + Ingredients.Describe(cake != null ? cake.contents : null) + "；罐子空了，放下空碗再按 E 对折。";
                return;
            }
            held.kind = Kind.SmallBowl; held.progress = 0; held.task = null;
            message = "第 " + target + " 份饼已加好" + Ingredients.Describe(cake != null ? cake.contents : null) + "。放下空碗，对准盘子按 E 对折。";
        }
        public bool FoldPlate(Item plate)
        {
            Item cake = OpenInPlate(plate);
            if (cake == null) { message = "只有白色圆盘里的展开饼才能对折；手上、桌上或地上的散饼都要先装盘。"; return false; }
            cake.kind = Kind.FoldedCake;
            message = "盘里的饼已对折，不能再加料；拿起圆盘去交付。"; return true;
        }
        public string ItemHint(Item item)
        {
            if (CanWorkPlate(item)) return FillingControl + "· 给第 " + TargetIndex(item) + " 份饼加料" +
                (useSharedBowl ? "" : "（" + config.processingSeconds.ToString("0.#") + " 秒）") + "　／　E 对折";
            if (item != null && item.kind == Kind.Plate && IsCake(held)) return "F · 把手里的饼放进圆盘";
            if (IsHeld(Kind.Plate) && IsCake(item)) return "F · 把饼装上手持圆盘";
            if (item != null && item.kind == Kind.Plate && OpenInPlate(item) != null) {
                // D1c：加不了料时把原因直接说给玩家，而不是让他对着提示条空按。
                string reason = AddFillingReason(item);
                if (held != null && reason != null) return reason;
                string ready = Ingredients.Describe(OpenInPlate(item).contents);
                string duplicate = DuplicateWarning(item);
                if (duplicate != null) return duplicate;
                return "F 拿盘子　／　给第 " + TargetIndex(item) + " 份饼加料（已加 " + ready + "）　／　E 对折";
            }
            if (item != null && item.kind == Kind.OpenCake) return "F 拿起饼；先装进圆盘，才能加料和对折";
            return item == null ? "空位置" : "空手 F · 拿起" + item.Name;
        }
        /// <summary>
        /// M4-D3：首日结束后的内存结转。只清日用状态和当日账本；
        /// 余额、常温/冷冻库存、已解锁配方、评价、排行和店铺档案保持不变。
        /// 次日只到 PreOpen，不生成顾客或订单。
        /// </summary>
        public bool BeginNextDay()
        {
            if (!economy || book == null || book.index < book.orders.Length || Business==null || !Business.Closed || Business.Bankrupt || Business.SaveBlocked)
                return false;

            deliveredCakes.Clear();
            slots.Clear();
            onFloor.Clear();
            foreach (Spot spot in Enum.GetValues(typeof(Spot))) slots[spot] = null;
            ResetPermanentBowls();
            slots[Spot.ToolShelf] = new Item(Kind.Mixer);
            slots[Spot.PlateShelf] = useSharedBowl ? null : new Item(Kind.Plate);
            slots[Spot.ExtinguisherShelf] = new Item(Kind.Extinguisher);

            firstPan.Clear();
            secondPan.Clear();
            held = null;
            waitingTime = 0f;
            moneyOnTable = 0;
            stars = 0;
            served = false;
            settled = false;
            review = "";
            TodayReceipts = 0;
            TodayPurchases = 0;
            TeachingCost = 0;
            TrashedFoldedCakeCount = 0;
            wash.Reset();
            magicFridge.ResetDay();
            rated = null;
            book.Reset();

            dayRuntime.dayIndex = Math.Max(1, dayRuntime.dayIndex) + 1;
            BusinessElapsedSeconds=0;
            dayRuntime.dayOpen = false;
            dayRuntime.openedOnce = false;
            if (commerce != null) commerce.BeginNextDay();
            Business.StartDay(InventoryAssetValue());
            book.Replace(BusinessMenu.Generate(this));
            reviews.BeginDay(Business.data.runId+":day:"+BusinessDay,BusinessDay);
            message = "开店前：库存余量与待收货已保留，准备好后到店门开门。";
            return true;
        }

        /// <summary>M4-D1：确认选猫后进入开店前；只初始化当日事实，不碰库存与订单。</summary>
        public void BeginPreOpenDay()
        {
            if (!economy) return;
            dayRuntime.dayIndex = Math.Max(1, dayRuntime.dayIndex);
            dayRuntime.dayOpen = false;
            dayRuntime.openedOnce = false;
        }

        /// <summary>
        /// M4-D1：唯一的开门写入点，由 KitchenGame.TryOpenDoor 调用。
        /// 旧模式没有开店前，直接视为已开门；经济模式一天只成功一次。
        /// </summary>
        public bool TryOpenDay()
        {
            if (!economy)
            {
                dayRuntime.dayOpen = true;
                return true;
            }
            if (dayRuntime.dayOpen || dayRuntime.openedOnce) return false;
            dayRuntime.dayOpen = true;
            dayRuntime.openedOnce = true;
            return true;
        }

        /// <summary>M4-D1/D3：仅供开门和次日流程使用的显式写入口。</summary>
        public void SetBusinessOpen(bool open)
        {
            dayRuntime.dayOpen = open;
            if (open) dayRuntime.openedOnce = true;
        }

        /// <summary>M4-T3：成功下单的唯一采购记账口；余额已经由 CommerceState 扣除。</summary>
        public void RecordPurchase(int amount)
        {
            if (amount <= 0) return;
            TodayPurchases += amount;
        }

        /// <summary>M4-T3：练习耗用只记成本，不额外扣余额；一次性调用由首日清理保证。</summary>
        public void RecordTeachingCost(int amount)
        {
            if (amount <= 0) return;
            TeachingCost += amount;
        }

        /// <summary>M4-T3：实收唯一入口；未收款的 moneyOnTable 不计入今日收入。</summary>
        public void RecordIncome(int amount)
        {
            if (amount <= 0) return;
            TodayReceipts += amount;
        }

        /// <summary>M4-F2：日结只清神奇冰箱的加工态；台面/手持的通用清理由 D3 的跨日流程负责。</summary>
        public void ClearMagicFridgeForDayEnd()
        {
            magicFridge.ResetDay();
        }

        /// <summary>
        /// M4-T2：练习完成/跳过后只回收本次练习产生的动态物件，恢复工位和器皿。
        /// 不动 flourStock / shelfStock / coldStock / 余额 / 订单 / 评价；已取出的原料视为教学耗用，
        /// 未取出的库存也不回补。开门第一单必须另做一份。
        /// </summary>
        public void ClearPracticeItems()
        {
            if (!economy) return;
            held = null;
            if (onFloor != null) onFloor.Clear();
            if (slots != null)
            {
                foreach (Spot spot in Enum.GetValues(typeof(Spot))) slots[spot] = null;
                ResetPermanentBowls();
                slots[Spot.ToolShelf] = new Item(Kind.Mixer);
                slots[Spot.PlateShelf] = useSharedBowl ? null : new Item(Kind.Plate);
                slots[Spot.ExtinguisherShelf] = new Item(Kind.Extinguisher);
            }
            firstPan.Clear();
            secondPan.Clear();
            wash.Reset();
            message = "练习结束：练习物件已回收，工位和器皿已恢复；消耗的原料不会退回。";
        }

        static int CountFoldedCakes(Item plate)
        {
            if (plate == null || plate.cakes == null) return 0;
            int count = 0;
            for (int i = 0; i < plate.cakes.Count; i++)
                if (plate.cakes[i] != null && plate.cakes[i].kind == Kind.FoldedCake) count++;
            return count;
        }

        bool HasEmptyMagicBowl
        {
            get
            {
                if (held == null) return false;
                bool bowl = held.kind == Kind.SmallBowl && held.sharedBowl;
                if (!bowl && !useSharedBowl) bowl = held.kind == Kind.Bowl;
                return bowl && held.contents.Count == 0 && held.cakes.Count == 0;
            }
        }

        string MagicFridgeHint()
        {
            if (magicFridge.phase == MagicFridgePhase.Done)
                return HasEmptyMagicBowl ? "F · 接一份草莓酱" : "快拿白色空配料碗，草莓酱在等您！";
            if (magicFridge.phase == MagicFridgePhase.Loaded || magicFridge.phase == MagicFridgePhase.Working)
                return "按住 F · 草莓变身中……";
            if (held == null) return "先拿一颗整颗草莓";
            if (held.kind == Kind.Strawberry) return "F · 送草莓进去！";
            return "这个魔法只认整颗草莓喵";
        }

        bool PressMagicFridge(Spot s)
        {
            if (magicFridge.phase == MagicFridgePhase.Idle)
            {
                string reason;
                if (magicFridge.TryInsert(held, out reason))
                {
                    held = null;
                    message = "草莓送进去了，按住 F 两秒。";
                    return true;
                }
                message = reason;
                return false;
            }
            if (magicFridge.phase == MagicFridgePhase.Done)
            {
                if (!HasEmptyMagicBowl)
                {
                    message = "快拿白色空配料碗，草莓酱在等您！";
                    return false;
                }
                Item jam;
                string reason;
                if (magicFridge.TryTake(out jam, out reason))
                {
                    if (held.sharedBowl) { held.kind = jam.kind; held.stock = 1; } else held = jam;
                    message = "铛铛！草莓酱变好啦！";
                    return true;
                }
                message = reason;
                return false;
            }
            message = "按住 F 让草莓变身。";
            return false;
        }

        void WorkMagicFridge(float dt)
        {
            magicFridge.Work(dt, config.processingSeconds);
            message = magicFridge.phase == MagicFridgePhase.Done
                ? "铛铛！草莓酱变好啦！快拿空小碗接住。"
                : "草莓变身中……";
        }

        public string Hint(Spot s)
        {
            if (economy && IsColdStorageEntry(s)) return "F · 打开冷冻柜";
            if (economy && IsKitchenFridge(s)) return MagicFridgeHint();
            if (s == Spot.PlateShelf && useSharedBowl && At(s) == null) return "脏盘子 · 空手到洗碗水槽按 F 洗盘";
            if (s == Spot.Flour) return flourStock <= 0 ? "面粉已用完" : CanTakeFlour ? "F · 取面粉" : "面糊要请空陶土碗出场喵！";
            if (CanHold(s)) return "按住 F · " + WorkName(s) + "（松开保留进度）";
            if (IsBakingSpot(s)) return CakeInPan(s) == null ? IsHeld(Kind.Batter) ? "F · 倒入面糊" : "拿搅拌好的面糊来烘饼" : FireAt(s) ? "拿灭火器 · 按住 F 灭火" : PanPhase(s) >= 2 ? "空手 F · 把饼拿在手上" : "正在自动烘饼，可先加工" + Ingredients.Of(Ingredient.Potato).name;
            if (s == Spot.Delivery) return economy && !dayRuntime.dayOpen ? "还没开门营业；先到店门按 F 开门" : settled ? book.Done ? "订单已完成" : "空手 F · 招呼下一位客人" : served ? "空手 F · 收起 " + moneyOnTable + " 小鱼干" : "F · 交付圆盘内的一份成品";
            if (s == Spot.Trash) return "F · 丢弃手里的材料／食物";
            // M2-U2：补货窗的提示分「有箱 / 没箱」两态，没箱时直接指向平板下单。
            if (s == Spot.SupplyWindow) return commerce.BoxWaiting ? "空手 F · 收取订货箱（" + commerce.Box.TotalLines + " 种原料）" : "现在没有待收的箱子；在平板「订货」里下单";
            // M2-W1：水槽提示要能反映三种状态，玩家才知道「按了没反应」是为什么。
            if (s == Spot.DishSink) {
                if (wash.Running) return "洗碗中 · 还剩 " + wash.Remaining.ToString("0.0") + " 秒";
                if (held != null) return "先放下手里的东西再洗碗";
                return "空手 F · 洗一个干净圆盘（2 秒）";
            }
            IngredientDef shelfHint;
            if (economy || useSharedBowl ? Ingredients.TryFromFormalShelf(s, out shelfHint) : Ingredients.TryFromShelf(s, out shelfHint))
                return (ShelfNeedsSharedBowl(shelfHint) ? "拿空碗 · F 装" : "空手 F · 拿") + Ingredients.RawName(shelfHint.id);
            Item slot = At(s);
            if (useSharedBowl && IsPreparedPortion(s, slot))
                return HasEmptySharedBowl ? "F · 装入小碗" : "拿空的白色小碗来装";
            if (IsHeld(Kind.Plate) && IsCake(slot)) return "F · 把饼装上手持圆盘";
            if (slot != null && (slot.kind == Kind.OpenCake || slot.kind == Kind.Plate)) return ItemHint(slot);
            return slot != null ? held == null ? "F · 拿起" + slot.Name : "台面已有 " + slot.Name : held != null ? "F · 放下" + held.Name : "空台面";
        }
        public string NextStep()
        {
            if (AllOrdersDone) return "本日已收工，可以查看今日账本或开始下一天。";
            if (Finished && !book.Done) return "这一单结算完了；到出餐口按 F 招呼下一位客人（" + CustomerName + "）。";
            if (served) return "顾客已付款，空出手到出餐口按 F 收小鱼干。";
            if (FireAt(Spot.Pan) || FireAt(Spot.Pan2)) return "锅起火了！拿灭火器，对准起火的饼锅按住 F。";
            if (PanPhase(Spot.Pan) >= 2 || PanPhase(Spot.Pan2) >= 2) return "饼熟啦！先放下手持物，到饼锅按 F 出锅。";
            string potato = Ingredients.Of(Ingredient.Potato).name;
            string readyPotato = Ingredients.Of(Ingredient.Potato).readyName;
            foreach (Item i in AllItems()) if (i != null && i.kind == Kind.Plate && i.cakes.Count > 0) {
                Item open = OpenInPlate(i);
                if (open == null) return "拿起装好对折饼的白色圆盘，到右侧出餐口交付。";
                if (open.fillings > 0) return potato + "已加好，对准盘里的饼按 E 对折。";
                return IsHeld(Kind.Plate) ? "先放下盘子，再拿" + readyPotato + "来加料。" : "拿" + readyPotato + "，对准装着展开饼的圆盘" + FillingControl + "加料。";
            }
            foreach (Item i in AllItems()) if (IsCake(i)) return "饼要先装进白色圆盘，才能加料和对折；可先把桌上或地上的饼拿回来。";
            if (CakeInPan(Spot.Pan) != null || CakeInPan(Spot.Pan2) != null) return "加工" + potato + "：取土豆 → 菜板切丝 → 炒锅炒熟。留意饼锅！";
            foreach (Item i in AllItems()) if (i.kind == Kind.Batter) return "放下搅拌器，拿面糊到右侧饼锅按 F 倒糊。";
            foreach (Item i in AllItems()) if (i.kind == Kind.WetBowl) return "把装好面粉和水的容器放在台面上，拿搅拌器对准按住 F。";
            if (IsHeld(Kind.FlourBowl)) return "拿装好面粉的容器到水池，按住 F 接水。";
            return "拿起陶土面糊碗 → 取面粉 → 接水 → 用搅拌器搅拌。白色小碗用于备" + potato + "。";
        }
        IEnumerable<Item> AllItems()
        {
            if (held != null) yield return held;
            foreach (Item i in slots.Values) if (i != null) yield return i;
            foreach (Item i in onFloor) if (i != null) yield return i;
        }
    }
}

