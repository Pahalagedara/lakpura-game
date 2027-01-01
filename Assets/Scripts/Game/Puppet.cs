using System.Collections.Generic;
using UnityEngine;

namespace Lakpura
{
    /// <summary>Work is also the fight. A puppet that lacks a movement uses the nearest one.</summary>
    public enum Clip { Stand, Walk, Run, Work, Dance, CarryFood, CarryWood, CarryGold }

    /// <summary>
    /// Makes arms, legs, tails and trunks move. A model's loose pieces are turned around the joints in Rigs.cs, and every
    /// pose is kept as one finished mesh that all its kind share, so that a moving one is still a single draw.
    /// </summary>
    public class Puppet
    {
        static readonly Dictionary<string, Puppet> all = new Dictionary<string, Puppet>();

        public readonly Rig Rig;
        readonly string name;
        // Kept as in the model files, where the right hand is at -x. Unity turns x round when it reads them
        readonly Vector3[] points, normals;
        readonly Vector2[] uv;
        readonly int[] triangles;
        readonly Joint[] joints; // of each vertex
        readonly Mesh[][] made = new Mesh[8][];

        /// <summary>Null for models that don't move their parts yet.</summary>
        public static Puppet Get(string model)
        {
            Puppet p;
            if (all.TryGetValue(model, out p)) return p;
            var rig = Rigs.Of(model);
            return all[model] = rig == null ? null : new Puppet(model, rig);
        }

        Puppet(string name, Rig rig)
        {
            this.name = name;
            Rig = rig;
            var m = Catalog.Get.Model(name);
            points = m.vertices; normals = m.normals; uv = m.uv; triangles = m.triangles;
            for (int i = 0; i < points.Length; i++) { points[i].x = -points[i].x; normals[i].x = -normals[i].x; }

            // Triangles that touch belong to one piece
            var group = new int[points.Length];
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < points.Length; i++)
            {
                int first;
                var key = Round(points[i]);
                if (!at.TryGetValue(key, out first)) at[key] = first = i;
                group[i] = first;
            }
            for (int i = 0; i < triangles.Length; i += 3)
                for (int k = 1; k < 3; k++) group[Top(group, triangles[i + k])] = Top(group, triangles[i]);

            var low = new Dictionary<int, Vector3Int>();
            for (int i = 0; i < points.Length; i++)
            {
                int g = Top(group, i);
                Vector3Int b, p = Round(points[i]);
                low[g] = low.TryGetValue(g, out b) ? Vector3Int.Min(b, p) : p;
            }
            // Numbered from the lowest up, then from the right hand, then from the back
            var order = new List<int>(low.Keys);
            if (order.Count != rig.Pieces.Length) throw new System.InvalidOperationException(name + " has " + order.Count + " pieces, not " + rig.Pieces.Length);
            order.Sort((a, b) =>
            {
                Vector3Int p = low[a], q = low[b];
                return p.y != q.y ? p.y.CompareTo(q.y) : p.x != q.x ? p.x.CompareTo(q.x) : p.z.CompareTo(q.z);
            });
            joints = new Joint[points.Length];
            for (int i = 0; i < points.Length; i++) joints[i] = rig.Pieces[order.IndexOf(Top(group, i))];
        }

        static Vector3Int Round(Vector3 p) { return Vector3Int.RoundToInt(p * 1000f); }
        static int Top(int[] group, int i) { while (group[i] != i) i = group[i]; return i; }

        public static int Frames(Clip clip, Rig rig) { return clip == Clip.Stand ? rig.StandFrames : clip == Clip.Work || clip == Clip.Dance ? 24 : 16; }

        /// <summary>The mesh for a moment of a movement; at goes from 0 to 1 and round again.</summary>
        public Mesh At(Clip clip, float at)
        {
            int n = Frames(clip, Rig), frame = Mathf.FloorToInt(Mathf.Repeat(at, 1f) * n) % n;
            var poses = made[(int)clip] ?? (made[(int)clip] = new Mesh[n]);
            if (poses[frame] == null) poses[frame] = Make(clip, frame / (float)n);
            return poses[frame];
        }

        // ---------------------------------------------------------------- Making a pose

