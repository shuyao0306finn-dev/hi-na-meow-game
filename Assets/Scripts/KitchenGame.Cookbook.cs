using System;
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

        public bool CookbookOpen { get; private set; }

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

        bool CookbookCovered => menuOpen || tablet.IsOpen || ColdStorageOpen || M3ModalOpen || FirstDayModalOpen;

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
            if (!CookbookAvailable || cookbookClosedFrame == Time.frameCount) return false;
            if (CookbookOpen)
            {
                CloseCookbook();
                return true;
            }

            CookbookOpen = true;
            processingLocked = false;
            cookbook.SetOpen(true);
            RefreshCookbook();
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

        void RefreshCookbook()
        {
            var order = BusinessOpen && !model.WaitingForCustomer && !model.served &&
                !model.settled && !model.AllOrdersDone ? model.Order : null;

            if (!ReferenceEquals(cookbookOrder, order))
            {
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
            var recipe = cookbookOrder != null && cookbookLine < cookbookOrder.CakeCount
                ? CookbookRecipes.Find(cookbookOrder.cakes[cookbookLine]) : null;
            cookbook.Present(recipe, cookbookOrder?.CakeCount ?? 0, cookbookLine);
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
            cookbookLine = cookbookDeliveredCount = 0;
        }
    }
}
