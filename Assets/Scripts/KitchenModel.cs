using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    public enum Kind { Bowl, FlourBowl, WetBowl, Batter, Mixer, Potato, CutPotato, CookedPotato, SmallBowl, OpenCake, FoldedCake, Plate, Extinguisher }
    public enum Spot { Flour, BowlShelf, Water, Mixing, PotatoShelf, Board, Stove, Pan, Filling, Filling2, PlateShelf, Delivery, ToolShelf, Spare, ExtinguisherShelf, Trash }

    [Serializable] public class Item
    {
        public Kind kind;
        public float progress;
        public string task;
        public bool burnt;
        public int fillings;
        public readonly List<Item> cakes = new List<Item>();
        public Item(Kind value) { kind = value; }
        public string Name {
            get {
                switch (kind) {
                    case Kind.Bowl: return "空铁盆";
                    case Kind.FlourBowl: return "装面粉的盆";
                    case Kind.WetBowl: return "待搅拌的粉和水";
                    case Kind.Batter: return "一盆面糊";
                    case Kind.Mixer: return "搅拌器";
                    case Kind.Potato: return "土豆";
                    case Kind.CutPotato: return "生土豆丝碗";
                    case Kind.CookedPotato: return "熟土豆丝碗";
                    case Kind.SmallBowl: return "空小碗";
                    case Kind.OpenCake: return (burnt ? "焦饼" : "熟饼") + " · 土豆丝 " + fillings + " 次";
                    case Kind.FoldedCake: return (burnt ? "焦" : "") + "对折饼 · 土豆丝 " + fillings + " 次";
                    case Kind.Plate: return cakes.Count == 0 ? "白色空方盘" : "方盘 · " + cakes.Count + " 份成品";
                    default: return "灭火器";
                }
            }
        }
    }

    [Serializable] public class PrototypeConfig
    {
        public float processingSeconds = 5;
        public float bakingStageSeconds = 8;
        public float waitPenaltySeconds = 180;
        public int initialBalance = 200;
        public int orderPrice = 100;
    }

    public class KitchenModel
    {
        public readonly PrototypeConfig config;
        public readonly Dictionary<Spot, Item> slots = new Dictionary<Spot, Item>();
        public Item held;
        public Item pan;
        public float bakeTime, waitingTime;
        public int flourStock, potatoStock, balance, moneyOnTable, stars;
        public bool served, reviewRead;
        public string message = "周一困来点单了：一份土豆丝蛋烘糕。";
        public string review = "";
        public KitchenModel(PrototypeConfig settings = null) { config = settings ?? new PrototypeConfig(); Reset(); }
        public void Reset()
        {
            slots.Clear(); foreach (Spot s in Enum.GetValues(typeof(Spot))) slots[s] = null;
            slots[Spot.BowlShelf] = new Item(Kind.Bowl);
            slots[Spot.ToolShelf] = new Item(Kind.Mixer);
            slots[Spot.PlateShelf] = new Item(Kind.Plate);
            slots[Spot.ExtinguisherShelf] = new Item(Kind.Extinguisher);
            held = pan = null; bakeTime = waitingTime = 0; flourStock = 8; potatoStock = 4;
            balance = config.initialBalance; moneyOnTable = stars = 0; served = reviewRead = false; review = "";
            message = "周一困来点单了：一份土豆丝蛋烘糕。";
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
        public bool CanHold(Spot s)
        {
            if (s == Spot.Flour) return IsHeld(Kind.Bowl) && flourStock > 0;
            if (s == Spot.Water) return IsHeld(Kind.FlourBowl);
            if (s == Spot.Mixing) return IsHeld(Kind.Mixer) && SlotIs(s, Kind.WetBowl);
            if (s == Spot.Board) return held == null && SlotIs(s, Kind.Potato);
            if (s == Spot.Stove) return held == null && SlotIs(s, Kind.CutPotato);
            if (s == Spot.Filling || s == Spot.Filling2) return IsHeld(Kind.CookedPotato) && SlotIs(s, Kind.OpenCake);
            if (s == Spot.Pan) return IsFire && IsHeld(Kind.Extinguisher);
            return false;
        }
        Item WorkItem(Spot s) => s == Spot.Mixing || s == Spot.Board || s == Spot.Stove ? At(s) : s == Spot.Pan ? pan : held;
        public float Progress(Spot s) => CanHold(s) ? WorkItem(s).progress / config.processingSeconds : 0;
        public string WorkName(Spot s)
        {
            switch (s) {
                case Spot.Flour: return "取面粉"; case Spot.Water: return "接水"; case Spot.Mixing: return "搅拌面糊";
                case Spot.Board: return "切土豆丝"; case Spot.Stove: return "炒熟土豆丝";
                case Spot.Pan: return "灭火"; default: return "添加土豆丝";
            }
        }
        public void Work(Spot s, float dt)
        {
            if (!CanHold(s)) return;
            Item item = WorkItem(s);
            string task = WorkName(s);
            if (item.task != task) { item.task = task; item.progress = 0; }
            item.progress += dt;
            if (item.progress + .0001f < config.processingSeconds) return;
            item.progress = 0; item.task = null;
            switch (s) {
                case Spot.Flour: held.kind = Kind.FlourBowl; flourStock--; break;
                case Spot.Water: held.kind = Kind.WetBowl; break;
                case Spot.Mixing: item.kind = Kind.Batter; break;
                case Spot.Board: item.kind = Kind.CutPotato; break;
                case Spot.Stove: item.kind = Kind.CookedPotato; break;
                case Spot.Filling: case Spot.Filling2: At(s).fillings++; held.kind = Kind.SmallBowl; break;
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
                    Spot target = At(Spot.Filling) == null ? Spot.Filling : Spot.Filling2;
                    if (held != null) { message = "先把手里的东西放下，再出锅。"; return false; }
                    if (At(target) != null) { message = "两个加料位都满了，请先腾出位置。"; return false; }
                    pan.burnt = bakeTime >= 3 * config.bakingStageSeconds;
                    slots[target] = pan; pan = null; bakeTime = 0;
                    message = "饼已移到加料台；离锅后不会继续烤焦。"; return true;
                }
                message = IsFire ? "拿灭火器，对准锅按住 F。" : pan != null ? "还没熟；16 秒起可以出锅。" : "需要一盆搅拌好的面糊。";
                return false;
            }
            if (s == Spot.Flour || s == Spot.Water) {
                message = s == Spot.Flour ? "拿空铁盆来取面粉；没粉时按 Esc 可重开本轮。" : "拿装面粉的盆来接水。"; return false;
            }
            if (s == Spot.PotatoShelf) {
                if (held != null) { message = "一次只能拿一个物件，先放下手持物。"; return false; }
                if (potatoStock <= 0) { message = "本次试作土豆已用完；按 Esc 重新体验。"; return false; }
                held = new Item(Kind.Potato); potatoStock--; message = "把土豆放到菜板上，再按住 F 切丝。"; return true;
            }
            if (s == Spot.Delivery) {
                if (served) {
                    if (moneyOnTable == 0) { message = "这一单已经结算过啦。"; return false; }
                    if (held != null) { message = "空出手来收小鱼干。"; return false; }
                    balance += moneyOnTable; moneyOnTable = 0; message = "第一单完成！按 Tab 看评价，或按 Esc 重新体验。"; return true;
                }
                if (!IsHeld(Kind.Plate) || held.cakes.Count != 1) { message = "需要白色方盘，盘内装一份已对折的饼。"; return false; }
                Item cake = held.cakes[0]; bool wrong = cake.fillings != 1;
                stars = wrong ? 3 : 5; if (cake.burnt) stars = Math.Min(stars, 2);
                bool late = waitingTime > config.waitPenaltySeconds;
                if (late) stars--; stars = Math.Max(1, stars);
                review = cake.burnt ? "早饭拿到一份焦的，吃起来发苦。希望店家认真处理。" : wrong ? "我点的是土豆丝，到手却和订单不太一样。第一天开店能理解，下次可要看清楚呀。" : late ? "等得我从周一困变成周二困了，好在土豆丝没让我白等。新店慢慢来！" : "这家终于又开门了！土豆丝香香的，上班路上又多了一个盼头。新老板，明天见。";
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
            if (slot != null && slot.kind == Kind.Plate && IsHeld(Kind.FoldedCake)) {
                if (slot.cakes.Count >= 2) { message = "方盘最多装两份。"; return false; }
                slot.cakes.Add(held); held = null; message = "已装盘；拿起盘子去右侧出餐口。"; return true;
            }
            if (IsHeld(Kind.Plate) && slot != null && slot.kind == Kind.FoldedCake) {
                if (held.cakes.Count >= 2) { message = "方盘最多装两份。"; return false; }
                held.cakes.Add(slot); slots[s] = null; message = "成品已放上方盘。"; return true;
            }
            if ((s == Spot.Filling || s == Spot.Filling2) && slot != null && slot.kind == Kind.OpenCake) {
                message = "拿熟土豆丝按住 F 加料；对准饼按 E 对折。"; return false;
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
            Item cake = At(s);
            if (cake == null || cake.kind != Kind.OpenCake) { message = "对准加料台上的展开饼，再按 E。"; return false; }
            cake.kind = Kind.FoldedCake; message = "已对折，配料已锁定；按 F 拿起装盘。"; return true;
        }
        public string Hint(Spot s)
        {
            if (CanHold(s)) return "按住 F · " + WorkName(s) + "（松开保留进度）";
            if (s == Spot.Pan) return pan == null ? IsHeld(Kind.Batter) ? "F · 倒入面糊" : "拿搅拌好的面糊来烘饼" : IsFire ? "拿灭火器 · 按住 F 灭火" : bakeTime >= 2 * config.bakingStageSeconds ? "空手 F · 出锅到加料台" : "正在自动烘饼，可先加工土豆丝";
            if (s == Spot.Delivery) return served ? moneyOnTable > 0 ? "空手 F · 收起 " + moneyOnTable + " 小鱼干" : "订单已完成" : "F · 交付方盘内的一份成品";
            if (s == Spot.Trash) return "F · 丢弃手里的材料／食物";
            if (s == Spot.PotatoShelf) return "空手 F · 拿土豆";
            Item slot = At(s);
            if (slot != null && slot.kind == Kind.OpenCake) return "熟土豆丝：按住 F 加料　／　E 对折";
            if (slot != null && slot.kind == Kind.Plate && IsHeld(Kind.FoldedCake)) return "F · 把成品装进方盘";
            if (IsHeld(Kind.Plate) && slot != null && slot.kind == Kind.FoldedCake) return "F · 把成品装上手持方盘";
            return slot != null ? held == null ? "F · 拿起" + slot.Name : "台面已有 " + slot.Name : held != null ? "F · 放下" + held.Name : "空台面";
        }
        public string NextStep()
        {
            if (Finished) return "第一单完成！按 Tab 看周一困的评价；Esc 可重新体验。";
            if (served) return "顾客已付款，空出手到出餐口按 F 收小鱼干。";
            if (IsFire) return "锅起火了！拿灭火器，对准饼锅按住 F。";
            if (pan != null && bakeTime >= 2 * config.bakingStageSeconds) return "饼熟啦！先放下手持物，到饼锅按 F 出锅。";
            foreach (Item i in slots.Values) if (i != null && i.kind == Kind.Plate && i.cakes.Count > 0) return "拿起装好成品的白色方盘，到右侧出餐口交付。";
            if (IsHeld(Kind.Plate) && held.cakes.Count > 0) return "把方盘送到右侧出餐口，按 F 交付。";
            if (IsHeld(Kind.FoldedCake)) return "对准白色方盘按 F 装盘。";
            foreach (Item i in slots.Values) if (i != null && i.kind == Kind.FoldedCake) return "拿起成品装进白色方盘，或拿盘子来装。";
            foreach (Item i in slots.Values) if (i != null && i.kind == Kind.OpenCake && i.fillings > 0) return "土豆丝已加好，对准饼按 E 对折。";
            if (IsHeld(Kind.CookedPotato)) return "拿熟土豆丝到展开饼前，按住 F 加料。";
            if (pan != null || SlotIs(Spot.Filling, Kind.OpenCake) || SlotIs(Spot.Filling2, Kind.OpenCake)) return "加工土豆丝：取土豆 → 菜板切丝 → 炒锅炒熟。留意饼锅！";
            if (IsHeld(Kind.Batter) || SlotIs(Spot.Mixing, Kind.Batter)) return "放下搅拌器，拿面糊到右侧饼锅按 F 倒糊。";
            if (IsHeld(Kind.WetBowl) || SlotIs(Spot.Mixing, Kind.WetBowl)) return "把粉和水放到面糊台；拿搅拌器，对准台面按住 F。";
            if (IsHeld(Kind.FlourBowl)) return "拿装粉的盆到水池，按住 F 接水。";
            return "拿起小铁盆 → 取面粉 → 接水 → 放面糊台搅拌。也可以先备土豆丝。";
        }
    }
}
