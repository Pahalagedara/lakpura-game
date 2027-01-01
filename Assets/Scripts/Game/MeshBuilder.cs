using System.Collections.Generic;
using UnityEngine;

namespace Lakpura
{
    /// <summary>Builds flat-shaded, vertex-coloured low-poly meshes from simple shapes.</summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> tris = new List<int>();

        /// <summary>Adds a triangle facing away from <paramref name="inside"/>, whatever order the corners come in.</summary>
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { var t = b; b = c; c = t; n = -n; }
            n.Normalize();
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            for (int k = 0; k < 3; k++) { normals.Add(n); colors.Add(col); tris.Add(i + k); }
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color col)
        {
            Tri(a, b, c, inside, col);
            Tri(a, c, d, inside, col);
        }

        /// <summary>Box that can narrow towards the top. topW or topD of 0 makes a ridge, both a pyramid.</summary>
        public MeshBuilder Taper(float x, float y, float z, float w, float d, float topW, float topD, float h, Color col)
        {
            Vector3 P(float sx, float sz, bool top)
            {
                return new Vector3(x + sx * (top ? topW : w) * 0.5f, y + (top ? h : 0f), z + sz * (top ? topD : d) * 0.5f);
            }
            var mid = new Vector3(x, y + h * 0.5f, z);
            float[] cx = { -1, 1, 1, -1 }, cz = { -1, -1, 1, 1 };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Quad(P(cx[i], cz[i], false), P(cx[j], cz[j], false), P(cx[j], cz[j], true), P(cx[i], cz[i], true), mid, col);
            }
            Quad(P(-1, -1, true), P(1, -1, true), P(1, 1, true), P(-1, 1, true), mid, col);
            return this;
        }

        /// <summary>Box standing on y.</summary>
        public MeshBuilder Box(float x, float y, float z, float w, float h, float d, Color col)
        {
            return Taper(x, y, z, w, d, w, d, h, col);
        }

        /// <summary>Cylinder or cone standing on y.</summary>
        public MeshBuilder Cone(float x, float y, float z, float r, float topR, float h, int sides, Color col)
        {
            var mid = new Vector3(x, y + h * 0.5f, z);
            var top = new Vector3(x, y + h, z);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 da = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), db = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                var o = new Vector3(x, y, z);
                Quad(o + da * r, o + db * r, top + db * topR, top + da * topR, mid, col);
                if (topR > 0f) Tri(top, top + da * topR, top + db * topR, mid, col);
            }
            return this;
        }

        public MeshBuilder Ball(float x, float y, float z, float rx, float ry, float rz, Color col, int sides = 7)
        {
            var c = new Vector3(x, y, z);
            int rings = 4;
            Vector3 P(int ring, int side)
            {
                float v = ring * Mathf.PI / rings, u = side * Mathf.PI * 2f / sides;
                return c + new Vector3(Mathf.Sin(v) * Mathf.Cos(u) * rx, Mathf.Cos(v) * ry, Mathf.Sin(v) * Mathf.Sin(u) * rz);
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                    Quad(P(r, s), P(r, s + 1), P(r + 1, s + 1), P(r + 1, s), c, col);
            return this;
        }

        /// <summary>Square bar between two points.</summary>
        public MeshBuilder Beam(Vector3 a, Vector3 b, float thick, Color col, float endThick = -1f)
        {
            if (endThick < 0f) endThick = thick;
            var dir = (b - a).normalized;
            var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var up = Vector3.Cross(side, dir);
            var mid = (a + b) * 0.5f;
            Vector3 P(int i, bool end)
            {
                float s = i == 0 || i == 3 ? -1f : 1f, t = i < 2 ? -1f : 1f, r = (end ? endThick : thick) * 0.5f;
                return (end ? b : a) + side * (s * r) + up * (t * r);
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Quad(P(i, false), P(j, false), P(j, true), P(i, true), mid, col);
            }
            Quad(P(0, false), P(1, false), P(2, false), P(3, false), mid, col);
            Quad(P(0, true), P(1, true), P(2, true), P(3, true), mid, col);
            return this;
        }

        /// <summary>Flat tile facing up.</summary>
        public MeshBuilder Flat(float x, float y, float z, float w, float d, Color col)
        {
            float a = w * 0.5f, b = d * 0.5f;
            Quad(new Vector3(x - a, y, z - b), new Vector3(x + a, y, z - b), new Vector3(x + a, y, z + b), new Vector3(x - a, y, z + b),
                new Vector3(x, y - 1f, z), col);
            return this;
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