        Mesh Make(Clip clip, float at)
        {
            var pose = Rig.Pose(clip, at);
            var turn = new Matrix4x4[Rig.Joints.Length];
            for (int i = 0; i < turn.Length; i++) if (Rig.Joints[i] != null) turn[i] = Turned((Joint)i, pose);

            bool load = Rig.Extras == Extras.Load && clip >= Clip.CarryFood;
            var s = new Shape();
            var place = new int[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                if (joints[i] == Joint.String || (load && joints[i] == Joint.Tool)) { place[i] = -1; continue; } // drawn anew, or both hands are full
                place[i] = s.Points.Count;
                Vector3 p = points[i], n = normals[i];
                if (joints[i] == Joint.Body && pose.TailBend != 0) BendTail(pose, ref p, ref n);
                if (joints[i] == Joint.Trunk) BendTrunk(pose, ref p, ref n);
                var m = turn[(int)joints[i]];
                s.Points.Add(m.MultiplyPoint3x4(p)); s.Normals.Add(m.MultiplyVector(n)); s.Uv.Add(uv[i]);
            }
            foreach (int i in triangles) if (place[i] >= 0) s.Triangles.Add(place[i]);
            if (load)
            {
                int first = s.Points.Count;
                AddLoad(clip, s);
                var body = turn[(int)Joint.Body];
                for (int i = first; i < s.Points.Count; i++) { s.Points[i] = body.MultiplyPoint3x4(s.Points[i]); s.Normals[i] = body.MultiplyVector(s.Normals[i]); }
            }
            if (Rig.Extras == Extras.Bow) AddString(pose, clip == Clip.Work, turn[(int)Joint.ArmFree], turn[(int)Joint.ArmTool], s);

            for (int i = 0; i < s.Points.Count; i++)
            {
                Vector3 p = s.Points[i], n = s.Normals[i];
                s.Points[i] = new Vector3(-p.x, p.y, p.z); s.Normals[i] = new Vector3(-n.x, n.y, n.z);
            }
            var mesh = new Mesh { name = name + " " + clip + " " + at };
            mesh.SetVertices(s.Points); mesh.SetNormals(s.Normals); mesh.SetUVs(0, s.Uv); mesh.SetTriangles(s.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        Matrix4x4 Turned(Joint joint, Pose pose)
        {
            var j = Rig.Joints[(int)joint];
            var t = pose[joint];
            var own = Matrix4x4.Translate(j.Pivot + new Vector3(0, t.Up, t.Forward)) * Matrix4x4.Rotate(Quaternion.Euler(-t.Swing, t.Yaw, t.Roll)) * Matrix4x4.Translate(-j.Pivot);
            if (j.Parent != Joint.None) return Turned(j.Parent, pose) * own;
            if (joint == Joint.Body) return own;
            if (t.Ride) return Matrix4x4.Translate(Turned(Joint.Body, pose).MultiplyPoint3x4(j.Pivot) - j.Pivot) * own; // a jump takes the legs along
            var body = pose[Joint.Body];
            return Matrix4x4.Translate(new Vector3(0, Mathf.Min(0, body.Up), body.Forward * 0.5f)) * own;
        }

        const int Links = 8;

        /// <summary>A wave runs down the crocodile's tail.</summary>
        static void BendTail(Pose pose, ref Vector3 p, ref Vector3 n)
        {
            const float root = -0.42f, whole = 0.88f;
            float length = root - p.z, x = 0, z = root, a = 0;
            if (length <= 0) return;
            for (int i = 0; i < Links; i++)
            {
                float far = (i + 0.5f) / Links * length / whole;
                a = pose.TailBend * far * Mathf.Sin((pose.TailAt - 0.35f * far) * Mathf.PI * 2f) * Mathf.Deg2Rad;
                x += Mathf.Sin(a) * length / Links; z -= Mathf.Cos(a) * length / Links;
            }
            var turn = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            p = turn * new Vector3(p.x, 0, 0) + new Vector3(x, p.y, z);
            n = turn * n;
        }

        /// <summary>The elephant's trunk curls more towards its tip.</summary>
        void BendTrunk(Pose pose, ref Vector3 p, ref Vector3 n)
        {
            float top = Rig.TrunkTop, front = Rig.TrunkFront, whole = Rig.TrunkLength;
            float length = Mathf.Max(0, top - p.y), x = 0, y = top, z = front;
            for (int i = 0; i < Links; i++)
            {
                float far = (i + 0.5f) / Links * length / whole, a = pose.TrunkCurl * far * Mathf.Deg2Rad;
                y -= Mathf.Cos(a) * length / Links; z += Mathf.Sin(a) * length / Links;
                x += Mathf.Sin(pose.TrunkSide * far * Mathf.Deg2Rad) * length / Links;
            }
            var turn = Quaternion.Euler(-pose.TrunkCurl * length / whole, 0, 0);
            p = turn * new Vector3(p.x, 0, p.z - front) + new Vector3(x, y, z);
            n = turn * n;
        }

        // ---------------------------------------------------------------- Things in their hands

        class Shape
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        static void AddLoad(Clip clip, Shape s)
        {
            if (clip == Clip.CarryWood)
            {
                for (int k = 0; k < 3; k++)
                    Prism(new Vector3(-0.23f, k == 2 ? 0.59f : 0.50f, k == 0 ? 0.20f : k == 1 ? 0.31f : 0.255f), Vector3.right, 0.055f, 0.055f, 0.46f, 7, Cell(0, 4), s);
                return;
            }
            var basket = new Vector3(0, 0.46f, 0.26f);
            Prism(basket, Vector3.up, 0.11f, 0.16f, 0.14f, 8, Cell(0, 15), s);
            var fill = clip == Clip.CarryGold ? Cell(0, 6) : Cell(1, 8);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 2f / 3f;
                var at = basket + (k < 3 ? new Vector3(Mathf.Sin(a) * 0.075f, 0.13f, Mathf.Cos(a) * 0.075f) : new Vector3(0, 0.16f, 0));
                Prism(at, Vector3.up, 0.065f, 0.035f, 0.06f, 5, fill, s);
            }
        }

        /// <summary>The bowstring, pulled to the hand, and the arrow on it.</summary>
        static void AddString(Pose pose, bool shooting, Matrix4x4 bow, Matrix4x4 hand, Shape s)
        {
            Vector3 nock = bow.MultiplyPoint3x4(new Vector3(0.18f, 0.60f, 0.20f)), grip = bow.MultiplyPoint3x4(new Vector3(0.18f, 0.60f, 0.36f));
            if (shooting) nock = Vector3.Lerp(nock, hand.MultiplyPoint3x4(new Vector3(-0.03f, 0.60f, 0.19f)), pose.Draw * 4f);
            foreach (float end in new[] { 0.22f, 0.98f })
            {
                var along = bow.MultiplyPoint3x4(new Vector3(0.18f, end, 0.20f)) - nock;
                Prism(nock, along.normalized, 0.007f, 0.007f, along.magnitude, 4, Cell(0, 1), s);
            }
            if (!pose.Arrow) return;
            var aim = (grip - nock).normalized;
            Prism(nock, aim, 0.010f, 0.010f, 0.50f, 4, Cell(0, 4), s);
            Prism(nock + aim * 0.50f, aim, 0.024f, 0.001f, 0.08f, 4, Cell(0, 5), s);
        }

        /// <summary>The middle of a cell of the palette, counted from the top left.</summary>
        static Vector2 Cell(int row, int column) { return new Vector2((column + 0.5f) / 16f, 1f - (row + 0.5f) / 16f); }

        static void Prism(Vector3 from, Vector3 along, float r0, float r1, float length, int sides, Vector2 colour, Shape s)
        {
            var u = Vector3.Cross(along, Mathf.Abs(along.y) > 0.5f ? Vector3.forward : Vector3.up).normalized;
            var w = Vector3.Cross(along, u);
            Vector3 to = from + along * length, middle = (from + to) * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 da = u * Mathf.Cos(a) + w * Mathf.Sin(a), db = u * Mathf.Cos(b) + w * Mathf.Sin(b);
                Face(middle, from + da * r0, from + db * r0, to + db * r1, colour, s);
                Face(middle, from + da * r0, to + db * r1, to + da * r1, colour, s);
                Face(middle, from, from + da * r0, from + db * r0, colour, s);
                Face(middle, to, to + da * r1, to + db * r1, colour, s);
            }
        }

        static void Face(Vector3 middle, Vector3 a, Vector3 b, Vector3 c, Vector2 colour, Shape s)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(n, a + b + c - middle * 3f) < 0) { var t = b; b = c; c = t; n = -n; }
            int first = s.Points.Count;
            foreach (var p in new[] { a, b, c }) { s.Points.Add(p); s.Normals.Add(n); s.Uv.Add(colour); }
            s.Triangles.Add(first); s.Triangles.Add(first + 2); s.Triangles.Add(first + 1); // turning x round shows the other side
        }
    }
}
