using UnityEngine;
using UnityEngine.UI;

namespace Lakpura
{
    /// <summary>A fat arrow with a dark rim that points down. It fills its rectangle.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ArrowGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Draw(vh, 0f, new Color32(30, 20, 12, 255));
            Draw(vh, 4f, color);
        }

        void Draw(VertexHelper vh, float inside, Color32 c)
        {
            var r = rectTransform.rect;
            float mid = r.center.x, neck = r.yMin + r.height * 0.55f, stem = r.width * 0.2f - inside;
            int k = vh.currentVertCount;
            vh.AddVert(new Vector3(mid, r.yMin + inside * 1.5f), c, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin + inside * 2f, neck - inside), c, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax - inside * 2f, neck - inside), c, Vector2.zero);
            vh.AddVert(new Vector3(mid - stem, neck - inside), c, Vector2.zero);
            vh.AddVert(new Vector3(mid - stem, r.yMax - inside), c, Vector2.zero);
            vh.AddVert(new Vector3(mid + stem, r.yMax - inside), c, Vector2.zero);
            vh.AddVert(new Vector3(mid + stem, neck - inside), c, Vector2.zero);
            vh.AddTriangle(k, k + 1, k + 2);
            vh.AddTriangle(k + 3, k + 4, k + 5);
            vh.AddTriangle(k + 3, k + 5, k + 6);
        }
    }
}
