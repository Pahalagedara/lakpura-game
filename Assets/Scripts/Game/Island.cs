using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lakpura
{
    /// <summary>Resources/Island/island.json: the coast of Sri Lanka and the places on it, in degrees east and north.</summary>
    [Serializable]
    public class IslandDef
    {
        [Serializable] public class Coast { public float[] points = new float[0]; } // lon, lat, lon, lat...
        [Serializable] public class Town { public string name; public float lon, lat; public bool left; }
        [Serializable]
        public class Place
        {
            public string id, key;
            public float lon, lat;
            public float km;     // how unsure the place is: radius of the circle. 0: it is known
            public float dx, dy; // where its button stands, so that buttons don't cover each other
        }

        public string source;
        public Coast[] coasts = new Coast[0];
        public Town[] towns = new Town[0];
        public Place[] chapters = new Place[0];

        public const float KmPerDegree = 110.6f;
        const float MidLon = 80.77f, MidLat = 7.87f;

        static IslandDef loaded;
        public static IslandDef Get { get { return loaded ?? (loaded = JsonUtility.FromJson<IslandDef>(Resources.Load<TextAsset>("Island/island").text)); } }

        /// <summary>Degrees from the middle of the island, with east-west made as long as it really is.</summary>
        public static Vector2 Flat(float lon, float lat) { return new Vector2((lon - MidLon) * Mathf.Cos(MidLat * Mathf.Deg2Rad), lat - MidLat); }

        public static List<Vector2> Line(Coast c)
        {
            var l = new List<Vector2>();
            for (int i = 0; i + 1 < c.points.Length; i += 2) l.Add(Flat(c.points[i], c.points[i + 1]));
            return l;
        }

        public static float Area(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += p[j].x * p[i].y - p[i].x * p[j].y;
            return a * 0.5f;
        }

        /// <summary>Cuts a shape without holes into triangles, ear by ear.</summary>
        public static List<int> Triangles(List<Vector2> p)
        {
            var left = new List<int>();
            for (int i = 0; i < p.Count; i++) left.Add(i);
            if (Area(p) < 0) left.Reverse();
            var tris = new List<int>();
            int tries = 0;
            for (int i = 0; left.Count > 3 && tries <= left.Count; )
            {
                int n = left.Count, a = left[(i + n - 1) % n], b = left[i % n], c = left[(i + 1) % n];
                if (IsEar(p, left, a, b, c)) { tris.Add(a); tris.Add(b); tris.Add(c); left.RemoveAt(i % n); tries = 0; }
                else { i++; tries++; }
                i %= left.Count;
            }
            if (left.Count == 3) tris.AddRange(left);
            return tris;
        }

        static float Cross(Vector2 a, Vector2 b, Vector2 c) { return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); }

        static bool IsEar(List<Vector2> p, List<int> left, int a, int b, int c)
        {
            if (Cross(p[a], p[b], p[c]) < 0) return false;
            foreach (int k in left)
                if (k != a && k != b && k != c && Cross(p[a], p[b], p[k]) >= 0 && Cross(p[b], p[c], p[k]) >= 0 && Cross(p[c], p[a], p[k]) >= 0) return false;
            return true;
        }
    }

    /// <summary>Draws the island, the circles around uncertain places and the lines to their buttons.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class IslandGraphic : MaskableGraphic
    {
        public struct Mark { public Vector2 At, Button; public float Radius; public Color Color; }

        static readonly Color Land = new Color(0.46f, 0.55f, 0.30f), Shore = new Color(0.90f, 0.82f, 0.60f), Shallow = new Color(0.45f, 0.72f, 0.76f, 0.35f);
        public float Scale = 140f; // size of a degree
        public readonly List<Mark> Marks = new List<Mark>();
        readonly List<List<Vector2>> coasts = new List<List<Vector2>>();
        readonly List<List<int>> inside = new List<List<int>>();

        public void SetCoasts(IslandDef def)
        {
            foreach (var c in def.coasts) { var l = IslandDef.Line(c); coasts.Add(l); inside.Add(IslandDef.Triangles(l)); }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach (var c in coasts) Loop(vh, c, 16f, Shallow);
            for (int k = 0; k < coasts.Count; k++)
            {
                int first = vh.currentVertCount;
                foreach (var p in coasts[k]) vh.AddVert(p * Scale, Land, Vector2.zero);
                var t = inside[k];
                for (int i = 0; i < t.Count; i += 3) vh.AddTriangle(first + t[i], first + t[i + 1], first + t[i + 2]);
            }
            foreach (var c in coasts) Loop(vh, c, 2.5f, Shore);
            foreach (var m in Marks)
            {
                if (m.Radius > 0)
                {
                    Disc(vh, m.At, m.Radius, new Color(m.Color.r, m.Color.g, m.Color.b, 0.28f));
                    for (int i = 0; i < 36; i += 2) Stroke(vh, m.At + Spoke(i, 36) * m.Radius, m.At + Spoke(i + 1, 36) * m.Radius, 2f, m.Color); // dashed: not sure
                }
                else Disc(vh, m.At, 6f, m.Color);
                Stroke(vh, m.At, m.Button, 2f, m.Color);
            }
        }

        static Vector2 Spoke(int i, int n) { float a = i * Mathf.PI * 2f / n; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

        void Loop(VertexHelper vh, List<Vector2> p, float width, Color c)
        {
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) Stroke(vh, p[j] * Scale, p[i] * Scale, width, c);
        }

        static void Disc(VertexHelper vh, Vector2 at, float r, Color c)
        {
            int first = vh.currentVertCount;
            vh.AddVert(at, c, Vector2.zero);
            for (int i = 0; i < 32; i++) vh.AddVert(at + Spoke(i, 32) * r, c, Vector2.zero);
            for (int i = 0; i < 32; i++) vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % 32);
        }

        /// <summary>A line with soft edges.</summary>
        static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
        {
            if ((b - a).sqrMagnitude < 0.0001f) return;
            var d = (b - a).normalized;
            var side = new Vector2(-d.y, d.x);
            var none = new Color(c.r, c.g, c.b, 0);
            int first = vh.currentVertCount;
            float h = width * 0.5f;
            foreach (float s in new[] { -h - 1f, -h, h, h + 1f })
            {
                var col = Mathf.Abs(s) > h ? none : c;
                vh.AddVert(a + side * s, col, Vector2.zero);
                vh.AddVert(b + side * s, col, Vector2.zero);
            }
            for (int k = 0; k < 6; k += 2)
            {
                vh.AddTriangle(first + k, first + k + 1, first + k + 3);
                vh.AddTriangle(first + k, first + k + 3, first + k + 2);
            }
        }
    }
}
