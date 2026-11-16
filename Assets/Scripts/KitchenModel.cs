using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    public enum Kind { Bowl, FlourBowl, WetBowl, Batter, Mixer, Potato, CutPotato, CookedPotato, SmallBowl, OpenCake, FoldedCake, Plate, Extinguisher, Ham, ChoppedHam, FlossJar, StrawberryJar, Chocolate, ChoppedChocolate, CreamBottle, WhippedCream, CreamJar }
    public enum Spot { Flour, BowlShelf, Water, Mixing, PotatoShelf, HamShelf, ChocolateShelf, Board, Stove, Pan, Filling, Filling2, PlateShelf, Delivery, ToolShelf, Spare, ExtinguisherShelf, Trash }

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

        public IngredientDef(Ingredient id, string name, string readyName, Kind rawKind, Spot[] prepPath, Kind[] stepKinds, string[] stepVerbs, int initialStock, int jarStock)
        {
            this.id = id; this.name = name; this.readyName = readyName; this.rawKind = rawKind;
            this.prepPath = prepPath; this.stepKinds = stepKinds; this.stepVerbs = stepVerbs;
            this.initialStock = initialStock; this.jarStock = jarStock;
        }

        public bool NeedsPrep { get { return prepPath.Length > 0; } }
        public Kind readyKind { get { return stepKinds.Length > 0 ? stepKinds[stepKinds.Length - 1] : rawKind; } }

        /// <summary>这个工位在加工路径上的第几步；不经过该工位返回 -1。</summary>
        public int StepAt(Spot spot)
        {
            for (int i = 0; i < prepPath.Length; i++) if (prepPath[i] == spot) return i;
            return -1;
        }

        public Kind[] AllKinds
        {
            get {
                var list = new List<Kind>(stepKinds.Length + 1) { rawKind };
                list.AddRange(stepKinds);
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
            new IngredientDef(Ingredient.Strawberry, "草莓酱",   "草莓酱",     Kind.StrawberryJar, new Spot[0],                     new Kind[0],                                new string[0],         20, 20),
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

        public static bool TryFromShelf(Spot spot, out IngredientDef def)
        {
            Ingredient id;
            if (shelf.TryGetValue(spot, out id)) { def = Of(id); return true; }
            def = null; return false;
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
        public float progress;
        public string task;
        public bool burnt;
        public readonly List<Ingredient> contents = new List<Ingredient>();  // 取代旧的 int fillings
        public int stock;                                                    // 罐类余量；非罐类恒为 0
        public readonly List<Item> cakes = new List<Item>();
        public Item(Kind value) { kind = value; }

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
                    case Kind.Bowl: return "空铁盆";
                    case Kind.FlourBowl: return "装面粉的盆";
                    case Kind.WetBowl: return "待搅拌的粉和水";
                    case Kind.Batter: return "一盆面糊";
                    case Kind.Mixer: return "搅拌器";
                    case Kind.Potato: return "土豆";
                    case Kind.Ham: return "火腿";
                    case Kind.Chocolate: return "巧克力";
                    case Kind.CreamBottle: return "淡奶油瓶";
                    case Kind.WhippedCream: return "打发好的奶油";
                    case Kind.CutPotato:
                    case Kind.CookedPotato:
                    case Kind.ChoppedHam:
                    case Kind.ChoppedChocolate: return BowlName(kind);
                    case Kind.FlossJar:
                    case Kind.StrawberryJar:
                    case Kind.CreamJar: return JarName();
                    case Kind.SmallBowl: return "空小碗";
                    case Kind.OpenCake: return (burnt ? "焦饼" : "熟饼") + " · " + Ingredients.Describe(contents);
                    case Kind.FoldedCake: return (burnt ? "焦" : "") + "对折饼 · " + Ingredients.Describe(contents);
                    case Kind.Plate: return cakes.Count == 0 ? "白色空方盘" : "白色方盘 · " + cakes.Count + " 份饼（" + (cakes.Exists(c => c.kind == Kind.OpenCake) ? "有待对折" : "已对折") + "）";
                    case Kind.Extinguisher: return "灭火器";
                    default: return kind.ToString();
                }
            }
        }
    }

    [Serializable] public class PrototypeConfig
    {
        public float processingSeconds = 2;
        public float bakingStageSeconds = 8;
        public float waitPenaltySeconds = 180;
        public int initialBalance = 200;
        public int orderPrice = 100;
        /// <summary>
        /// 试作期每种货架食材只放这么几份（策划案正式首批是各 20，见 IngredientDef.initialStock；
        /// 试作只够做一单，采购/补货归 M2）。M0 断言 potatoStock==4 依赖这个值。
        /// </summary>
        public int prototypeShelfStock = 4;
    }

    public class KitchenModel
    {
        public readonly PrototypeConfig config;
        public readonly Dictionary<Spot, Item> slots = new Dictionary<Spot, Item>();
        public readonly List<Item> onFloor = new List<Item>();
        public Item held;
        public Item pan;
        public float bakeTime, waitingTime;
        public int flourStock, balance, moneyOnTable, stars;
        /// <summary>D1b：每种货架食材的剩余份数。加火腿架／巧克力架只是多两个键。</summary>
        public readonly Dictionary<Ingredient, int> shelfStock = new Dictionary<Ingredient, int>();
        /// <summary>兼容属性：M0 的断言还在读 potatoStock（等价于 shelfStock[Potato]）。</summary>
        public int potatoStock {
            get { int n; return shelfStock.TryGetValue(Ingredient.Potato, out n) ? n : 0; }
            set { shelfStock[Ingredient.Potato] = value; }
        }
        public bool served, reviewRead;
        public string message = "周一困来点单了：一份" + Ingredients.Of(Ingredient.Potato).name + "蛋烘糕。";
        public string review = "";
        public KitchenModel(PrototypeConfig settings = null) { config = settings ?? new PrototypeConfig(); Reset(); }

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
            slots.Clear(); onFloor.Clear(); foreach (Spot s in Enum.GetValues(typeof(Spot))) slots[s] = null;
            slots[Spot.BowlShelf] = new Item(Kind.Bowl);
            slots[Spot.ToolShelf] = new Item(Kind.Mixer);
            slots[Spot.PlateShelf] = new Item(Kind.Plate);
            slots[Spot.ExtinguisherShelf] = new Item(Kind.Extinguisher);
            held = pan = null; bakeTime = waitingTime = 0; flourStock = 8;
            shelfStock.Clear();
            foreach (IngredientDef def in Ingredients.All) shelfStock[def.id] = config.prototypeShelfStock;
            balance = config.initialBalance; moneyOnTable = stars = 0; served = reviewRead = false; review = "";
            message = "周一困来点单了：一份" + Ingredients.Of(Ingredient.Potato).name + "蛋烘糕。";
        }
        public string PanStage {
            get {
                if (pan == null) return "空锅";
                float t = bakeTime / config.bakingStageSeconds;
                return t < 1 ? "倒糊转锅" : t < 2 ? "起泡 · 未熟" : t < 3 ? "熟了 · 及时出锅" : t < 4 ? "已经焦了 · 可出锅" : "起火 · 需要灭火";
            }
        }
        public bool IsFire => pan != null && bakeTime >= config.bakingStageSeconds * 4;
        public bool Pouring => pan != null && bakeTime < config.bakingStageSeconds;
        public bool Finished => served && moneyOnTable == 0;
        public void Tick(float dt, bool paused)
        {
            if (paused) return;
            if (!served) waitingTime += dt;
            if (pan != null) { bakeTime += dt; pan.burnt = bakeTime >= config.bakingStageSeconds * 3; }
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
            if (CanWorkPlate(At(s))) return true;
            if (s == Spot.Flour) return IsHeld(Kind.Bowl) && flourStock > 0;
            if (s == Spot.Water) return IsHeld(Kind.FlourBowl);
            if (s == Spot.Mixing) {
                if (IsHeld(Kind.Mixer) && SlotIs(s, Kind.WetBowl)) return true;   // 面粉＋水→面糊，走的是面糊专用流程，不在食材表里
                IngredientDef mixDef; int mixStep;
                return IsHeld(Kind.Mixer) && At(s) != null && Ingredients.StepAt(s, At(s).kind, out mixDef, out mixStep);
            }
            if (s == Spot.Board || s == Spot.Stove) {
                // D1b：菜板认土豆／火腿／巧克力，炒锅只认切好的土豆——都由食材表的 prepPath 决定，不再写死 Kind。
                IngredientDef def; int step;
                return held == null && At(s) != null && Ingredients.StepAt(s, At(s).kind, out def, out step);
            }
            if (s == Spot.Pan) return IsFire && IsHeld(Kind.Extinguisher);
            return false;
        }
        Item WorkItem(Spot s) => s == Spot.Mixing || s == Spot.Board || s == Spot.Stove ? At(s) : s == Spot.Pan ? pan : held;
        public float Progress(Spot s) => CanHold(s) ? (CanWorkPlate(At(s)) ? held.progress : WorkItem(s).progress) / config.processingSeconds : 0;
        public string WorkName(Spot s)
        {
            if (CanWorkPlate(At(s))) return "给第 " + TargetIndex(At(s)) + " 份饼添加" + HeldFillingName(held);
            if (s == Spot.Flour) return "取面粉";
            if (s == Spot.Water) return "接水";
            if (s == Spot.Mixing && IsHeld(Kind.Mixer) && SlotIs(s, Kind.WetBowl)) return "搅拌面糊";
            Item onTable = At(s);
            IngredientDef workDef; int workStep;
            if (onTable != null && Ingredients.StepAt(s, onTable.kind, out workDef, out workStep)) return workDef.stepVerbs[workStep] + workDef.name;
            if (s == Spot.Pan) return "灭火";
            return "添加" + HeldFillingName(held);
        }
        public void Work(Spot s, float dt)
        {
            if (CanWorkPlate(At(s))) { WorkPlate(At(s), dt); return; }
            if (!CanHold(s)) return;
            Item item = WorkItem(s);
            string task = WorkName(s);
            if (item.task != task) { item.task = task; item.progress = 0; }
            item.progress += dt;
            if (item.progress + .0001f < config.processingSeconds) return;
            item.progress = 0; item.task = null;
            IngredientDef madeDef; int madeStep;
            switch (s) {
                case Spot.Flour: held.kind = Kind.FlourBowl; flourStock--; break;
                case Spot.Water: held.kind = Kind.WetBowl; break;
                case Spot.Mixing:
                    if (SlotIs(s, Kind.WetBowl)) item.kind = Kind.Batter;
                    else if (Ingredients.StepAt(s, item.kind, out madeDef, out madeStep)) item.kind = madeDef.stepKinds[madeStep];
                    break;
                case Spot.Board:
                case Spot.Stove:
                    if (Ingredients.StepAt(s, item.kind, out madeDef, out madeStep)) item.kind = madeDef.stepKinds[madeStep];
                    break;
                case Spot.Pan: pan = null; bakeTime = 0; break;
            }
            message = task + "完成；先松开 F，再进行下一次操作。";
        }
        public bool Press(Spot s)
        {
            if (CanHold(s)) return false;
            if (s == Spot.Pan) {
                if (pan == null && IsHeld(Kind.Batter)) {
                    pan = new Item(Kind.OpenCake); bakeTime = 0; held.kind = Kind.Bowl;
                    message = "自动倒糊转锅中；结束后可以去加工配菜。"; return true;
                }
                if (pan != null && !IsFire && bakeTime >= 2 * config.bakingStageSeconds) {
                    if (held != null) { message = "先把手里的东西放下，再出锅。"; return false; }
                    pan.burnt = bakeTime >= 3 * config.bakingStageSeconds;
                    held = pan; pan = null; bakeTime = 0;
                    message = "饼已拿在手上；放进白色方盘后才能加料和对折，也可先暂放桌上或地上。"; return true;
                }
                message = IsFire ? "拿灭火器，对准锅按住 F。" : pan != null ? "还没熟；16 秒起可以出锅。" : "需要一盆搅拌好的面糊。";
                return false;
            }
            if (s == Spot.Flour || s == Spot.Water) {
                message = s == Spot.Flour ? "拿空铁盆来取面粉；没粉时按 Esc 可重开本轮。" : "拿装面粉的盆来接水。"; return false;
            }
            IngredientDef shelfDef;
            if (Ingredients.TryFromShelf(s, out shelfDef)) {
                if (held != null) { message = "一次只能拿一个物件，先放下手持物。"; return false; }
                int left; shelfStock.TryGetValue(shelfDef.id, out left);
                if (left <= 0) { message = "本次试作的" + Ingredients.RawName(shelfDef.id) + "已用完；按 Esc 重新体验。"; return false; }
                held = new Item(shelfDef.rawKind); shelfStock[shelfDef.id] = left - 1;
                message = "把" + Ingredients.RawName(shelfDef.id) + "放到" + Ingredients.SpotName(shelfDef.prepPath.Length > 0 ? shelfDef.prepPath[0] : s) + "，再按住 F " + shelfDef.stepVerbs[0] + "。";
                return true;
            }
            if (s == Spot.Filling2) {
                // D1b：装罐台。手持打发好的奶油按 F → 奶油罐（一次 5 份）。
                if (held == null) { message = "装罐台上按 F 需要先拿着打发好的奶油。"; return false; }
                IngredientDef jarDef; int jarStep;
                if (!Ingredients.StepAt(s, held.kind, out jarDef, out jarStep)) { message = "这里不是它的加工工位；装罐台只收打发好的奶油。"; return false; }
                held = new Item(jarDef.stepKinds[jarStep]); held.stock = jarDef.jarStock;
                message = "奶油已装罐（" + held.stock + " 份）；对准盘里的饼按住 F 加料。"; return true;
            }
            if (s == Spot.Delivery) {
                if (served) {
                    if (moneyOnTable == 0) { message = "这一单已经结算过啦。"; return false; }
                    if (held != null) { message = "空出手来收小鱼干。"; return false; }
                    balance += moneyOnTable; moneyOnTable = 0; message = "第一单完成！按 Tab 看评价，或按 Esc 重新体验。"; return true;
                }
                if (!IsHeld(Kind.Plate) || held.cakes.Count != 1 || held.cakes[0].kind != Kind.FoldedCake) { message = "需要白色方盘，盘内装一份已对折的饼；展开饼还不能交付。"; return false; }
                Item cake = held.cakes[0]; bool wrong = cake.fillings != 1;
                stars = wrong ? 3 : 5; if (cake.burnt) stars = Math.Min(stars, 2);
                bool late = waitingTime > config.waitPenaltySeconds;
                if (late) stars--; stars = Math.Max(1, stars);
                string potato = Ingredients.Of(Ingredient.Potato).name;
                review = cake.burnt ? "早饭拿到一份焦的，吃起来发苦。希望店家认真处理。" : wrong ? "我点的是" + potato + "，到手却和订单不太一样。第一天开店能理解，下次可要看清楚呀。" : late ? "等得我从周一困变成周二困了，好在" + potato + "没让我白等。新店慢慢来！" : "这家终于又开门了！" + potato + "香香的，上班路上又多了一个盼头。新老板，明天见。";
                if (cake.burnt && wrong) review += " 配菜也和订单没有对上。";
                if (late && (cake.burnt || wrong)) review += " 另外，这次等候时间也比较长。";
                served = true; moneyOnTable = config.orderPrice; held.cakes.Clear();
                Item emptyPlate = held; held = null;
                if (!ReturnItem(emptyPlate, Spot.PlateShelf)) held = emptyPlate;
                message = "周一困：钱放这儿了，我先去上班！空手按 F 收钱。"; return true;
            }
            if (s == Spot.Trash) {
                if (held == null) { message = "手里没有要丢弃的东西。"; return false; }
                if (IsHeld(Kind.Mixer) || IsHeld(Kind.Extinguisher) || IsHeld(Kind.Bowl)) { message = "工具可以放回台面，先留着。"; return false; }
                if (IsHeld(Kind.Plate)) { held.cakes.Clear(); message = "盘内食物已丢弃，盘子保留。"; return true; }
                if (IsHeld(Kind.FlourBowl) || IsHeld(Kind.WetBowl) || IsHeld(Kind.Batter)) { held.kind = Kind.Bowl; held.progress = 0; held.task = null; }
                else held = null;
                message = "已经丢弃；消耗的原料不会退回。"; return true;
            }
            Item slot = At(s);
            if (slot != null && slot.kind == Kind.Plate && IsCake(held)) return PutInPlate(slot);
            if (IsHeld(Kind.Plate) && IsCake(slot)) {
                if (held.cakes.Count >= 2) { message = "方盘最多装两份。"; return false; }
                held.cakes.Add(slot); slots[s] = null; message = "饼已装盘；把盘子放在台面上，就能拿配菜来加料。"; return true;
            }
            if (slot != null && slot.kind == Kind.OpenCake && IsHeld(Kind.CookedPotato)) {
                message = "这是桌上单独放的饼。先把饼放进白色方盘，才能加料和对折。"; return false;
            }
            if (slot == null && held != null) { slots[s] = held; held = null; message = "已放到台面；对准它按 F 可以拿回。"; return true; }
            if (slot != null && held == null) { held = slot; slots[s] = null; message = "拿起了" + held.Name; return true; }
            message = slot != null ? "这里已有物件，先空出手或换一个台面。" : "这里是空的；可以放手持物。"; return false;
        }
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
            Ingredient added;
            if (!Ingredients.TryFromKind(held.kind, out added)) return "手里的东西不能当配菜。";
            IngredientDef def = Ingredients.Of(added);
            // 只认 readyKind：生土豆、生火腿、没打发的淡奶油都不能直接上饼。
            if (def.readyKind != held.kind) return def.name + "还没加工好，先取" + def.name + "去" + Ingredients.SpotName(def.prepPath[0]) + "。";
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
            if (Ingredients.Of(added).readyKind != held.kind) return null;
            return target.Has(added) ? "第 " + TargetIndex(plate) + " 份饼已经有" + Ingredients.Of(added).name + "了；加重复的料交付时算错配。" : null;
        }

        /// <summary>D1b：任何已经加工好的食材都能往盘里展开饼上加，不再写死土豆丝。D1c：加了去重。</summary>
        public bool CanWorkPlate(Item plate) => held != null && OpenInPlate(plate) != null && AddFillingReason(plate) == null;
        public bool PutInPlate(Item plate)
        {
            if (plate == null || plate.kind != Kind.Plate || !IsCake(held)) return false;
            if (plate.cakes.Count >= 2) { message = "方盘最多装两份。"; return false; }
            plate.cakes.Add(held); held = null;
            message = "饼已装盘。拿" + Ingredients.Of(Ingredient.Potato).readyName + "对准盘子按住 F 加料，再按 E 对折。"; return true;
        }
        public void WorkPlate(Item plate, float dt)
        {
            if (!CanWorkPlate(plate)) return;
            int target = TargetIndex(plate);
            string addTask = "添加" + HeldFillingName(held);
            if (held.task != addTask) { held.task = addTask; held.progress = 0; }
            held.progress += dt;
            if (held.progress + .0001f < config.processingSeconds) return;
            Item cake = OpenInPlate(plate);
            Ingredient added;
            if (cake != null && Ingredients.TryFromKind(held.kind, out added)) cake.contents.Add(added);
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
            if (cake == null) { message = "只有白色方盘里的展开饼才能对折；手上、桌上或地上的散饼都要先装盘。"; return false; }
            cake.kind = Kind.FoldedCake;
            message = "盘里的饼已对折，不能再加料；拿起方盘去交付。"; return true;
        }
        public string ItemHint(Item item)
        {
            if (CanWorkPlate(item)) return "按住 F · 给第 " + TargetIndex(item) + " 份饼加料（" + config.processingSeconds.ToString("0.#") + " 秒）　／　E 对折";
            if (item != null && item.kind == Kind.Plate && IsCake(held)) return "F · 把手里的饼放进方盘";
            if (item != null && item.kind == Kind.Plate && OpenInPlate(item) != null) {
                // D1c：加不了料时把原因直接说给玩家，而不是让他对着提示条空按。
                string reason = AddFillingReason(item);
                if (held != null && reason != null) return reason;
                string ready = Ingredients.Describe(OpenInPlate(item).contents);
                string duplicate = DuplicateWarning(item);
                if (duplicate != null) return duplicate;
                return "F 拿盘子　／　给第 " + TargetIndex(item) + " 份饼加料（已加 " + ready + "）　／　E 对折";
            }
            if (item != null && item.kind == Kind.OpenCake) return "F 拿起饼；先装进方盘，才能加料和对折";
            return item == null ? "空位置" : "空手 F · 拿起" + item.Name;
        }
        public string Hint(Spot s)
        {
            if (CanHold(s)) return "按住 F · " + WorkName(s) + "（松开保留进度）";
            if (s == Spot.Pan) return pan == null ? IsHeld(Kind.Batter) ? "F · 倒入面糊" : "拿搅拌好的面糊来烘饼" : IsFire ? "拿灭火器 · 按住 F 灭火" : bakeTime >= 2 * config.bakingStageSeconds ? "空手 F · 把饼拿在手上" : "正在自动烘饼，可先加工" + Ingredients.Of(Ingredient.Potato).name;
            if (s == Spot.Delivery) return served ? moneyOnTable > 0 ? "空手 F · 收起 " + moneyOnTable + " 小鱼干" : "订单已完成" : "F · 交付方盘内的一份成品";
            if (s == Spot.Trash) return "F · 丢弃手里的材料／食物";
            IngredientDef shelfHint;
            if (Ingredients.TryFromShelf(s, out shelfHint)) return "空手 F · 拿" + Ingredients.RawName(shelfHint.id);
            Item slot = At(s);
            if (IsHeld(Kind.Plate) && IsCake(slot)) return "F · 把饼装上手持方盘";
            if (slot != null && (slot.kind == Kind.OpenCake || slot.kind == Kind.Plate)) return ItemHint(slot);
            return slot != null ? held == null ? "F · 拿起" + slot.Name : "台面已有 " + slot.Name : held != null ? "F · 放下" + held.Name : "空台面";
        }
        public string NextStep()
        {
            if (Finished) return "第一单完成！按 Tab 看周一困的评价；Esc 可重新体验。";
            if (served) return "顾客已付款，空出手到出餐口按 F 收小鱼干。";
            if (IsFire) return "锅起火了！拿灭火器，对准饼锅按住 F。";
            if (pan != null && bakeTime >= 2 * config.bakingStageSeconds) return "饼熟啦！先放下手持物，到饼锅按 F 出锅。";
            string potato = Ingredients.Of(Ingredient.Potato).name;
            string readyPotato = Ingredients.Of(Ingredient.Potato).readyName;
            foreach (Item i in AllItems()) if (i != null && i.kind == Kind.Plate && i.cakes.Count > 0) {
                Item open = OpenInPlate(i);
                if (open == null) return "拿起装好对折饼的白色方盘，到右侧出餐口交付。";
                if (open.fillings > 0) return potato + "已加好，对准盘里的饼按 E 对折。";
                return IsHeld(Kind.Plate) ? "先放下盘子，再拿" + readyPotato + "来加料。" : "拿" + readyPotato + "，对准装着展开饼的方盘按住 F 加料。";
            }
            foreach (Item i in AllItems()) if (IsCake(i)) return "饼要先装进白色方盘，才能加料和对折；可先把桌上或地上的饼拿回来。";
            if (pan != null) return "加工" + potato + "：取土豆 → 菜板切丝 → 炒锅炒熟。留意饼锅！";
            if (IsHeld(Kind.Batter) || SlotIs(Spot.Mixing, Kind.Batter)) return "放下搅拌器，拿面糊到右侧饼锅按 F 倒糊。";
            if (IsHeld(Kind.WetBowl) || SlotIs(Spot.Mixing, Kind.WetBowl)) return "把粉和水放到面糊台；拿搅拌器，对准台面按住 F。";
            if (IsHeld(Kind.FlourBowl)) return "拿装粉的盆到水池，按住 F 接水。";
            return "拿起小铁盆 → 取面粉 → 接水 → 放面糊台搅拌。也可以先备" + potato + "。";
        }
        IEnumerable<Item> AllItems()
        {
            if (held != null) yield return held;
            foreach (Item i in slots.Values) if (i != null) yield return i;
            foreach (Item i in onFloor) if (i != null) yield return i;
        }
    }
}
