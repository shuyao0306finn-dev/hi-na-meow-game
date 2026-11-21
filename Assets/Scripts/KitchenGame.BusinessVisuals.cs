using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        bool businessVisualWorking;
        Spot? businessVisualWorkSpot;
        Item businessVisualFloorPlate;

        /// <summary>Only presentation facts; asset receivers cannot issue model commands.</summary>
        public M3BusinessVisualState BusinessVisualFacts { get; private set; }

        void RecordBusinessVisualWork(bool working)
        {
            if (!formalWorld) return;
            businessVisualWorking = working;
            businessVisualWorkSpot = working && focus != null ? (Spot?)focus.spot : null;
            businessVisualFloorPlate = working && focus == null && floorFocus != null ? floorFocus.item : null;
        }

        void RefreshBusinessVisualReceivers()
        {
            if (!formalWorld || model == null || world == null) return;
            bool paused = Paused || FormalBlocked;
            bool moving = !paused && controller != null && new Vector2(controller.velocity.x, controller.velocity.z).sqrMagnitude > 0.001f;
            BusinessVisualFacts = M3BusinessVisualState.Sample(model, paused, moving, businessVisualWorkSpot, businessVisualWorking, businessVisualFloorPlate);
            // Runtime visuals are replaced by the existing binding code. Include newly created
            // receivers each frame; Canvas animations are outside the business clock.
            foreach (M3BusinessVisualReceiver receiver in world.GetComponentsInChildren<M3BusinessVisualReceiver>(false))
                if (receiver != null && receiver.isActiveAndEnabled && receiver.GetComponentInParent<Canvas>() == null)
                    receiver.Apply(BusinessVisualFacts);
        }

        void ResetBusinessVisualPresentation()
        {
            businessVisualWorking = false;
            businessVisualWorkSpot = null;
            businessVisualFloorPlate = null;
            BusinessVisualFacts = default;
            if (world == null) return;
            foreach (M3BusinessVisualReceiver receiver in world.GetComponentsInChildren<M3BusinessVisualReceiver>(true))
                if (receiver != null && receiver.GetComponentInParent<Canvas>() == null) receiver.ResetPresentation();
        }
    }
}
