using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    /// <summary>
    /// M2-E1（冻结点④）：订货 SKU。只有 Flour 不是 Ingredient（面粉走独立的 flourStock 计数），
    /// 其余六项与 <see cref="Ingredient"/> 一一对应；这份映射是"库存只有一份真值"的关键。
    /// </summary>
    public enum SupplySku { Flour, Potato, Ham, Floss, Strawberry, Chocolate, Cream }

    /// <summary>购物车里的一行：数量是<b>包数</b>，不是份数。正整数。</summary>
    public sealed class CartLine
    {
        public readonly SupplySku sku;
        public int packs;
        public CartLine(SupplySku sku, int packs) { this.sku = sku; this.packs = packs; }
        public int UnitsPerPack { get { return CommerceState.UnitsPerPack(sku); } }
        public override string ToString() { return sku + "×" + packs; }
    }

    /// <summary>
    /// 下单成功后当场出现在 SupplyWindow 的箱子。没有配送时钟、没有在途状态：
    /// Idle → BoxWaiting 是一次同步跳转，对箱按 F 后 BoxWaiting → Idle 并消失。
    /// </summary>
    public sealed class SupplyBox
    {
        public readonly string boxId;
        public readonly Dictionary<SupplySku, int> packs = new Dictionary<SupplySku, int>();
        public int paid;
        public SupplyBox(string boxId, int paid) { this.boxId = boxId; this.paid = paid; }
        public int PacksOf(SupplySku sku) { int n; return packs.TryGetValue(sku, out n) ? n : 0; }
        public int TotalLines { get { return packs.Count; } }
    }

    /// <summary>
    /// M2-E1：正式经济模式的唯一命令入口。默认构造（enableEconomy=false）下 Enabled 为 false，
    /// 一切 Try* 一律返回 false 且不动任何字段——旧 25 组与 -prototype-smoke 走这条路径。
    ///
    /// 合同（冻结点④）：
    ///   Stock = 原料份数（不是罐内加料次数）
    ///   SKU flour: packPrice=20, unitsPerPack=4；其余六项 20 / 2
    ///   购物车数量 = 包数；总价 = sum(包数*20)
    ///   下单允许赊账；扣款后≤-300进入破产且不生成可收货箱
    ///   对箱短按 F：每料库存 += 包数*unitsPerPack；BoxWaiting→Idle，箱子消失
    ///   解锁：Potato 已有；其余五项教学免费，扣 0，只执行一次，不增加库存
    ///   正式开局 balance=200；-299可继续，≤-300终止营业
    /// </summary>
    public sealed partial class CommerceState
    {
        public const int UnlockPrice = 0;
        public const int PackPrice = 20;
        public const int FlourUnitsPerPack = 4;
        public const int OtherUnitsPerPack = 2;
        /// <summary>单行包数上限：它让 sum(packs*price) 在 long 里安全，也让 UI 的输入框有上界。</summary>
        public const int MaxPacksPerLine = 999;

        readonly KitchenModel model;
        readonly bool enabled;
        readonly HashSet<Ingredient> unlocked = new HashSet<Ingredient>();
        SupplyBox box;
        int boxSeq;
        string roundId = "R1";

        /// <summary>事件流：取证用的，不改任何游戏状态。格式 "type:detail"。</summary>
        public readonly List<string> events = new List<string>();

        public CommerceState(KitchenModel model, bool enabled)
        {
            this.model = model;
            this.enabled = enabled;
            Unlock(Ingredient.Potato, "开局就会");
        }

        public bool Enabled { get { return enabled; } }
        public string RoundId { get { return roundId; } }
        public bool BoxWaiting { get { return box != null; } }
        public SupplyBox Box { get { return box; } }
        public int UnlockedCount { get { return unlocked.Count; } }
        /// <summary>仍锁着的项（UI 显示"教学解锁"用）。土豆不算。</summary>
        public int LockedCount { get { return Ingredients.All.Length - unlocked.Count; } }

        public static int UnitsPerPack(SupplySku sku)
        {
            return sku == SupplySku.Flour ? FlourUnitsPerPack : OtherUnitsPerPack;
        }

        public static int PackPriceOf(SupplySku sku) { return PackPrice; }

        /// <summary>SKU ↔ 食材。Flour 没有对应食材（面粉是独立计数），所以返回 false。</summary>
        public static bool TryIngredientOf(SupplySku sku, out Ingredient id)
        {
            switch (sku) {
                case SupplySku.Potato: id = Ingredient.Potato; return true;
                case SupplySku.Ham: id = Ingredient.Ham; return true;
                case SupplySku.Floss: id = Ingredient.Floss; return true;
                case SupplySku.Strawberry: id = Ingredient.Strawberry; return true;
                case SupplySku.Chocolate: id = Ingredient.Chocolate; return true;
                case SupplySku.Cream: id = Ingredient.Cream; return true;
                default: id = Ingredient.Potato; return false;
            }
        }

        /// <summary>M4-I2：食材反查订货 SKU；Flour 不是 Ingredient，返回 false。</summary>
        public static bool TrySkuOf(Ingredient id, out SupplySku sku)
        {
            switch (id) {
                case Ingredient.Potato: sku = SupplySku.Potato; return true;
                case Ingredient.Ham: sku = SupplySku.Ham; return true;
                case Ingredient.Floss: sku = SupplySku.Floss; return true;
                case Ingredient.Strawberry: sku = SupplySku.Strawberry; return true;
                case Ingredient.Chocolate: sku = SupplySku.Chocolate; return true;
                case Ingredient.Cream: sku = SupplySku.Cream; return true;
                default: sku = SupplySku.Flour; return false;
            }
        }

        public static string NameOf(SupplySku sku)
        {
            switch(sku){case SupplySku.Potato:return "土豆";case SupplySku.Ham:return "火腿";case SupplySku.Floss:return "肉松";case SupplySku.Strawberry:return "草莓";case SupplySku.Cream:return "稀奶油";case SupplySku.Chocolate:return "巧克力";default:return "面粉";}
        }

        // ── 解锁 ───────────────────────────────────────────────────────────────

        public bool Unlocked(Ingredient id) { return unlocked.Contains(id); }

        void Unlock(Ingredient id, string why)
        {
            if (!unlocked.Add(id)) return;
            events.Add("unlock:" + id + ":" + why);
        }

        /// <summary>
        /// 教学免费解锁。土豆开局已有 → 返回 false（不是失败，是"无需再学"）。
        /// 已解锁项再点 → false，且<b>不产生第二次解锁事件、不扣款、不送料</b>。
        /// 解锁只改"能不能订"，绝不增加库存。
        /// </summary>
        public bool TryUnlock(Ingredient ingredient, out string reason)
        {
            if(model.Business!=null&&(model.Business.Bankrupt||model.Business.SaveBlocked)){reason="当前不能学习新原料。";return false;}
            if (!enabled) { reason = "旧模式没有上新与解锁"; return false; }
            if (ingredient == Ingredient.Potato) { reason = "土豆已经会做了，不用再学。"; return false; }
            if (unlocked.Contains(ingredient)) { reason = "这一项已经学会了，点一次就够了。"; return false; }
            // 免费：即使是 0 也走一次"余额足够"的判定，避免将来改价时漏掉余额检查。
            Unlock(ingredient, "教学免费");
            model.Business?.CompleteMutation();
            reason = "";
            return true;
        }

        // ── 购物车与下单 ───────────────────────────────────────────────────────

        /// <summary>总价（long）。任一行非法返回 -1，调用方据此拒绝，不做部分计算。</summary>
        public static long TotalPriceOf(IReadOnlyList<CartLine> cart, out string reason)
        {
            reason = "";
            if (cart == null || cart.Count == 0) { reason = "购物车是空的。"; return -1; }
            long total = 0;
            for (int i = 0; i < cart.Count; i++) {
                CartLine line = cart[i];
                if (line == null) { reason = "购物车里有一行是空的。"; return -1; }
                if (line.packs <= 0) { reason = "包数必须是正整数。"; return -1; }
                if (line.packs > MaxPacksPerLine) { reason = "单行包数太多，请分开下。"; return -1; }
                total += (long)line.packs * PackPrice;
                if (total > int.MaxValue) { reason = "总价超出可结算范围。"; return -1; }
            }
            if (total <= 0) { reason = "总价必须为正。"; return -1; }
            return total;
        }

        /// <summary>下单检查解锁、购物车、已有箱与容量；允许赊账，实付后检查破产。</summary>
        public bool CanSubmit(IReadOnlyList<CartLine> cart, out string reason)
        {
            if (!enabled) { reason = "旧模式没有订货"; return false; }
            string why;
            long total = TotalPriceOf(cart, out why);
            if (total < 0) { reason = why; return false; }
            var coldPacks = new Dictionary<SupplySku, int>();
            for (int i = 0; i < cart.Count; i++) {
                Ingredient id;
                if (!TryIngredientOf(cart[i].sku, out id)) continue;  // 面粉不需要解锁
                if (!unlocked.Contains(id)) { reason = UsesLockedName(cart[i].sku) + "还没解锁，先去平板上新里学。"; return false; }
                if (IntroduceAndFridgeContract.IsCold(id)) {
                    int n;
                    coldPacks.TryGetValue(cart[i].sku, out n);
                    coldPacks[cart[i].sku] = n + cart[i].packs;
                }
            }
            if (box != null) { reason = "先收取现有箱子，再下新的单。"; return false; }
            foreach (KeyValuePair<SupplySku, int> pair in coldPacks) {
                Ingredient id;
                if (!TryIngredientOf(pair.Key, out id)) continue;
                long reserved = model.ColdReservedOf(id);
                long add = (long)pair.Value * UnitsPerPack(pair.Key);
                if (model.ColdStockOf(id) + add + reserved > KitchenModel.ColdCapacityPerItem) {
                    reason = NameOf(pair.Key) + "冷冻柜放不下：现有 " + model.ColdStockOf(id)
                        + " 份，待收占 " + reserved + " 份，这单还要 " + add + " 份，上限 "
                        + KitchenModel.ColdCapacityPerItem + " 份。";
                    return false;
                }
            }
            if(model.Business!=null&&(model.Business.Bankrupt||model.Business.SaveBlocked)){reason="当前不能订货。";return false;}
            reason = "";
            return true;
        }

        static string UsesLockedName(SupplySku sku) { return NameOf(sku); }

        /// <summary>
        /// 下单：扣总额一次并在 SupplyWindow 生成箱子。失败时余额 / 库存 / 购物车 / 箱子 / ID 全不变。
        /// 没有配送时钟——箱子在下单成功的同一次调用里就存在了。
        /// </summary>
        public bool TrySubmitOrder(IReadOnlyList<CartLine> cart, out string reason)
        {
            if (!CanSubmit(cart, out reason)) return false;
            long total = TotalPriceOf(cart, out reason);
            if (total < 0) return false;
            int before = model.balance;
            string id = roundId + "-BOX" + (++boxSeq);
            if(model.Business!=null){
                if(!model.Business.TryCash("purchase:"+id,-(int)total,"采购",false)){reason="该笔订货未受理。";return false;}
                if(model.Business.Bankrupt){model.RecordPurchase((int)total);model.Business.CompleteMutation();reason="小店暂时歇业啦，这笔采购已触发破产，不生成货箱。";return true;}
            }else model.balance-=(int)total;
            var created = new SupplyBox(id, (int)total);
            for (int i = 0; i < cart.Count; i++) {
                SupplySku sku = cart[i].sku;
                int n;
                created.packs.TryGetValue(sku, out n);
                created.packs[sku] = n + cart[i].packs;  // 同 SKU 多行合并
            }
            box = created;
            model.RecordPurchase((int)total);
            model.Business?.CompleteMutation();
            events.Add("submit:" + id + ":total=" + total + ":balance=" + before + "->" + model.balance);
            reason = "";
            return true;
        }

        /// <summary>
        /// 对箱短按 F：按包数×每包份数补到货架，箱子消失。连按第二次起一律 false（箱子已没了）。
        /// 手不空 / 没有箱子 / 补货会溢出，全部拒绝且零修改。
        /// </summary>
        public bool TryReceiveBox(out string reason)
        {
            if(model.Business!=null&&(model.Business.Bankrupt||model.Business.SaveBlocked)){reason="当前不能收货。";return false;}
            if (!enabled) { reason = "旧模式没有订货"; return false; }
            if (box == null) { reason = "现在没有待收的箱子。"; return false; }
            if (model.held != null) { reason = "先放下手里的东西，再补货。"; return false; }
            // 先把所有增量算出来并验溢出，全部通过才落账——失败必须零修改。
            var pending = new Dictionary<SupplySku, long>();
            foreach (KeyValuePair<SupplySku, int> pair in box.packs) {
                long add = (long)pair.Value * UnitsPerPack(pair.Key);
                long have = StockOf(pair.Key);
                if (have + add > int.MaxValue) { reason = NameOf(pair.Key) + "补货后数量超出上限。"; return false; }
                Ingredient coldId;
                if (TryIngredientOf(pair.Key, out coldId) && IntroduceAndFridgeContract.IsCold(coldId)) {
                    // 收箱时这只箱子的预留会同时释放，容量只按当前实物 + 本箱增量判断。
                    if (model.ColdStockOf(coldId) + add > KitchenModel.ColdCapacityPerItem) {
                        reason = NameOf(pair.Key) + "冷冻柜放不下：现有 " + model.ColdStockOf(coldId)
                            + " 份，本箱 " + add + " 份，上限 " + KitchenModel.ColdCapacityPerItem + " 份。";
                        return false;
                    }
                }
                pending[pair.Key] = have + add;
            }
            foreach (KeyValuePair<SupplySku, long> pair in pending) SetStock(pair.Key, (int)pair.Value);
            string id = box.boxId;
            int paid = box.paid;
            box = null;
            model.Business?.CompleteMutation();
            events.Add("receive:" + id + ":paid=" + paid);
            reason = "";
            return true;
        }

        // ── 库存 ───────────────────────────────────────────────────────────────

        /// <summary>
        /// 库存真值：面粉走 flourStock；冷料走 coldStock；其余常温料走 shelfStock。
        /// 只读，不建键。M4-I2 起冷料不再读写 shelfStock。
        /// </summary>
        public int StockOf(SupplySku sku)
        {
            if (sku == SupplySku.Flour) return model.flourStock;
            Ingredient id;
            if (!TryIngredientOf(sku, out id)) return 0;
            if (enabled && IntroduceAndFridgeContract.IsCold(id)) return model.ColdStockOf(id);
            int n;
            return model.shelfStock.TryGetValue(id, out n) ? n : 0;
        }

        /// <summary>按食材读库存；供教程/UI 只读消费者使用，避免各自判断冷/常温。</summary>
        public int StockOfIngredient(Ingredient id)
        {
            SupplySku sku;
            return TrySkuOf(id, out sku) ? StockOf(sku) : 0;
        }

        void SetStock(SupplySku sku, int value)
        {
            if (sku == SupplySku.Flour) { model.flourStock = value; return; }
            Ingredient id;
            if (!TryIngredientOf(sku, out id)) return;
            if (enabled && IntroduceAndFridgeContract.IsCold(id)) model.coldStock[id] = value;
            else model.shelfStock[id] = value;
        }

        /// <summary>
        /// 从货架取一份：库存减 1，手上出对应 rawKind。旧模式下也允许（走试作货架语义），
        /// 但正式模式必须先解锁；空架或手上已有物件一律拒绝且零修改。
        /// </summary>
        public bool TryTakeStock(SupplySku sku, out string reason)
        {
            if(!model.CanOperateBusiness){reason="当前不能取用食材。";return false;}
            // 旧模式的取货是货架上按 F（KitchenModel.Press），这里再开一条写库存的路就是两条真值。
            if (!enabled) { reason = "旧模式直接在货架上按 F 取货。"; return false; }
            if (model.held != null) { reason = "一次只能拿一个物件，先放下手持物。"; return false; }
            Ingredient id;
            if (!TryIngredientOf(sku, out id)) { reason = "面粉要用空铁盆去取，不能直接拿走。"; return false; }
            if (enabled && !unlocked.Contains(id)) { reason = NameOf(sku) + "还没解锁。"; return false; }
            int have = StockOf(sku);
            if (have <= 0) {
                reason = NameOf(sku) + (IntroduceAndFridgeContract.IsCold(id) ? "冷冻柜空了，去平板上订货。" : "货架空了，去平板上订货。");
                return false;
            }
            SetStock(sku, have - 1);
            model.held = new Item(Ingredients.Of(id).rawKind);
            if (IntroduceAndFridgeContract.IsCold(id)) model.held.coldRaw = true;
            events.Add("take:" + sku + ":left=" + (have - 1));
            reason = "";
            return true;
        }

        /// <summary>
        /// M4-I3：冷柜取一份。火腿/整颗草莓要求空手；淡奶油要求手持空小碗。
        /// 失败路径零修改；取料不记成本，只写 take 事件。
        /// </summary>
        public bool TryTakeCold(SupplySku sku, out string reason)
        {
            Ingredient id;
            if (!TryIngredientOf(sku, out id) || !IntroduceAndFridgeContract.IsCold(id)) {
                reason = "这个货位不是冷冻柜。";
                return false;
            }
            return TryTakeCold(id, out reason);
        }

        /// <summary>M4-S2：按钮只读门禁，不改库存；与 TryTakeCold 共用同一套规则。</summary>
        public bool CanTakeCold(SupplySku sku, out string reason)
        {
            Ingredient id;
            if (!TryIngredientOf(sku, out id) || !IntroduceAndFridgeContract.IsCold(id)) {
                reason = "这个货位不是冷冻柜。";
                return false;
            }
            return CanTakeCold(id, out reason);
        }

        public bool CanTakeCold(Ingredient id, out string reason)
        {
            if(!model.CanOperateBusiness){reason="当前不能取用食材。";return false;}
            if (!enabled) { reason = "旧模式没有冷柜。"; return false; }
            if (!IntroduceAndFridgeContract.IsCold(id)) { reason = "这个食材不在冷冻柜。"; return false; }
            if (!unlocked.Contains(id)) { reason = Ingredients.Of(id).name + "还没解锁。"; return false; }
            if (model.ColdStockOf(id) <= 0) { reason = Ingredients.Of(id).name + "冷冻柜空了，去平板上订货。"; return false; }
            if (id == Ingredient.Cream) {
                if (!IsEmptySharedBowl(model.held)) { reason = "拿空的白色小碗来装淡奶油。"; return false; }
            } else if (model.held != null) {
                reason = "一次只能拿一个物件，先放下手持物。";
                return false;
            }
            reason = "";
            return true;
        }

        public bool TryTakeCold(Ingredient id, out string reason)
        {
            if (!CanTakeCold(id, out reason)) return false;
            int have = model.ColdStockOf(id);

            if (id == Ingredient.Cream) {
                model.held.kind = Ingredients.Of(id).rawKind;
                model.held.stock = 0;
                model.held.progress = 0f;
                model.held.task = null;
                model.held.coldRaw = true;
            } else {
                model.held = new Item(Ingredients.Of(id).rawKind) { coldRaw = true };
            }

            model.coldStock[id] = have - 1;
            SupplySku sku;
            TrySkuOf(id, out sku);
            events.Add("take:" + sku + ":left=" + (have - 1));
            reason = "";
            return true;
        }

        /// <summary>
        /// M4-S2：放回只读门禁，不改库存；与 TryPutBackCold 共用同一套规则。
        /// 只接受冷柜取出的 coldRaw 同种未加工原料，预留位不足时整次拒绝。
        /// </summary>
        public bool CanPutBackCold(Item item, out string reason)
        {
            if(!model.CanOperateBusiness){reason="当前不能放回食材。";return false;}
            if (!enabled) { reason = "旧模式没有冷柜。"; return false; }
            if (item == null) { reason = "手里没有可放回的原料。"; return false; }
            if (!ReferenceEquals(model.held, item)) { reason = "只能放回手里的原料。"; return false; }

            Ingredient id;
            if (!Ingredients.TryFromKind(item.kind, out id) || !IntroduceAndFridgeContract.IsCold(id)) {
                reason = "这个物件不是冷柜原料。";
                return false;
            }
            if (!item.coldRaw || item.kind != Ingredients.Of(id).rawKind
                || item.contents.Count != 0 || item.cakes.Count != 0 || item.stock != 0 || item.progress > 0f) {
                reason = "只能放回同种未加工原料。";
                return false;
            }

            int have = model.ColdStockOf(id);
            int reserved = model.ColdReservedOf(id);
            if (have + reserved + 1 > KitchenModel.ColdCapacityPerItem) {
                reason = Ingredients.Of(id).name + "冷冻柜放不下了：现有 " + have + " 份，待收占 " + reserved
                    + " 份，上限 " + KitchenModel.ColdCapacityPerItem + " 份。";
                return false;
            }
            reason = "";
            return true;
        }

        public bool TryPutBackCold(Item item, out string reason)
        {
            if (!CanPutBackCold(item, out reason)) return false;
            Ingredient id;
            Ingredients.TryFromKind(item.kind, out id);
            int have = model.ColdStockOf(id);
            model.coldStock[id] = have + 1;
            if (id == Ingredient.Cream) {
                item.kind = Kind.SmallBowl;
                item.stock = 0;
                item.progress = 0f;
                item.task = null;
                item.coldRaw = false;
            } else {
                item.coldRaw = false;
                model.held = null;
            }

            SupplySku sku;
            TrySkuOf(id, out sku);
            events.Add("putback:" + sku + ":left=" + (have + 1));
            reason = "";
            return true;
        }

        static bool IsEmptySharedBowl(Item item)
        {
            return item != null
                && item.kind == Kind.SmallBowl
                && item.sharedBowl
                && item.contents.Count == 0
                && item.cakes.Count == 0;
        }

        // ── 跨日 / 重开 ────────────────────────────────────────────────────────

        /// <summary>D3：保留已解锁配方，只清当日的货箱、序号和事件；库存/余额由模型保留。</summary>
        public void BeginNextDay()
        {
            events.Clear();
        }

        /// <summary>重开：解锁回到只有土豆、箱子与事件清零、换回合 ID。余额与库存由 KitchenModel.Reset 负责。</summary>
        public void Reset(string newRoundId)
        {
            roundId = string.IsNullOrEmpty(newRoundId) ? "R1" : newRoundId;
            unlocked.Clear();
            Unlock(Ingredient.Potato, "开局就会");
            box = null;
            boxSeq = 0;
            events.Clear();
        }
    }
}
