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
        [Serializable] public class Town { public string name; public float lon, lat, up; public bool left; } // up: name this far above the dot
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

    /// <summary>Drawn over the painted map: the way the story takes, and the circles around uncertain places.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class IslandGraphic : MaskableGraphic
    {
        public struct Mark { public Vector2 At, Button; public float Radius; public Color Color; public bool Reached; }

        static readonly Color Dark = new Color(0.10f, 0.07f, 0.04f, 0.75f), Way = new Color(1f, 0.95f, 0.78f);
        public readonly List<Mark> Marks = new List<Mark>();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int pass = 0; pass < 2; pass++) // a dark edge first, so that it stands out on grass and sea
            {
                float more = pass == 0 ? 3.5f : 0;
                for (int k = 0; k + 1 < Marks.Count; k++)
                {
                    if (!Marks[k + 1].Reached) continue;
                    Vector2 a = Marks[k].At, b = Marks[k + 1].At;
                    int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 11f));
                    for (int i = 1; i < n; i++) Disc(vh, Vector2.Lerp(a, b, i / (float)n), 2.6f + more * 0.5f, pass == 0 ? Dark : Way);
                }
                foreach (var m in Marks)
                {
                    var c = pass == 0 ? Dark : m.Color;
                    Stroke(vh, m.At, m.Button, 3f + more, c);
                    if (m.Radius <= 0) { Disc(vh, m.At, 7f + more * 0.5f, c); continue; }
                    if (pass == 1) Disc(vh, m.At, m.Radius, new Color(c.r, c.g, c.b, 0.22f));
                    for (int i = 0; i < 36; i += 2) Stroke(vh, m.At + Spoke(i, 36) * m.Radius, m.At + Spoke(i + 1, 36) * m.Radius, 3f + more, c); // dashed: not sure
                }
            }
        }

        static Vector2 Spoke(int i, int n) { float a = i * Mathf.PI * 2f / n; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

        static void Disc(VertexHelper vh, Vector2 at, float r, Color c, int sides = 32)
        {
            int first = vh.currentVertCount;
            vh.AddVert(at, c, Vector2.zero);
            for (int i = 0; i < sides; i++) vh.AddVert(at + Spoke(i, sides) * r, c, Vector2.zero);
            for (int i = 0; i < sides; i++) vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % sides);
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
