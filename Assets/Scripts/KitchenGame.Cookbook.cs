using System;
using System.Linq;
using NiniUI.Cookbook;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        CookbookView cookbook;
        OrderDef cookbookOrder;
        int cookbookLine;
        int cookbookDeliveredCount;
        int cookbookClosedFrame = -1;
        string cookbookRunId;
        bool cookbookDiagnosticFocus;

        public bool CookbookOpen { get; private set; }
        internal Transform CookbookEntryTarget => cookbook ? cookbook.EntryTarget : null;

        internal void InstallCookbook(Canvas canvas)
        {
            var prefab = Resources.Load<GameObject>("UI/CookbookPage");
            if (!prefab || !prefab.TryGetComponent<CookbookView>(out var view))
            {
                Debug.LogWarning("CookbookPage prefab is missing from Resources/UI.");
                return;
            }
            cookbook = Instantiate(view, canvas.transform, false);
            cookbook.Bind(this, (RectTransform)canvas.transform, world.chineseFont);
            if (!OpeningUiEnabled || !openingUiAssets.cookingHud)
                cookbook.InstallEntry((RectTransform)canvas.transform);
        }

        internal void InstallCookbookEntry(RectTransform photoButton)
        {
            cookbook?.InstallEntry((RectTransform)photoButton.parent, photoButton);
        }

        bool CookbookCovered => menuOpen || tablet.IsOpen || ColdStorageOpen || M3ModalOpen || FirstDayModalOpen ||
            tabletPhotos && tabletPhotos.IsOpen || settingsUi && settingsUi.page.gameObject.activeInHierarchy;

        bool CookbookAvailable => cookbook != null && started && !automated && !FormalBlocked &&
            !CookbookCovered && !IsBankrupt && !BusinessSaveBlocked;

        bool CookbookTextFocused()
        {
            if (!string.IsNullOrEmpty(Input.compositionString)) return true;
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (!selected) return false;
            var input = selected.GetComponentInParent<InputField>();
            return input && input.isFocused;
        }

        bool HandleCookbookInput()
        {
            cookbook?.SetEntryAvailable(CookbookAvailable);
            if (CookbookOpen && (!started || IsBankrupt || BusinessSaveBlocked || FormalBlocked))
                ResetCookbook();

            if (CookbookOpen)
            {
                RefreshCookbook();
                cookbook.SetOpen(!CookbookCovered);
                if (CookbookCovered) return false;
            }

            if (!CookbookTextFocused() && Application.isFocused &&
                (Input.GetKeyDown(KeyCode.BackQuote) || (CookbookOpen && Input.GetKeyDown(KeyCode.Escape))))
                TryToggleCookbook();

            if (!CookbookOpen) return cookbookClosedFrame == Time.frameCount;

            if (panWorkEffects) panWorkEffects.SetPaused(true);
            if (highlight) highlight.gameObject.SetActive(false);
            SetModelHighlight(null);
            return true;
        }

        internal bool TryToggleCookbook()
        {
            if (!isActiveAndEnabled || !CookbookAvailable || CookbookTextFocused() || cookbookClosedFrame == Time.frameCount) return false;
            if (CookbookOpen)
            {
                CloseCookbook();
                return true;
            }

            CookbookOpen = true;
            processingLocked = false;
            activeProcessingSpot = null;
            blockHeldKey = true;
            cookbook.SetOpen(true);
            RefreshCookbook();
            artistTutorial?.NotifyCookbookOpened();
            RefreshCursor();
            artistTutorial?.Sync();
            return true;
        }

        internal bool TrySelectCookbookLine(int line)
        {
            if (!CookbookOpen || !CookbookAvailable || cookbookOrder == null ||
                line < 0 || line >= cookbookOrder.CakeCount || line == cookbookLine)
                return false;

            cookbookLine = line;
            PresentCookbook();
            return true;
        }
        internal bool TrySelectCookbookLine(CookbookRequest request)
        {
            if(request==null||cookbookOrder==null||!ReferenceEquals(cookbookOrder,model.Order)||
                request.runId!=model.Business?.data.runId||request.orderId!=cookbookOrder.id)return false;
            int line=-1;
            for(int i=0;i<cookbookOrder.CakeCount;i++)if(request.orderLineId==CookbookLineId(cookbookOrder.id,i)&&request.recipeId==(CookbookRecipes.Find(cookbookOrder.cakes[i])?.Id??"missing")){line=i;break;}
            return line>=0&&TrySelectCookbookLine(line);
        }
        static string CookbookLineId(string orderId,int line)=>orderId+":plate:"+line;

        void RefreshCookbook()
        {
            var order = BusinessOpen && !model.WaitingForCustomer && !model.served &&
                !model.settled && !model.AllOrdersDone ? model.Order : null;

            string runId=model.Business?.data.runId;
            if (cookbookRunId!=runId || !ReferenceEquals(cookbookOrder, order))
            {
                cookbookRunId=runId;
                cookbookOrder = order;
                cookbookLine = cookbookDeliveredCount = 0;
            }
            if (order != null && model.PendingDeliveredPlateCount != cookbookDeliveredCount)
            {
                cookbookDeliveredCount = model.PendingDeliveredPlateCount;
                var delivered = model.ReadDeliveredOrderLines();
                int remaining = Array.FindIndex(delivered, accepted => !accepted);
                if (remaining >= 0) cookbookLine = remaining;
            }
            PresentCookbook();
        }

        void PresentCookbook()
        {
            if(cookbookOrder==null){cookbook.Present(null);return;}
            var delivered=model.ReadDeliveredOrderLines();
            var snapshot=new CookbookSnapshot{runId=cookbookRunId,orderId=cookbookOrder.id,selectedOrderLineId=CookbookLineId(cookbookOrder.id,cookbookLine)};
            for(int i=0;i<cookbookOrder.CakeCount;i++)snapshot.lines.Add(new CookbookOrderLine{
                orderLineId=CookbookLineId(cookbookOrder.id,i),recipeId=CookbookRecipes.Find(cookbookOrder.cakes[i])?.Id??"missing",delivered=i<delivered.Length&&delivered[i],hasTargetOverride=true,
                targetFillings=cookbookOrder.cakes[i].GroupBy(ingredient=>ingredient).Select(group=>new CookbookFilling{key=NewIngredientKeys.FirstOrDefault(pair=>pair.Value==group.Key).Key??"missing",count=group.Count()}).ToList()});
            cookbook.Present(snapshot);
        }

        void CloseCookbook()
        {
            if (!CookbookOpen) return;
            CookbookOpen = false;
            cookbookClosedFrame = Time.frameCount;
            blockHeldKey = true;
            cookbook.SetOpen(false);
            RefreshCursor();
            artistTutorial?.Sync();
        }

        void ResetCookbook()
        {
            CloseCookbook();
            cookbookOrder = null;
            cookbookRunId = null;
            cookbookLine = cookbookDeliveredCount = 0;
        }

        void OnDisable() { ResetCookbook(); }
    }
}
