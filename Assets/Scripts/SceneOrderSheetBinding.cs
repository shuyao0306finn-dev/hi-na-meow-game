using UnityEngine;

namespace MeowKitchen
{
    /// <summary>Scene marker for the ordering sheet; distinct from the supply-box pickup station.</summary>
    public sealed class SceneOrderSheetBinding : MonoBehaviour
    {
        public string sceneObject = "sheet";
        [TextArea] public string note;
        public Vector3 interactionCenter = Vector3.zero;
        public Vector3 interactionSize = new Vector3(1.2f, 1f, .6f);

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(.1f, .9f, .9f, .85f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(interactionCenter, interactionSize);
        }
    }
}
