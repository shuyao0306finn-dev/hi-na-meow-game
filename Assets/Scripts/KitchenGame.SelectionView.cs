using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M3-D2：正式选猫页的视图句柄。视图本体由 <see cref="KitchenUi"/> 在
    /// <c>formalWorld</c> 下创建并调用 <see cref="CatSelectionView.Bind"/>；
    /// 核心 Selection 只读取这里核对 <c>Owner == this</c> 与
    /// <see cref="CatSelectionView.PresentationReady"/>，不反向写视图。
    /// 旧模式不安装选猫页，字段保持 null，旧开场与旧回归不受影响。
    /// </summary>
    public partial class KitchenGame
    {
        /// <summary>
        /// 正式四卡选猫视图；非 formalWorld 或尚未安装时为 null。
        /// 视图由 <see cref="KitchenUi"/> 在运行时动态安装，不参与场景序列化：
        /// 加 <see cref="System.NonSerializedAttribute"/> 避免 D1 Prepare 的 SaveScene
        /// 把这个运行时句柄写进 M3Main 产生无意义的场景差异。
        /// </summary>
        [System.NonSerialized]
        public CatSelectionView catSelectionView;
    }
}
