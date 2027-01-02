using UnityEngine;
using UnityEngine.UI;

namespace Lakpura
{
    /// <summary>A see-through circle with a rim that stays equally thin at every size. It fills its rectangle.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class CircleGraphic : MaskableGraphic
    {
        const int Sides = 72;
        const float Rim = 3f;
        static readonly Color32 RimColor = new Color32(190, 255, 170, 235);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            Vector2 middle = rect.center;
            float outer = rect.width * 0.5f, inner = Mathf.Max(0, outer - Rim);
            vh.AddVert(middle, color, Vector2.zero);
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(middle + d * inner, color, Vector2.zero);
                vh.AddVert(middle + d * inner, RimColor, Vector2.zero);
                vh.AddVert(middle + d * outer, RimColor, Vector2.zero);
                if (i == 0) continue;
                int k = 1 + i * 3;
                vh.AddTriangle(0, k, k - 3);
                vh.AddTriangle(k - 2, k - 1, k + 2);
                vh.AddTriangle(k - 2, k + 2, k + 1);
            }
        }
    }
}
