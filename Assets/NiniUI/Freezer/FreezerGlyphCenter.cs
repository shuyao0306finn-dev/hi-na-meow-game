using UnityEngine;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    [RequireComponent(typeof(Text))]
    public sealed class FreezerGlyphCenter : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            var v = new UIVertex(); var min = new Vector2(float.PositiveInfinity,float.PositiveInfinity); var max = -min;
            for (int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref v,i);min=Vector2.Min(min,v.position);max=Vector2.Max(max,v.position);}
            Vector2 offset=((RectTransform)transform).rect.center-(min+max)*.5f;
            for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref v,i);v.position+=(Vector3)offset;mesh.SetUIVertex(v,i);}
        }
    }
}
