using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M4-S1：冷冻柜整页的游戏层装配与开关。页面本身只读模型库存；
    /// 取放命令由 S2 接 TryTakeCold/TryPutBackCold。
    /// </summary>
    public partial class KitchenGame
    {
        public ColdStorageView coldStorageView;

        public bool ColdStorageOpen
        {
            get { return coldStorageView != null && coldStorageView.IsOpen; }
        }

        public void InstallColdStorage(Canvas canvas, CanvasScaler scaler)
        {
            if (canvas == null || coldStorageView != null) return;
            var go = new GameObject(ColdStorageView.RootName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) SetLayerRecursive(go, uiLayer);
            coldStorageView = go.AddComponent<ColdStorageView>();
            coldStorageView.Bind(this, canvas, scaler);
            go.SetActive(false);
        }

        public bool OpenColdStorage()
        {
            if (coldStorageView == null || ColdStorageOpen) return false;
            if (menuOpen || (tablet != null && tablet.IsOpen)) return false;
            coldStorageView.Open();
            return true;
        }

        public bool CloseColdStorage()
        {
            if (!ColdStorageOpen) return false;
            coldStorageView.Close();
            return true;
        }

        /// <summary>正式模式把仓库冷冻柜的两个入口映射到同一页；旧模式保留原货架取料。</summary>
        public bool TryOpenColdStorageAt(StationTarget station)
        {
            if (station == null || model == null || !model.EconomyEnabled) return false;
            if (station.spot != Spot.StrawberryShelf && station.spot != Spot.HamShelf) return false;
            return OpenColdStorage();
        }

        public void NotifyColdStorageOpened()
        {
            blockHeldKey = true;
            RefreshCursor();
        }

        public void NotifyColdStorageClosed()
        {
            blockHeldKey = true;
            RefreshCursor();
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
