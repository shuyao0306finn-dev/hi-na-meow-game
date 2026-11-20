using UnityEngine;

namespace MeowKitchen
{
    // A station marker lives under its art object, so moving the object also moves the interaction.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class KitchenStationBinding : MonoBehaviour
    {
        public Spot spot;
        public string title;
        public Transform placement;
        public Transform approach;
        public Vector2 outlineSize;
    }
}
