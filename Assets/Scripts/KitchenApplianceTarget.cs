using UnityEngine;
namespace MeowKitchen
{
    // Actual body collider, highlight and F interaction all resolve to the same bound station.
    public sealed class KitchenApplianceTarget:MonoBehaviour
    {
        public StationTarget station;
    }
}
