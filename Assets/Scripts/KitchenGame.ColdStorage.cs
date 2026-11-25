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
            if (canvas == null || coldStorageView != null || !OpeningUiEnabled || !openingUiAssets.freezer) return;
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
            if (FirstDayModalOpen || !started || menuOpen || (tablet != null && tablet.IsOpen)) return false;
            coldStorageView.Open();
            artistTutorial?.NotifyFreezerOpened();
            return true;
        }

        public bool CloseColdStorage()
        {
            if (!ColdStorageOpen) return false;
            coldStorageView.Close();
            return true;
        }

        /// <summary>正式模式只把仓库冷冻柜 HamShelf 映射到整页；厨房冰箱 StrawberryShelf/CreamShelf 留给 F1。</summary>
        public bool TryOpenColdStorageAt(StationTarget station)
        {
            if (station == null || model == null || !model.EconomyEnabled) return false;
            if (!KitchenModel.IsColdStorageEntry(station.spot)) return false;
            return OpenColdStorage();
        }

        /// <summary>M4-S2：卡片按钮的唯一取料入口；成功后刷新页面，失败只回原因。</summary>
        public bool TryTakeColdFromStorage(ColdSku sku, out string reason)
        {
            if (model == null || model.commerce == null) { reason = "冷柜尚未就绪。"; return false; }
            Ingredient id;
            if (!IntroduceAndFridgeContract.TryIngredientOf(sku, out id)) { reason = "这个货位不是冷冻柜。"; return false; }
            bool ok = model.commerce.TryTakeCold(id, out reason);
            if (ok && coldStorageView != null) coldStorageView.RefreshCards();
            return ok;
        }

        /// <summary>M4-S2：只放回当前手持冷料；按钮只发命令，不改库存。</summary>
        public bool TryPutBackColdFromStorage(out string reason)
        {
            if (model == null || model.commerce == null) { reason = "冷柜尚未就绪。"; return false; }
            bool ok = model.commerce.TryPutBackCold(model.held, out reason);
            if (ok && coldStorageView != null) coldStorageView.RefreshCards();
            return ok;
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
