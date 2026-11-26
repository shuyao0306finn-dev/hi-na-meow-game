using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// S0.5（ADR-001 / `I-46`）：界面要显示的纯文本，与 IMGUI 无关。
    ///
    /// 这些函数原本写在 `KitchenHud.cs` 里，而那个文件是 `KitchenGame` 的 partial
    /// ——删掉 IMGUI 会连带删掉它们，但 HUD 与开场两页迁到 uGUI 后仍然要用同一句话。
    /// 所以先搬出来：谁都不依赖 `GUIStyle`，prefab 上的组件直接调。
    /// </summary>
    public static class UiText
    {
        /// <summary>M1-D2a：订单卡上那句「N 份饼 / 料 ×N」直接由 OrderDef 给，别再写死第一单。</summary>
        public static string OrderRequest(OrderDef order) { return order == null ? "没有待做的饼" : order.RequestLine(); }

        /// <summary>开场文案里「客人想要……。」这句，空单时给收尾语。</summary>
        public static string IntroRequestLine(OrderDef order)
        {
            return order == null ? "今天的客人都走了。" : order.customer + "想要" + OrderRequest(order) + "。";
        }
    }
}
