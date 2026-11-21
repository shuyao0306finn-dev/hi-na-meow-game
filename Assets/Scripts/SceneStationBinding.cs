using UnityEngine;

namespace MeowKitchen
{
    /// <summary>在 FirstOrder 中可检查的美术场景工位标记；不改变模型的位置或大小。</summary>
    public sealed class SceneStationBinding : MonoBehaviour
    {
        public Spot spot;
        public bool identified;
        public string sceneObject;
        [TextArea] public string note;
        public Vector3 interactionCenter = new Vector3(0f, 1.25f, 0f);
        public Vector3 interactionSize = new Vector3(.8f, .6f, .8f);
        public bool overrideHighlight;
        public Vector3 highlightCenter = new Vector3(0f, 1.115f, 0f);
        public Vector2 highlightSize = new Vector2(1.8f, 1.16f);
        public Color highlightColor = new Color(.1f, .9f, .9f);
        public string[] highlightModels;

        void OnDrawGizmos()
        {
            if (!identified) return;
            Gizmos.color = new Color(.12f, .85f, .44f, .85f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(interactionCenter, interactionSize);
            if (overrideHighlight && (highlightModels == null || highlightModels.Length == 0))
            {
                Gizmos.color = highlightColor;
                Gizmos.DrawWireCube(highlightCenter, new Vector3(highlightSize.x, .025f, highlightSize.y));
            }
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.TransformPoint(interactionCenter + Vector3.up * .4f),
                spot + " · " + sceneObject);
#endif
        }
    }
}
