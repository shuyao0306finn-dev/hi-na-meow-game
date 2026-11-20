using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D3：正式首日结束页的视图句柄。视图本体由 <see cref="KitchenUi"/> 在
    /// <c>formalWorld</c> 下创建并调用 <see cref="EndShiftView.Bind"/>；
    /// 核心只读取它做集成检查，不反向写视图。旧模式不安装，字段保持 null。
    /// </summary>
    public partial class KitchenGame
    {
        /// <summary>
        /// 正式结束页视图；非 formalWorld 或尚未安装时为 null。
        /// 运行时动态安装，不参与场景序列化，避免 D1 Prepare 的 SaveScene 写入无意义差异。
        /// </summary>
        [System.NonSerialized]
        public EndShiftView endShiftView;
    }
}
