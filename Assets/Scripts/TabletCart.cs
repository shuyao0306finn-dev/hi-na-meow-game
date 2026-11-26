using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    /// <summary>
    /// M2-U2：平板「订货」页的购物车。它只是界面状态的容器 ——
    /// <b>绝不直接改余额或库存</b>，真正下单必须走 <see cref="CommerceState.TrySubmitOrder"/>，
    /// 这样才能保住冻结点④「唯一命令入口 + 失败零修改」。
    ///
    /// 数量单位是「包数」而不是份数（1 包面粉 = 4 次取用，其余 1 包 = 2 次），
    /// 所以这里存的整数直接就是 <see cref="CartLine.packs"/>。
    /// </summary>
    public sealed class TabletCart
    {
        readonly Dictionary<SupplySku, int> packs = new Dictionary<SupplySku, int>();

        public int PacksOf(SupplySku sku) { int n; return packs.TryGetValue(sku, out n) ? n : 0; }
        public bool IsEmpty { get { return packs.Count == 0; } }
        public int LineCount { get { return packs.Count; } }

        /// <summary>加一包。超过单行上限就停在限值上，不抛错也不静默溢出。</summary>
        public void Add(SupplySku sku)
        {
            int n = PacksOf(sku);
            if (n >= CommerceState.MaxPacksPerLine) return;
            packs[sku] = n + 1;
        }

        /// <summary>减一包。减到 0 就把这一行整行删掉，购物车里不留 0 包的空行。</summary>
        public void Remove(SupplySku sku)
        {
            int n = PacksOf(sku);
            if (n <= 0) return;
            if (n == 1) packs.Remove(sku);
            else packs[sku] = n - 1;
        }

        public void Clear() { packs.Clear(); }

        /// <summary>下单用的行列表。顺序按 SKU 枚举固定，便于取证比对。</summary>
        public List<CartLine> Lines()
        {
            var lines = new List<CartLine>();
            foreach (SupplySku sku in Enum.GetValues(typeof(SupplySku)))
                if (PacksOf(sku) > 0) lines.Add(new CartLine(sku, PacksOf(sku)));
            return lines;
        }

        /// <summary>总价；空车或非法返回 -1（与 <see cref="CommerceState.TotalPriceOf"/> 同口径）。</summary>
        public long Total(out string reason) { return CommerceState.TotalPriceOf(Lines(), out reason); }

        /// <summary>
        /// 下单。成功才清空购物车；失败一律保留，玩家可以照着提示改数量或先去收款。
        /// 这里不做任何余额 / 库存写入 —— 全部交给 CommerceState。
        /// </summary>
        public bool TrySubmit(CommerceState commerce, out string reason)
        {
            if (commerce == null) { reason = "当前不是正式经营模式。"; return false; }
            if (!commerce.TrySubmitOrder(Lines(), out reason)) return false;
            Clear();
            return true;
        }

        /// <summary>重开本轮时清空（箱子由 CommerceState.Reset 负责）。</summary>
        public void Reset() { Clear(); }
    }
}
