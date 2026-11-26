using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.CookingHud
{
    // Center the rendered glyphs, rather than the font's advance/baseline box.
    // Different labels share one circle center without individual text offsets.
    [RequireComponent(typeof(Text))]
    public sealed class HudStatusTextCenter : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0)
                return;

            var vertex = new UIVertex();
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                min = Vector2.Min(min, vertex.position);
                max = Vector2.Max(max, vertex.position);
            }

            Vector2 offset = ((RectTransform)transform).rect.center - (min + max) * .5f;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.position += (Vector3)offset;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
