using System.Collections.Generic;
using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    public enum Clip { Stand, Walk, Work, CarryFood, CarryWood, CarryGold }

    /// <summary>
    /// Makes the villager's arms and legs move. The model's loose pieces are turned around their joints, and every
    /// pose is kept as one finished mesh that all villagers share, so that a moving one is still a single draw.
    /// </summary>
    public class Puppet
    {
        public const int Frames = 16;
        public const float Strike = 0.70f; // where in the working movement the tool lands

        // The pieces from the lowest to the highest. 0 and 1 are the legs
        const int Pieces = 12;
        static readonly Joint[] Of = { Joint.LegA, Joint.LegB, Joint.Body, Joint.Tool, Joint.ArmFree, Joint.Body, Joint.Body, Joint.ArmTool, Joint.Head, Joint.Tool, Joint.Head, Joint.Head };
        enum Joint { Body, Head, ArmFree, ArmTool, Tool, LegA, LegB }

        /// <summary>Degrees; for arms and legs above 0 is forward, for body and head it is a bow.</summary>
        struct Pose { public float LegA, LegB, ArmFree, ArmTool, Body, Head, Up, Twist; }

        static readonly Dictionary<string, Puppet> all = new Dictionary<string, Puppet>();
        readonly Vector3[] points, normals;
        readonly Vector2[] uv;
        readonly int[] triangles;
        readonly Joint[] joints; // of each vertex
        readonly float toolSide; // -1 or 1
        readonly Mesh[] made = new Mesh[6 * Frames];

        public static bool Has(UnitType t) { return t == UnitType.Villager; }

        public static Puppet Get(string model)
        {
            Puppet p;
            if (!all.TryGetValue(model, out p)) all[model] = p = new Puppet(Catalog.Get.Model(model));
            return p;
        }

        Puppet(Mesh m)
        {
            points = m.vertices; normals = m.normals; uv = m.uv; triangles = m.triangles;

            // Triangles that touch belong to one piece
            var group = new int[points.Length];
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < points.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] * 1000f);
                int first;
                if (!at.TryGetValue(key, out first)) at[key] = first = i;
                group[i] = first;
            }
            for (int i = 0; i < triangles.Length; i += 3)
                for (int k = 1; k < 3; k++) group[Top(group, triangles[i + k])] = Top(group, triangles[i]);

            var box = new Dictionary<int, Bounds>();
            for (int i = 0; i < points.Length; i++)
            {
                int g = Top(group, i);
                Bounds b;
                if (box.TryGetValue(g, out b)) b.Encapsulate(points[i]); else b = new Bounds(points[i], Vector3.zero);
                box[g] = b;
            }
            var order = new List<int>(box.Keys);
            if (order.Count != Pieces) throw new System.InvalidOperationException(m.name + " has " + order.Count + " pieces, not " + Pieces);
            order.Sort((a, b) => box[a].min.y.CompareTo(box[b].min.y));
            toolSide = Mathf.Sign(box[order[3]].center.x);
            if (box[order[0]].center.x * toolSide > 0) { int swap = order[0]; order[0] = order[1]; order[1] = swap; } // LegB is under the tool
            joints = new Joint[points.Length];
            for (int i = 0; i < points.Length; i++) joints[i] = Of[order.IndexOf(Top(group, i))];
        }

        static int Top(int[] group, int i) { while (group[i] != i) i = group[i]; return i; }

        /// <summary>The mesh for a moment of a movement; at goes from 0 to 1 and round again.</summary>
        public Mesh At(Clip clip, float at)
        {
            int frame = Mathf.FloorToInt(Mathf.Repeat(at, 1f) * Frames) % Frames, k = (int)clip * Frames + frame;
            if (made[k] == null) made[k] = Make(clip, frame / (float)Frames);
            return made[k];
        }

        // ---------------------------------------------------------------- Movements

        static Pose PoseAt(Clip clip, float at)
        {
            float s = Mathf.Sin(at * Mathf.PI * 2f), up = Mathf.Abs(Mathf.Cos(at * Mathf.PI * 2f));
            switch (clip)
            {
                case Clip.Stand: return new Pose { ArmFree = 3 * s, ArmTool = 2 * s, Body = 1.2f * s, Head = -2 * s, Up = 0.004f * s };
                case Clip.Walk: return new Pose { LegA = 44 * s, LegB = -44 * s, ArmFree = -32 * s, ArmTool = 10 * s, Body = 5, Head = -2, Up = 0.03f * up, Twist = 6 * s };
                case Clip.Work:
                    // A slow lift, a fast stroke, a short rest
                    float a = Mathf.SmoothStep(0, 1, at < 0.55f ? at / 0.55f : 1 - (at - 0.55f) / (Strike - 0.55f));
                    return new Pose { LegA = 14, LegB = -14, ArmFree = 10 + 35 * a, ArmTool = -25 + 110 * a, Body = 18 - 24 * a, Head = -8 + 10 * a, Twist = -10 * a };
                default: return new Pose { LegA = 38 * s, LegB = -38 * s, ArmFree = 62, ArmTool = 18, Body = -5, Head = 4, Up = 0.02f * up };
            }
        }

        Mesh Make(Clip clip, float at)
        {
            var p = PoseAt(clip, at);
            bool load = clip >= Clip.CarryFood;
            Vector3 hip = new Vector3(0, 0.30f, 0), neck = new Vector3(0, 0.69f, 0), side = new Vector3(toolSide, 0, 0);
            var body = Turn(hip, p.Body, -toolSide * p.Twist, p.Up);
            var turn = new Matrix4x4[7];
            turn[(int)Joint.Body] = body;
            turn[(int)Joint.Head] = body * Turn(neck, p.Head, 0, 0);
            turn[(int)Joint.ArmFree] = body * Turn(new Vector3(0, 0.65f, 0) - side * 0.18f, -p.ArmFree, 0, 0);
            turn[(int)Joint.ArmTool] = turn[(int)Joint.Tool] = body * Turn(new Vector3(0, 0.65f, 0) + side * 0.18f, -p.ArmTool, 0, 0);
            turn[(int)Joint.LegA] = Turn(hip - side * 0.09f, -p.LegA, 0, 0);
            turn[(int)Joint.LegB] = Turn(hip + side * 0.09f, -p.LegB, 0, 0);

            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var ts = new List<int>();
            for (int i = 0; i < points.Length; i++)
            {
                var m = turn[(int)joints[i]];
                vs.Add(m.MultiplyPoint3x4(points[i])); ns.Add(m.MultiplyVector(normals[i])); us.Add(uv[i]);
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (load && joints[triangles[i]] == Joint.Tool) continue; // both hands are full
                for (int k = 0; k < 3; k++) ts.Add(triangles[i + k]);
            }
            if (load)
            {
                int first = vs.Count;
                AddLoad(clip, vs, ns, us, ts);
                for (int i = first; i < vs.Count; i++) { vs[i] = body.MultiplyPoint3x4(vs[i]); ns[i] = body.MultiplyVector(ns[i]); }
            }
            var mesh = new Mesh { name = "Villager " + clip + " " + at };
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0, us); mesh.SetTriangles(ts, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Matrix4x4 Turn(Vector3 joint, float pitch, float yaw, float up)
        {
            return Matrix4x4.Translate(joint + Vector3.up * up) * Matrix4x4.Rotate(Quaternion.Euler(pitch, yaw, 0)) * Matrix4x4.Translate(-joint);
        }

        // ---------------------------------------------------------------- What the villager carries

        static void AddLoad(Clip clip, List<Vector3> vs, List<Vector3> ns, List<Vector2> us, List<int> ts)
        {
            if (clip == Clip.CarryWood)
            {
                for (int k = 0; k < 3; k++)
                    Prism(new Vector3(-0.23f, k == 2 ? 0.59f : 0.50f, k == 0 ? 0.20f : k == 1 ? 0.31f : 0.255f), Vector3.right, 0.055f, 0.055f, 0.46f, 7, Cell(0, 4), vs, ns, us, ts);
                return;
            }
            var basket = new Vector3(0, 0.46f, 0.26f);
            Prism(basket, Vector3.up, 0.11f, 0.16f, 0.14f, 8, Cell(0, 15), vs, ns, us, ts);
            var fill = clip == Clip.CarryGold ? Cell(0, 6) : Cell(1, 8);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 2f / 3f;
                var at = basket + (k < 3 ? new Vector3(Mathf.Sin(a) * 0.075f, 0.13f, Mathf.Cos(a) * 0.075f) : new Vector3(0, 0.16f, 0));
                Prism(at, Vector3.up, 0.065f, 0.035f, 0.06f, 5, fill, vs, ns, us, ts);
            }
        }

        /// <summary>The middle of a cell of the palette, counted from the top left.</summary>
        static Vector2 Cell(int row, int column) { return new Vector2((column + 0.5f) / 16f, 1f - (row + 0.5f) / 16f); }

        static void Prism(Vector3 from, Vector3 along, float r0, float r1, float length, int sides, Vector2 colour, List<Vector3> vs, List<Vector3> ns, List<Vector2> us, List<int> ts)
        {
            var u = Vector3.Cross(along, Mathf.Abs(along.y) > 0.5f ? Vector3.forward : Vector3.up).normalized;
            var w = Vector3.Cross(along, u);
            Vector3 to = from + along * length, middle = (from + to) * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 da = u * Mathf.Cos(a) + w * Mathf.Sin(a), db = u * Mathf.Cos(b) + w * Mathf.Sin(b);
                Face(middle, from + da * r0, from + db * r0, to + db * r1, colour, vs, ns, us, ts);
                Face(middle, from + da * r0, to + db * r1, to + da * r1, colour, vs, ns, us, ts);
                Face(middle, from, from + da * r0, from + db * r0, colour, vs, ns, us, ts);
                Face(middle, to, to + da * r1, to + db * r1, colour, vs, ns, us, ts);
            }
        }

        static void Face(Vector3 middle, Vector3 a, Vector3 b, Vector3 c, Vector2 colour, List<Vector3> vs, List<Vector3> ns, List<Vector2> us, List<int> ts)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(n, a + b + c - middle * 3f) < 0) { var t = b; b = c; c = t; n = -n; }
            foreach (var p in new[] { a, b, c }) { ts.Add(vs.Count); vs.Add(p); ns.Add(n); us.Add(colour); }
        }
    }
}
