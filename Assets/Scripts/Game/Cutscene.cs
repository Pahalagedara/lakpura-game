using System;
using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    // The shape of a cut scene file (Resources/Cutscenes/*.json). Times are in seconds from the start of the scene.
    // As in mission files, x and y are places on the map; h is the height above the ground.

    [Serializable]
    public class CutsceneDef
    {
        public float length;
        /// <summary>It begins in the light of dawn, which turns to day between these two times.</summary>
        public float dawnFrom, dawnTo;
        /// <summary>It begins to rain at the first time, and pours from the second. 0: no rain.</summary>
        public float rainFrom, rainTo;
        /// <summary>Ends in black instead of gliding into the game's own view.</summary>
        public bool fadeOut;
        /// <summary>The player's buildings stay in view; otherwise they are hidden like all the real people.</summary>
        public bool keepBuildings;
        /// <summary>Hides every real building: the scene is set in another place.</summary>
        public bool elsewhere;
        /// <summary>Round areas without clouds.</summary>
        public LampDef[] clear = new LampDef[0];
        public ActorDef[] actors = new ActorDef[0];
        public ShotDef[] shots = new ShotDef[0];
        public CaptionDef[] captions = new CaptionDef[0];
        public CueDef[] sounds = new CueDef[0];
    }

    [Serializable] public class LampDef { public float x, y, r; }

    [Serializable]
    public class ActorDef
    {
        public string id, model;
        public float x, y, h, yaw;
        /// <summary>Stands on this other actor until its own first move; x, y and h then count from there.</summary>
        public string on;
        public float from, until = 9999;
        /// <summary>Only there if this flag of the mission is at least 'least'.</summary>
        public string flag;
        public int least = 1;
        /// <summary>Only a dark shape.</summary>
        public bool shadow;
        /// <summary>Rocks on the water and doesn't step.</summary>
        public bool floats;
        public float scale = 1;
        /// <summary>A flickering fire light that reaches this far. 0: none.</summary>
        public float light;
        /// <summary>Dances around ringX, ringY at this many degrees a second.</summary>
        public float ring, ringX, ringY;
        public MoveDef[] moves = new MoveDef[0];
    }

    [Serializable]
    public class MoveDef
    {
        public float t, seconds = 1, x, y, h, hop;
        /// <summary>Which way to look afterwards, in degrees. Below 0: straight on.</summary>
        public float face = -1;
    }

    /// <summary>One piece of camera work. It lasts until the next shot, and the change is a cut unless 'join' is set.</summary>
    [Serializable]
    public class ShotDef
    {
        public float t, seconds = 1;
        public bool join;
        public ViewDef a = new ViewDef(), b = new ViewDef();
    }

    [Serializable] public class ViewDef { public float x, y, h, distance = 15, pitch = 48, yaw = 45; }

    [Serializable] public class CaptionDef { public float t, seconds = 4; public string speaker, text; }

    [Serializable] public class CueDef { public float t; public string sound; }

    /// <summary>
    /// Plays a cut scene with the pack's models on the mission's own map. It has its own actors and never touches
    /// the simulation, so skipping it can't change the mission.
    /// </summary>
    public class Cutscene
    {
        const float Fade = 0.35f;
        public readonly CutsceneDef Def;
        readonly GameRoot root;
        readonly Transform parent;
        readonly Transform[] bodies;
        readonly Puppet[] puppets;
        readonly MeshFilter[] shapes;
        readonly bool[] absent;
        readonly Light[] lights;
        Material dark;

        public float Time { get; private set; }
        public bool Over { get { return Time >= Def.length; } }

        public static CutsceneDef Load(string id)
        {
            var file = Resources.Load<TextAsset>("Cutscenes/" + id);
            if (file == null) throw new ArgumentException("No cut scene file called " + id);
            return JsonUtility.FromJson<CutsceneDef>(file.text);
        }

        public Cutscene(GameRoot root, CutsceneDef def)
        {
            this.root = root;
            Def = def;
            parent = new GameObject("Cut scene").transform;
            bodies = new Transform[def.actors.Length];
            puppets = new Puppet[def.actors.Length];
            shapes = new MeshFilter[def.actors.Length];
            absent = new bool[def.actors.Length];
            lights = new Light[def.actors.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                bodies[i] = Catalog.Get.Spawn(def.actors[i].model, parent);
                bodies[i].localScale *= def.actors[i].scale;
                puppets[i] = Puppet.Get(def.actors[i].model);
                shapes[i] = bodies[i].GetComponentInChildren<MeshFilter>();
                if (def.actors[i].light > 0)
                {
                    var l = lights[i] = new GameObject("Fire light").AddComponent<Light>();
                    l.transform.SetParent(bodies[i], false);
                    l.transform.localPosition = Vector3.up;
                    l.type = LightType.Point;
                    l.range = def.actors[i].light;
                    l.color = new Color(1f, 0.60f, 0.28f);
                    l.shadows = LightShadows.None;
                }
                int value = 0;
                string flag = def.actors[i].flag;
                if (!string.IsNullOrEmpty(flag)) { root.Sim.Mission.Flags.TryGetValue(flag, out value); absent[i] = value < def.actors[i].least; }
                if (!def.actors[i].shadow) continue;
                foreach (var r in bodies[i].GetComponentsInChildren<Renderer>())
                {
                    if (dark == null) { dark = new Material(r.sharedMaterial); dark.SetColor("_BaseColor", new Color(0.13f, 0.14f, 0.20f)); }
                    r.sharedMaterial = dark;
                }
            }
            Pose();
        }

        public void Destroy()
        {
            UnityEngine.Object.Destroy(parent.gameObject);
            if (dark != null) UnityEngine.Object.Destroy(dark);
        }

        public void Update(float dt)
        {
            float before = Time;
            Time += dt;
            foreach (var s in Def.sounds) if (s.t > before && s.t <= Time) root.Sfx.Play(Names.Parse<Sound>(s.sound));
            Pose();
        }

        void Pose()
        {
            float t = Mathf.Min(Time, Def.length);
            for (int i = 0; i < bodies.Length; i++)
            {
                var a = Def.actors[i];
                bool on = !absent[i] && t >= a.from && t < a.until;
                if (bodies[i].gameObject.activeSelf != on) bodies[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 p; float yaw, moving;
                Where(Def, a, t, out p, out yaw, out moving);
                float lean = 0, roll = 0;
                if (a.floats)
                {
                    float rise;
                    Rock(t, Mathf.Max(moving, 0.35f), out rise, out roll, out lean);
                    p.y += rise;
                }
                else if (a.ring != 0 && puppets[i] == null)
                {
                    float beat = t * 8f + i * 0.9f;
                    p.y += Mathf.Abs(Mathf.Sin(beat)) * 0.15f;
                    roll = Mathf.Sin(beat) * 9f;
                    lean = 7f;
                }
                else if (moving > 0 && puppets[i] == null)
                {
                    float phase = t * 12f + i * 0.7f;
                    p.y += Mathf.Abs(Mathf.Sin(phase)) * 0.06f;
                    roll = Mathf.Sin(phase) * 5f;
                    lean = 4f;
                }
                if (puppets[i] != null)
                {
                    bool steps = moving > 0 && !a.floats;
                    var rig = puppets[i].Rig;
                    // Dancers keep the beat, each a little behind the one in front
                    shapes[i].sharedMesh = a.ring != 0 ? puppets[i].At(Clip.Dance, t / 1.5f + i * 0.14f)
                        : puppets[i].At(steps ? Clip.Walk : Clip.Stand, rig.Paced ? steps ? Walked(a, t) / rig.Walk : Resting(a, i, t, rig.StandSeconds)
                            : t / (steps ? 0.44f * rig.Walk : rig.StandSeconds) + i * 0.37f);
                }
                bodies[i].SetPositionAndRotation(p, Quaternion.Euler(lean, yaw, roll));
                if (lights[i] != null) lights[i].intensity = 2.6f * (1f + 0.12f * Mathf.Sin(t * 9f + i) + 0.08f * Mathf.Sin(t * 23f + i));
            }
            var v = View(Def, t);
            root.Cam.Pose(new Vector3(v.x, v.h, v.y), v.distance, v.pitch, v.yaw);
            root.SetDawn(Def.dawnTo > 0 ? 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Def.dawnFrom, Def.dawnTo, t)) : 0f);
            root.SetRain(Rain(t));
        }

        float Rain(float t) { return Def.rainTo > 0 ? Mathf.InverseLerp(Def.rainFrom, Def.rainTo, t) : 0f; }

        /// <summary>Falling streaks around the place the camera looks at, and rings where drops land.</summary>
        public void DrawRain(OverlayMesh air, Vector3 right)
        {
            const int Drops = 260;
            const float Top = 7f;
            float heavy = Rain(Time);
            if (heavy <= 0) return;
            var v = View(Def, Mathf.Min(Time, Def.length));
            float reach = Mathf.Clamp(v.distance * 0.8f, 4f, 14f);
            Vector3 w = right * 0.012f, fall = new Vector3(0.05f, 0.42f, 0);
            for (int i = 0; i < Drops * heavy; i++)
            {
                float way = Time * (1.5f + 0.25f * (i % 5)) + i * 0.618f, n = Mathf.Floor(way);
                float x = Mathf.Repeat(Mathf.Sin(i * 12.9898f + n * 3.1f) * 43758.5f, 1f) - 0.5f, z = Mathf.Repeat(Mathf.Sin(i * 78.233f + n * 5.7f) * 24634.6f, 1f) - 0.5f;
                var p = new Vector3(v.x + x * 2f * reach, Top * (1f - (way - n)), v.y + z * 2f * reach);
                air.Quad(p - w, p + w, p + w + fall, p - w + fall, new Color32(215, 230, 245, 120));
            }
        }

        /// <summary>The rocking of a ship on the water.</summary>
        public static void Rock(float t, float amount, out float rise, out float roll, out float lean)
        {
            rise = Mathf.Sin(t * 1.7f) * 0.06f * amount;
            roll = Mathf.Sin(t * 1.25f) * 3.5f * amount;
            lean = Mathf.Sin(t * 1.7f + 1f) * 2f * amount;
        }

        bool Sea(float x, float z)
        {
            var map = root.Sim.Map; // the sea goes on beyond the map's edge
            return map.Tiles[map.Index(Mathf.Clamp(Mathf.FloorToInt(x), 0, map.Size - 1), Mathf.Clamp(Mathf.FloorToInt(z), 0, map.Size - 1))] == Ground.Water;
        }

        /// <summary>A wake behind a ship under way, and small waves around it that show how it moves.</summary>
        void DrawSea(OverlayMesh floor, ActorDef a)
        {
            Vector3 p; float yaw, moving;
            Where(Def, a, Time, out p, out yaw, out moving);
            p.y = 0.02f;
            Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward, r = new Vector3(f.z, 0, -f.x);
            // It slows down all the way in, and the wake with it
            var m = a.moves.Length > 0 ? a.moves[0] : null;
            float speed = m == null ? 0 : 1f - Mathf.Clamp01((Time - m.t) / m.seconds);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 6; i++)
                {
                    Vector3 from = p + f * (1.2f - i * 1.1f) + r * s * (0.45f + i * 0.28f), to = p + f * (0.1f - i * 1.1f) + r * s * (0.73f + i * 0.28f), w = r * 0.07f;
                    floor.Quad(from - w, to - w, to + w, from + w, new Color32(235, 248, 250, (byte)(170 * speed * (1f - i / 6f))));
                }
            int cx = Mathf.RoundToInt(p.x / 2.5f), cz = Mathf.RoundToInt(p.z / 2.5f);
            for (int j = cz - 9; j <= cz + 9; j++)
                for (int i = cx - 9; i <= cx + 9; i++)
                {
                    float n = Mathf.Repeat(Mathf.Sin(i * 12.9898f + j * 78.233f) * 43758.5f, 1f);
                    float x = (i + n) * 2.5f, z = (j + Mathf.Repeat(n * 7f, 1f)) * 2.5f, k = Mathf.Sin(Time * 1.1f + n * 40f);
                    if (k <= 0 || !Sea(x + 1.2f, z) || (new Vector3(x, 0.02f, z) - p).sqrMagnitude < 4f) continue;
                    float half = 0.25f + 0.3f * k;
                    floor.Quad(new Vector3(x - 0.03f, 0.02f, z - half), new Vector3(x + 0.03f, 0.02f, z - half), new Vector3(x + 0.03f, 0.02f, z + half), new Vector3(x - 0.03f, 0.02f, z + half), new Color32(225, 242, 248, (byte)(120 * k)));
                }
        }

        /// <summary>Shadows under those on the ground, and the sea around ships.</summary>
        public void DrawFloor(OverlayMesh floor)
        {
            foreach (var a in Def.actors) if (a.floats) DrawSea(floor, a);
            for (int i = 0; i < bodies.Length; i++)
            {
                var p = bodies[i].position;
                if (lights[i] != null)
                {
                    if (bodies[i].gameObject.activeSelf) WorldView.FireGlow(floor, p.x, p.z, i, Def.actors[i].scale);
                    continue;
                }
                if (bodies[i].gameObject.activeSelf && !Def.actors[i].floats && p.y < 0.3f) floor.Disc(new Vector3(p.x, 0.025f, p.z), 0.32f, new Color32(20, 30, 10, 80));
            }
        }

        public bool Clear(float x, float z)
        {
            foreach (var l in Def.clear) if ((l.x - x) * (l.x - x) + (l.y - z) * (l.y - z) < l.r * l.r) return true;
            return false;
        }

        /// <summary>How black the screen is: at the very start and around each cut.</summary>
        public float Black
        {
            get
            {
                float k = Mathf.Clamp01(1f - Time / 1.5f);
                if (Def.fadeOut) k = Mathf.Max(k, 1f - (Def.length - Time) / 0.8f);
                foreach (var s in Def.shots) if (!s.join && s.t > 0) k = Mathf.Max(k, 1f - Mathf.Abs(Time - s.t) / Fade);
                return k;
            }
        }

        public CaptionDef Caption
        {
            get { foreach (var c in Def.captions) if (Time >= c.t && Time < c.t + c.seconds) return c; return null; }
        }

        // ---------------------------------------------------------------- Where everything is at a given time

        /// <summary>'moving' is 1 on the way and 0 at rest. Floating things come to rest slowly.</summary>
        public static void Where(CutsceneDef def, ActorDef a, float t, out Vector3 pos, out float yaw, out float moving)
        {
            pos = new Vector3(a.x, a.h, a.y);
            yaw = a.yaw;
            moving = 0;
            if (!string.IsNullOrEmpty(a.on))
            {
                var ship = Array.Find(def.actors, s => s.id == a.on);
                if (ship == null) throw new ArgumentException("No actor called " + a.on);
                Vector3 p; float y, m;
                Where(def, ship, a.moves.Length > 0 ? Mathf.Min(t, a.moves[0].t) : t, out p, out y, out m);
                pos = p + Quaternion.Euler(0, y, 0) * pos;
                yaw += y;
            }
            if (a.ring != 0)
            {
                var centre = new Vector3(a.ringX, a.h, a.ringY);
                var d = Quaternion.Euler(0, a.ring * t, 0) * (pos - centre);
                pos = centre + d;
                yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + (a.ring > 0 ? 90f : -90f);
                moving = 1;
            }
            foreach (var m in a.moves)
            {
                if (t < m.t) break;
                var to = new Vector3(m.x, m.h, m.y);
                float k = Mathf.Clamp01((t - m.t) / m.seconds), end = t - m.t - m.seconds;
                if (a.floats) k = 1f - (1f - k) * (1f - k); // drifts to a halt
                float dx = to.x - pos.x, dz = to.z - pos.z;
                if (!a.floats && dx * dx + dz * dz > 0.0001f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, (t - m.t) / 0.25f);
                if (m.face >= 0 && end > 0) yaw = Mathf.LerpAngle(yaw, m.face, end / 0.3f);
                pos = Vector3.Lerp(pos, to, k) + Vector3.up * (m.hop * 4f * k * (1f - k));
                moving = end < 0 ? 1f : a.floats ? Mathf.Clamp01(1f - end) : 0f;
            }
        }

        /// <summary>How far an actor has walked by now.</summary>
        public static float Walked(ActorDef a, float t)
        {
            float x = a.x, y = a.y, sum = 0;
            foreach (var m in a.moves)
            {
                if (t < m.t) break;
                sum += Mathf.Sqrt((m.x - x) * (m.x - x) + (m.y - y) * (m.y - y)) * Mathf.Clamp01((t - m.t) / m.seconds);
                x = m.x; y = m.y;
            }
            return sum;
        }

        /// <summary>Where an animal is in its standing movement: at the beginning whenever it sets off or stops. Each has its own pace.</summary>
        static float Resting(ActorDef a, int index, float t, float seconds)
        {
            seconds *= 0.85f + 0.11f * (index % 4);
            if (a.moves.Length == 0) return t / seconds + index * 0.37f;
            float since = a.moves[0].t;
            foreach (var m in a.moves) if (t >= m.t + m.seconds) since = m.t + m.seconds;
            return (t - since) / seconds;
        }

        public static ViewDef View(CutsceneDef def, float t)
        {
            var s = def.shots[0];
            foreach (var n in def.shots) if (n.t <= t) s = n;
            float k = Mathf.SmoothStep(0, 1, (t - s.t) / s.seconds);
            return new ViewDef
            {
                x = Mathf.Lerp(s.a.x, s.b.x, k), y = Mathf.Lerp(s.a.y, s.b.y, k), h = Mathf.Lerp(s.a.h, s.b.h, k),
                distance = Mathf.Lerp(s.a.distance, s.b.distance, k), pitch = Mathf.Lerp(s.a.pitch, s.b.pitch, k), yaw = Mathf.LerpAngle(s.a.yaw, s.b.yaw, k)
            };
        }
    }
}
