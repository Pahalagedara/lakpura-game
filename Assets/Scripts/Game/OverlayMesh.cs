using System.Collections.Generic;
using UnityEngine;

namespace Lakpura
{
    /// <summary>One mesh rebuilt every frame, so all rings, bars and shadows cost a single draw call.</summary>
    public class OverlayMesh
    {
        readonly Mesh mesh;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> tris = new List<int>();

        public OverlayMesh(string name, Transform parent, Material material)
        {
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Begin() { verts.Clear(); colors.Clear(); tris.Clear(); }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int k = 0; k < 4; k++) colors.Add(col);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        public void Disc(Vector3 c, float r, Color32 col, int sides = 10)
        {
            int i = verts.Count;
            verts.Add(c); colors.Add(col);
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                verts.Add(c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                colors.Add(col);
                tris.Add(i); tris.Add(i + 1 + k); tris.Add(i + 1 + (k + 1) % sides);
            }
        }

        public void Ring(Vector3 c, float r, float width, Color32 col, int sides = 20)
        {
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides, b = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 da = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), db = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                Quad(c + da * r, c + db * r, c + db * (r + width), c + da * (r + width), col);
            }
        }

        public void Frame(float x, float z, float sizeX, float sizeZ, float width, float y, Color32 col)
        {
            float hx = sizeX * 0.5f, ox = hx + width, h = sizeZ * 0.5f, o = h + width;
            Quad(new Vector3(x - ox, y, z - o), new Vector3(x + ox, y, z - o), new Vector3(x + ox, y, z - h), new Vector3(x - ox, y, z - h), col);
            Quad(new Vector3(x - ox, y, z + h), new Vector3(x + ox, y, z + h), new Vector3(x + ox, y, z + o), new Vector3(x - ox, y, z + o), col);
            Quad(new Vector3(x - ox, y, z - h), new Vector3(x - hx, y, z - h), new Vector3(x - hx, y, z + h), new Vector3(x - ox, y, z + h), col);
            Quad(new Vector3(x + hx, y, z - h), new Vector3(x + ox, y, z - h), new Vector3(x + ox, y, z + h), new Vector3(x + hx, y, z + h), col);
        }

        /// <summary>Health or progress bar that faces the camera.</summary>
        public void Bar(Vector3 pos, Vector3 right, Vector3 up, float width, float height, float fill, Color32 col)
        {
            Vector3 l = pos - right * width * 0.5f, pad = right * 0.03f + up * 0.03f, padN = right * 0.03f - up * 0.03f;
            Quad(l - pad, l + right * width + padN, l + right * width + up * height + pad, l + up * height - padN, new Color32(20, 16, 12, 210));
            Vector3 w = right * (width * Mathf.Clamp01(fill));
            Quad(l, l + w, l + w + up * height, l + up * height, col);
        }

        /// <summary>A plus sign that faces the camera: someone is being healed.</summary>
        public void Cross(Vector3 pos, Vector3 right, Vector3 up, float size, Color32 col)
        {
            for (int i = 0; i < 2; i++) // a dark edge first
            {
                float l = i == 0 ? size + 0.03f : size, w = i == 0 ? size * 0.35f + 0.03f : size * 0.35f;
                var c = i == 0 ? new Color32(20, 16, 12, 210) : col;
                Quad(pos - right * l - up * w, pos + right * l - up * w, pos + right * l + up * w, pos - right * l + up * w, c);
                Quad(pos - right * w - up * l, pos + right * w - up * l, pos + right * w + up * l, pos - right * w + up * l, c);
            }
        }

        public void End()
        {
            mesh.Clear();
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        }
    }
}
