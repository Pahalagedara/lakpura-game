using System.Collections.Generic;
using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    /// <summary>Draws the simulation. It only reads from it and never changes it.</summary>
    public class WorldView
    {
        class Visual
        {
            public Transform T;
            public Entity E;
            public int Owner;                // whose colours it wears
            public Vector3 Pos;
            public float Yaw = -999f, Phase;
            public bool Seen, Veiled, Withered;
            public Renderer[] Renderers;
            public Material Own;
            public MeshFilter Shape;
            public string Model;
            public Puppet Puppet; // null without moving arms and legs
            public float DeadFor = -1f;
            public string Wall;              // which wall model it shows, and how it's turned
            public Transform LeftDoor, RightDoor;
            public float Open;               // 0: the gate is shut
            public Transform Flag;           // of a kingdom, beside its palace
        }

        public static Material Land, Ground, Paving, Bars, Ghost, Veil, Haunting, Dry;

        readonly GameRoot root;
        readonly Transform parent;
        readonly Dictionary<int, Visual> visuals = new Dictionary<int, Visual>();
        readonly List<int> gone = new List<int>();
        readonly List<Visual> dying = new List<Visual>();
        readonly OverlayMesh floor, bars, roads;
        readonly int seed;
        readonly Clouds clouds;
        readonly Texture2D groundMap;
        readonly Mesh terrain;
        readonly List<Goal> goals = new List<Goal>();
        readonly Dictionary<int, float> hitFlash = new Dictionary<int, float>();
        Cutscene scene;
        readonly List<Transform> ghosts = new List<Transform>();
        readonly List<string> ghostModels = new List<string>();
        static Mesh door;
        int wallsDrawn = -1;
        bool wallsChanged;
        Vector3 pingPos;
        Color32 pingColor;
        float pingTime = -1f;

        Simulation Sim { get { return root.Sim; } }

        public WorldView(GameRoot root, int seed)
        {
            this.root = root;
            this.seed = seed;
            LoadMaterials();
            parent = new GameObject("World").transform;
            groundMap = Models.GroundMap(root.Sim.Map, seed);
            terrain = Models.Terrain(root.Sim.Map.Size);
            Land.SetTexture("_Map", groundMap);
            Land.SetFloat("_MapSize", root.Sim.Map.Size);
            Make("Terrain", terrain, Land);
            roads = new OverlayMesh("Roads", parent, Paving);
            DrawRoads();
            floor = new OverlayMesh("Floor marks", parent, Ground);
            bars = new OverlayMesh("Bars", parent, Bars);
            clouds = new Clouds(parent, root.Sim);
        }

        public static void LoadMaterials()
        {
            if (Land != null) return;
            Land = new Material(Resources.Load<Shader>("Shaders/RtsGround"));
            var overlay = Resources.Load<Shader>("Shaders/RtsOverlay");
            Ground = new Material(overlay) { renderQueue = 2900 };
            Ground.SetFloat("_ZTest", 4); // normal depth test
            Paving = new Material(Ground) { renderQueue = 2890 };
            Bars = new Material(overlay) { renderQueue = 3100 };
            Bars.SetFloat("_ZTest", 8);   // always on top
            Ghost = new Material(overlay) { renderQueue = 3000 };
            Ghost.SetFloat("_ZTest", 4);
            Veil = new Material(Ghost);
            Veil.SetColor("_Tint", new Color(0.55f, 1f, 0.65f, 0.45f));
            Haunting = new Material(Ghost);
            Haunting.SetColor("_Tint", new Color(0.86f, 0.94f, 1f, 0.72f));
        }

        public void Destroy() { clouds.Destroy(); Object.Destroy(groundMap); Object.Destroy(terrain); Object.Destroy(parent.gameObject); }

        Transform Make(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        public void Ping(float x, float z, Color32 color)
        {
            pingPos = new Vector3(x, 0.05f, z);
            pingColor = color;
            pingTime = 0.5f;
        }

        /// <summary>Shows a cut scene in the world instead of everyone who is really there, and the player's buildings. Null ends it.</summary>
        public void Stage(Cutscene s) { scene = s; clouds.Light(s); }

        public void HideGhost()
        {
            foreach (var g in ghosts) Object.Destroy(g.gameObject);
            ghosts.Clear();
            ghostModels.Clear();
        }

        public void ShowGhost(BuildingType type, float x, float z, bool turned, bool valid)
        {
            Trim(1);
            PutGhost(0, Catalog.BuildingModel(type, 0), x, z, turned ? 90f : BuildingYaw(type));
            Tint(valid);
        }

        /// <summary>A wall that is being drawn, piece by piece, or trees, road or grass.</summary>
        public void ShowWallGhost(List<Tile> line, bool valid, BuildingType type = BuildingType.Wall)
        {
            Trim(line.Count);
            if (type != BuildingType.Wall)
            {
                for (int i = 0; i < line.Count; i++) PutGhost(i, Catalog.BuildingModel(type, 0), line[i].X + 0.5f, line[i].Y + 0.5f, 0);
                Tint(valid);
                return;
            }
            for (int i = 0; i < line.Count; i++)
            {
                var t = line[i];
                bool turned;
                string model = WallModel(Joins(t.X - 1, t.Y, true) || Has(line, t.X - 1, t.Y) || Joins(t.X + 1, t.Y, true) || Has(line, t.X + 1, t.Y),
                    Joins(t.X, t.Y - 1, false) || Has(line, t.X, t.Y - 1) || Joins(t.X, t.Y + 1, false) || Has(line, t.X, t.Y + 1), out turned);
                PutGhost(i, model, t.X + 0.5f, t.Y + 0.5f, turned ? 90f : 0f);
            }
            Tint(valid);
        }

        static bool Has(List<Tile> line, int x, int y) { foreach (var t in line) if (t.X == x && t.Y == y) return true; return false; }

        void Trim(int count)
        {
            while (ghosts.Count > count)
            {
                int last = ghosts.Count - 1;
                Object.Destroy(ghosts[last].gameObject);
                ghosts.RemoveAt(last);
                ghostModels.RemoveAt(last);
            }
        }

        void PutGhost(int i, string model, float x, float z, float yaw)
        {
            if (i == ghosts.Count) { ghosts.Add(null); ghostModels.Add(null); }
            if (ghostModels[i] != model)
            {
                if (ghosts[i] != null) Object.Destroy(ghosts[i].gameObject);
                ghosts[i] = Catalog.Get.Spawn(model, parent);
                foreach (var r in ghosts[i].GetComponentsInChildren<Renderer>()) r.sharedMaterial = Ghost;
                ghostModels[i] = model;
            }
            ghosts[i].SetPositionAndRotation(new Vector3(x, 0.03f, z), Quaternion.Euler(0, yaw, 0));
        }

        static void Tint(bool valid) { Ghost.SetColor("_Tint", valid ? new Color(0.7f, 1f, 0.7f, 0.75f) : new Color(1f, 0.35f, 0.3f, 0.7f)); }

        /// <summary>Removes a unit's model at once, with no death animation.</summary>
        public void Forget(int entityId)
        {
            Visual v;
            if (!visuals.TryGetValue(entityId, out v)) return;
            Object.Destroy(v.T.gameObject);
            visuals.Remove(entityId);
        }

        public void Flash(int entityId) { hitFlash[entityId] = Time.time + 3f; }

        // ---------------------------------------------------------------- Per frame

        public void Update(float dt, bool paused)
        {
            foreach (var v in visuals.Values) v.Seen = false;
            if (Sim.Map.Repainted.Count > 0) Repaint();
            floor.Begin();
            bars.Begin();
            var right = root.Cam.Right;
            var up = root.Cam.Up;

            foreach (var n in Sim.Nodes) UpdateNode(n, right, up);
            wallsChanged = wallsDrawn != Sim.Map.Version;
            wallsDrawn = Sim.Map.Version;
            foreach (var b in Sim.Buildings) UpdateBuilding(b, right, up);
            foreach (var u in Sim.Units) UpdateUnit(u, paused ? 0f : dt, right, up);
            foreach (var p in Sim.Projectiles) DrawArrow(p);

            gone.Clear();
            foreach (var kv in visuals) if (!kv.Value.Seen) gone.Add(kv.Key);
            foreach (int id in gone)
            {
                var v = visuals[id];
                visuals.Remove(id);
                hitFlash.Remove(id);
                if (v.E is ResourceNode || !v.E.Dead || (Simulation.IsAnimal(v.E) && ((Unit)v.E).Def.Meat > 0)) Object.Destroy(v.T.gameObject);
                else { v.DeadFor = 0; dying.Add(v); }
            }
            UpdateDying(dt);

            clouds.Update(dt);
            if (scene != null) { scene.DrawFloor(floor); scene.DrawRain(bars, right); } else { DrawGoal(); DrawDuel(); }
            if (pingTime > 0)
            {
                pingTime -= dt;
                floor.Ring(pingPos, 0.25f + pingTime * 1.2f, 0.09f, pingColor);
            }
            floor.End();
            bars.End();
        }

        /// <summary>New roads, and grass where there was none.</summary>
        void Repaint()
        {
            int n = Sim.Map.Size;
            foreach (var t in Sim.Map.Repainted)
            {
                int x = Mathf.Clamp(t.X - 1, 0, n - 3), y = Mathf.Clamp(t.Y - 1, 0, n - 3);
                Models.Repaint(groundMap, Sim.Map, seed, x, y, 3, 3);
            }
            groundMap.Apply(false);
            Sim.Map.Repainted.Clear();
            DrawRoads();
        }

        /// <summary>Four flat stones on each tile of road, no two rows alike.</summary>
        void DrawRoads()
        {
            roads.Begin();
            var map = Sim.Map;
            for (int y = 0; y < map.Size; y++)
                for (int x = 0; x < map.Size; x++)
                {
                    if (map.Tiles[map.Index(x, y)] != Lakpura.Sim.Ground.Road) continue;
                    Slab(x - 0.03f, y - 0.03f, x + 1.03f, y + 1.03f, 0.010f, new Color32(150, 126, 90, 255));
                    int h = x * 73 + y * 151;
                    float cx = x + 0.42f + h % 5 * 0.04f, cy = y + 0.42f + h % 7 * 0.027f;
                    for (int i = 0; i < 4; i++)
                    {
                        bool a = i % 2 == 0, b = i < 2;
                        byte c = (byte)(178 + (h + i * 37) % 4 * 9);
                        Slab(a ? x + 0.03f : cx + 0.03f, b ? y + 0.03f : cy + 0.03f, a ? cx - 0.03f : x + 0.97f, b ? cy - 0.03f : y + 0.97f, 0.014f, new Color32(c, (byte)(c - 12), (byte)(c - 42), 255));
                    }
                }
            roads.End();
        }

        void Slab(float x0, float z0, float x1, float z1, float y, Color32 c) { roads.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), c); }

        /// <summary>The ring of the duel, and the line along which the other king is about to charge.</summary>
        void DrawDuel()
        {
            var d = Sim.Duel;
            if (d == null) return;
            floor.Ring(new Vector3(d.X, 0.028f, d.Z), d.R, 0.12f, new Color32(255, 220, 90, 170), 56);
            if (d.Now != Duel.Part.Warn && d.Now != Duel.Part.Charge) return;
            var foe = Sim.Get(d.Foe);
            Vector3 along = new Vector3(d.DirX, 0, d.DirZ), side = new Vector3(d.DirZ, 0, -d.DirX) * Defs.ChargeWidth, from = new Vector3(foe.X, 0.032f, foe.Z);
            float length = d.Now == Duel.Part.Charge ? d.Left : Defs.ChargeLength, full = d.Now == Duel.Part.Charge ? 1f : 1f - d.Left / Defs.DuelWarns;
            while (length > 0.5f && ((from + along * length) - new Vector3(d.X, 0.032f, d.Z)).magnitude > d.R) length -= 0.25f;
            var to = from + along * length;
            floor.Quad(from - side, to - side, to + side, from + side, new Color32(255, 90, 50, 70));
            var reach = from + along * (length * full);
            floor.Quad(from - side, reach - side, reach + side, from + side, new Color32(255, 70, 40, 90)); // fills up, and then he comes
        }

        /// <summary>A pulsing ring where the mission wants someone to go.</summary>
        void DrawGoal()
        {
            if (!root.InGame || Sim.Mission == null || Sim.Winner >= 0) return;
            Sim.Mission.GetGoals(goals);
            foreach (var g in goals)
                (Sim.SeenAt(g.X, g.Z) ? floor : bars).Ring( // shines through the clouds
                    new Vector3(g.X, 0.05f, g.Z), g.R - 0.25f + Mathf.Sin(Time.time * 4f) * 0.12f, 0.16f, new Color32(255, 220, 90, 230), 36);
        }

        Visual Get(Entity e, System.Func<Transform> make)
        {
            Visual v;
            if (visuals.TryGetValue(e.Id, out v) && v.Owner != e.Owner) { Forget(e.Id); v = null; } // it has changed sides
            if (v == null)
            {
                v = new Visual { E = e, Owner = e.Owner, T = make(), Pos = new Vector3(e.X, 0, e.Z), Phase = e.Id * 0.7f };
                v.T.position = v.Pos;
                visuals[e.Id] = v;
            }
            v.Seen = true;
            return v;
        }

        /// <summary>The ship lies with its bow on the beach. The pack's other buildings already face the camera.</summary>
        static float BuildingYaw(BuildingType t) { return t == BuildingType.Ship ? 90f : t == BuildingType.StatueKing || t == BuildingType.StatueLion || t == BuildingType.StatueElephant ? 205f : t == BuildingType.Moonstone || t == BuildingType.GuardStone ? 45f : 0f; }

        void UpdateNode(ResourceNode n, Vector3 right, Vector3 up)
        {
            if (!Sim.Seen(n) && (scene == null || !scene.Clear(n.X, n.Z))) return;
            if (n.Carcass != 0) { UpdateCarcass(n, right, up); return; }
            if (visuals.TryGetValue(n.Id, out var known) && n.Amount >= n.MaxAmount) { known.Seen = true; return; }
            var v = Get(n, () =>
            {
                var t = Catalog.Get.Spawn(Catalog.NodeModel(n.Kind, n.Id * 7 % 5), parent);
                t.rotation = Quaternion.Euler(0, n.Kind == ResKind.Food ? 45f : n.Id * 47 % 360, 0);
                return t;
            });
            // Shrinks as it's used up
            float s = (0.92f + n.Id * 13 % 10 * 0.02f) * Mathf.Lerp(n.Growing && n.Kind == ResKind.Wood ? 0.22f : 0.5f, 1f, n.Amount / n.MaxAmount);
            v.T.localScale = new Vector3(s, s, s);
        }

        /// <summary>The animal itself, which falls on its side and gets smaller as it's used up.</summary>
        void UpdateCarcass(ResourceNode n, Vector3 right, Vector3 up)
        {
            var v = Get(n, () => Catalog.Get.Spawn(n.Mother && n.Carcass == UnitType.Deer ? "Deer_Doe" : Catalog.UnitModel(n.Carcass, n.Owner), parent));
            if (v.Yaw < -900f) { v.Yaw = Mathf.Atan2(n.FaceX, n.FaceZ) * Mathf.Rad2Deg; v.DeadFor = Time.time; }
            bool show = scene == null;
            if (v.T.gameObject.activeSelf != show) v.T.gameObject.SetActive(show);
            if (!show) return;
            float fall = Mathf.Clamp01((Time.time - v.DeadFor) * 3.5f), s = Mathf.Lerp(0.5f, 1f, n.Amount / n.MaxAmount);
            v.T.localScale = new Vector3(s, s, s);
            v.T.SetPositionAndRotation(new Vector3(n.X, 0.14f * fall * s, n.Z), Quaternion.Euler(0, v.Yaw, 86f * fall));
            floor.Disc(new Vector3(n.X, 0.025f, n.Z), 0.42f * s, new Color32(20, 30, 10, 80));
            // How much meat is left, once someone has started on it
            if (n.Amount < n.MaxAmount) bars.Bar(new Vector3(n.X, 0, n.Z) + up * 0.9f, right, up, 0.8f, 0.13f, n.Amount / n.MaxAmount, new Color32(240, 170, 60, 255));
        }

        /// <summary>Whether a wall next to this tile should join on to it: another wall, or the end of a gate.</summary>
        bool Joins(int x, int y, bool alongX)
        {
            var b = Sim.Map.InBounds(x, y) ? Sim.Get(Sim.Map.Occupant[Sim.Map.Index(x, y)]) as Building : null;
            return b != null && (b.Type == BuildingType.Wall || b.Type == BuildingType.Watchtower || (b.Type == BuildingType.Gate && b.Turned != alongX));
        }

        static string WallModel(bool alongX, bool alongZ, out bool turned)
        {
            turned = alongZ && !alongX;
            return alongX == alongZ ? "WallCorner" : "Wall"; // one block alone is a post
        }

        /// <summary>Gives a wall the straight or corner model, as the walls around it ask for.</summary>
        void ShapeWall(Visual v, Building b)
        {
            bool turned;
            string model = WallModel(Joins(b.TileX - 1, b.TileY, true) || Joins(b.TileX + 1, b.TileY, true), Joins(b.TileX, b.TileY - 1, false) || Joins(b.TileX, b.TileY + 1, false), out turned);
            if (v.Wall == model + turned) return;
            Object.Destroy(v.T.gameObject);
            v.T = Catalog.Get.Spawn(model, parent);
            v.T.SetPositionAndRotation(v.Pos, Quaternion.Euler(0, turned ? 90f : 0f, 0));
            v.Wall = model + turned;
        }

        // The doorway of the gate model, in tiles
        const float DoorWidth = 0.72f, DoorHeight = 1.2f;

        Transform Door(Transform gate, float side)
        {
            if (door == null)
            {
                door = new MeshBuilder().Box(DoorWidth * 0.5f, 0.02f, 0f, DoorWidth, DoorHeight, 0.07f, Color.white).Build("door");
                var uv = new Vector2[door.vertexCount];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.46875f, 0.96875f); // the palette's dark wood
                door.uv = uv;
            }
            var wood = gate.GetComponentInChildren<Renderer>().sharedMaterial;
            var t = Make("Door", door, wood);
            t.SetParent(gate, false);
            t.localPosition = new Vector3(DoorWidth * side, 0, 0);
            return t;
        }

        /// <summary>The doors swing open when someone who may pass is near.</summary>
        void SwingDoors(Visual v, Building b)
        {
            if (v.LeftDoor == null) { v.LeftDoor = Door(v.T, -1f); v.RightDoor = Door(v.T, 1f); }
            bool near = false;
            if (b.Done)
                foreach (var u in Sim.Units)
                    if (!u.Dead && u.Owner != Simulation.Wild && !Sim.Hostile(b.Owner, u.Owner) && Simulation.Dist(u, b) < 1.9f) { near = true; break; }
            v.Open = Mathf.MoveTowards(v.Open, near ? 1f : 0f, Time.deltaTime * 4f);
            v.LeftDoor.localRotation = Quaternion.Euler(0, -86f * v.Open, 0);
            v.RightDoor.localRotation = Quaternion.Euler(0, 180f + 86f * v.Open, 0);
        }

        void UpdateBuilding(Building b, Vector3 right, Vector3 up)
        {
            if (!Sim.Shown(b) && (scene == null || !scene.Clear(b.X, b.Z))) return;
            var v = Get(b, () =>
            {
                var t = Catalog.Get.Spawn(Catalog.BuildingModel(b.Type, b.Owner), parent, b.Owner);
                t.rotation = Quaternion.Euler(0, b.Type == BuildingType.Rock ? b.Id * 67 % 360 : b.Turned ? 90f : BuildingYaw(b.Type), 0);
                return t;
            });
            if (Sim.Realm && b.Type == BuildingType.Palace)
            {
                if (v.Flag == null)
                {
                    v.Flag = Catalog.Get.Flag(Sim.Players[b.Owner].Name, v.T, b.Owner);
                    v.Flag.position = new Vector3(b.X + 1.75f, 0, b.Z - 1.75f); // to the right on the screen
                }
                v.Flag.rotation = Quaternion.Euler(0, 225f + 3f * Mathf.Sin(Time.time * 0.8f + b.Id), 0); // facing the camera
            }
            if (b.Type == BuildingType.Wall && (v.Wall == null || wallsChanged)) ShapeWall(v, b);
            if (b.Type == BuildingType.Gate) SwingDoors(v, b);
            bool hidden = scene != null && (scene.Def.elsewhere || b.Type == BuildingType.SignalFire || (b.Owner == 0 && !scene.Def.keepBuildings)); // scenes bring their own fires
            if (v.T.gameObject.activeSelf == hidden) v.T.gameObject.SetActive(!hidden);
            if (hidden) return;
            v.T.localScale = new Vector3(1f, b.Done ? 1f : Mathf.Lerp(0.12f, 0.95f, b.Progress), 1f);
            if (b.Type == BuildingType.Rock) v.T.localScale = new Vector3(2.3f, 2.4f + b.Id * 7 % 5 * 0.45f, 2.3f);
            if (b.Type == BuildingType.Farm) Wither(v, Sim.Drought && !Sim.Watered(b));
            if (b.Type == BuildingType.Ship && Sim.Map.Tiles[Sim.Map.Index((int)b.X, (int)b.Z)] == Lakpura.Sim.Ground.Water)
            {
                float rise, roll, lean;
                Cutscene.Rock(Time.time, 0.35f, out rise, out roll, out lean);
                v.T.SetPositionAndRotation(new Vector3(b.X, rise - 0.12f, b.Z), Quaternion.Euler(lean, BuildingYaw(b.Type), roll));
            }
            if (b.Type == BuildingType.SignalFire)
            {
                FireGlow(floor, b.X, b.Z, b.Id, 1f);
            }
            if (b.Ceremony > 0) { Fire(b.X + Defs.FireX, b.Z + Defs.FireZ, right, up); root.Sfx.Play(Sound.Drums); }
            if (Sim.Realm && b.Done && !b.Def.Line && !b.Def.Flat && b.Def.Beauty <= 0 && b.Owner >= 0 && b.Type != BuildingType.Farm && Sim.Darkness > 0)
                for (int i = 0; i < 9; i++) floor.Disc(new Vector3(b.X, 0.013f + i * 0.001f, b.Z), b.Size * 0.5f + 1.5f - i * 0.16f, new Color32(255, 190, 90, (byte)(9 * Sim.Darkness)), 24); // lamps
            bool selected = root.SelectedBuilding == b.Id;
            if (selected)
            {
                if (b.Owner == 0 && (b.Type == BuildingType.Wedagedara || b.Type == BuildingType.YakaduraHouse)) floor.Ring(new Vector3(b.X, 0.03f, b.Z), b.Type == BuildingType.Wedagedara ? Defs.CureRange : Defs.YakaduraCalm, 0.07f, new Color32(120, 235, 140, 150), 48);
                if (b.Type == BuildingType.Hospital && b.Owner == 0) floor.Ring(new Vector3(b.X, 0.03f, b.Z), Defs.HospitalRange, 0.07f, new Color32(120, 235, 140, 150), 48);
                floor.Frame(b.X, b.Z, b.Width + 0.1f, b.Depth + 0.1f, 0.08f, 0.04f, SelectColor(b.Owner));
                if (b.HasRally && b.Owner == 0) floor.Ring(new Vector3(b.RallyX, 0.05f, b.RallyZ), 0.25f, 0.1f, new Color32(255, 220, 90, 230));
            }
            float top = b.Def.Line && b.Type != BuildingType.Wall || b.Type == BuildingType.Moonstone ? 0.6f : b.Type == BuildingType.Farm || b.Type == BuildingType.Pond || b.Type == BuildingType.Reservoir ? 0.6f : b.Type == BuildingType.Wall ? 1.5f : b.Type == BuildingType.Dagoba ? 4.3f : b.Type == BuildingType.Palace || b.Type == BuildingType.Ship ? 3.5f : 2.5f;
            var at = new Vector3(b.X, top, b.Z);
            if ((selected && !b.Def.Sacred) || !b.Done || b.RepairTime > 0 || Flashing(b.Id)) bars.Bar(at, right, up, b.Size * 0.6f, 0.13f, b.Hp / b.MaxHp, HealthColor(b.Hp / b.MaxHp));
            if (b.Type == BuildingType.Watchtower && b.Owner == 0 && b.Done && scene == null)
            {
                int men = Sim.OnTop(b); // one mark for each archer up there
                for (int i = 0; i < men; i++) bars.Bar(at + up * 0.32f + right * ((i - (men - 1) * 0.5f) * 0.26f), right, up, 0.14f, 0.14f, 1f, new Color32(255, 220, 90, 255));
            }
            if (!b.Done) bars.Bar(at - up * 0.24f, right, up, b.Size * 0.6f, 0.1f, b.Progress, new Color32(240, 200, 80, 255));
        }

        /// <summary>A paddy field without water turns brown in a drought.</summary>
        static void Wither(Visual v, bool on)
        {
            if (v.Withered == on) return;
            v.Withered = on;
            foreach (var r in v.T.GetComponentsInChildren<Renderer>())
            {
                if (v.Own == null) v.Own = r.sharedMaterial;
                if (Dry == null) { Dry = new Material(v.Own); Dry.SetColor("_BaseColor", new Color(1f, 0.66f, 0.36f)); }
                r.sharedMaterial = on ? Dry : v.Own;
            }
        }

        /// <summary>The fire of the night ceremony.</summary>
        void Fire(float x, float z, Vector3 right, Vector3 up)
        {
            FireGlow(floor, x, z, 1, 1f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, tall = (i < 5 ? 0.55f : 0.36f) * (0.8f + 0.3f * Mathf.Sin(Time.time * (9f + i) + i * 2f));
                var at = new Vector3(x + Mathf.Cos(a) * 0.08f, 0.05f, z + Mathf.Sin(a) * 0.08f);
                var tip = at + up * tall + right * (0.06f * Mathf.Sin(Time.time * 7f + i));
                bars.Quad(at - right * 0.09f, tip, tip, at + right * 0.09f, i < 5 ? new Color32(255, 120, 30, 230) : new Color32(255, 215, 90, 240));
            }
        }

        /// <summary>The light of a fire on the ground.</summary>
        public static void FireGlow(OverlayMesh floor, float x, float z, int id, float size)
        {
            float flame = size * (1f + 0.12f * Mathf.Sin(Time.time * 9f + id) + 0.08f * Mathf.Sin(Time.time * 23f));
            for (int i = 0; i < 12; i++) floor.Disc(new Vector3(x, 0.012f + i * 0.001f, z), (3.3f - i * 0.25f) * flame, new Color32(255, 125, 35, 13), 28);
        }

        void UpdateUnit(Unit u, float dt, Vector3 right, Vector3 up)
        {
            string model = Catalog.UnitModel(u);
            if (visuals.TryGetValue(u.Id, out var old) && old.Model != model) Forget(u.Id); // it has grown up
            var v = Get(u, () =>
            {
                var t = Catalog.Get.Spawn(model, parent, u.Owner);
                return t;
            });
            if (v.Shape == null)
            {
                v.Model = model;
                v.Puppet = Puppet.Get(model);
                v.Shape = v.T.GetComponentInChildren<MeshFilter>();
            }
            if (v.Yaw < -900f) v.Yaw = Mathf.Atan2(u.FaceX, u.FaceZ) * Mathf.Rad2Deg; // new: no turning on the spot
            bool big = u.Def.Big, seen = Sim.InSight(u) && scene == null;
            if (v.T.gameObject.activeSelf != seen) v.T.gameObject.SetActive(seen);
            if (!seen) { v.Pos = new Vector3(u.X, 0, u.Z); return; }

            // The simulation runs at 20 steps a second; smooth between them
            v.Pos = Vector3.Lerp(v.Pos, new Vector3(u.X, 0, u.Z), 1f - Mathf.Exp(-dt * 14f));
            float want = Mathf.Atan2(u.FaceX, u.FaceZ) * Mathf.Rad2Deg;
            v.Yaw = Mathf.LerpAngle(v.Yaw, want, 1f - Mathf.Exp(-dt * 10f));
            int swing = Swing(v.Phase);
            v.Phase += dt * (u.Moving ? v.Puppet != null ? StepRate(u, v.Puppet.Rig) : (big ? 7f : 12f) : u.Working ? 7f : 0f);
            if (u.Working && u.IsWorker && Swing(v.Phase) != swing) root.WorkSound(u);
            if (u.Type == UnitType.Ghost) SetPale(v); else SetVeil(v, u.VeilTime > 0);

            float bob = 0, lean = 0, roll = 0;
            bool loaded = u.Carrying && u.Order != Order.Idle;
            if (v.Puppet != null)
            {
                float turn = v.Phase / (Mathf.PI * 2f);
                var rig = v.Puppet.Rig;
                var clip = !u.Moving ? u.Working ? Clip.Work : Clip.Stand
                    : loaded ? u.CarryKind == ResKind.Food ? Clip.CarryFood : u.CarryKind == ResKind.Wood ? Clip.CarryWood : Clip.CarryGold
                    : (u.Def.Animal && !u.Wandering) || rig.Gallops || Sim.Charging(u) ? Clip.Run : Clip.Walk;
                // A soldier's or animal's blow lands when it hurts, a villager's stroke when the working sound is heard
                if (clip == Clip.Work) turn = rig.Strike + (u.IsMilitary || u.Def.Animal ? 1f - Mathf.Clamp01(u.Cooldown / u.Def.Cooldown) : turn - 0.25f);
                else if (clip == Clip.Stand) turn = Time.time / rig.StandSeconds + u.Id * 0.37f;
                var mesh = v.Puppet.At(clip, turn);
                if (v.Shape.sharedMesh != mesh) v.Shape.sharedMesh = mesh;
            }
            else if (u.Moving) { bob = Mathf.Abs(Mathf.Sin(v.Phase)) * 0.06f; roll = Mathf.Sin(v.Phase) * (big ? 3f : 5f); lean = 4f; }
            else if (u.Working) lean = (0.5f + 0.5f * Mathf.Sin(v.Phase)) * (big ? 9f : 20f);
            var duel = Sim.Duel != null && u.Id == Sim.Duel.Foe ? Sim.Duel : null;
            if (u.Warning > 0 || (duel != null && duel.Now == Duel.Part.Warn)) { roll = Mathf.Sin(Time.time * 7f) * 5f; lean = -4f; } // swaying, head up
            if (u.Tower != 0) { StandOnTower(v, u); return; }
            if (u.Fear >= Defs.Afraid) roll += Mathf.Sin(Time.time * 42f + u.Id) * 2.5f; // trembling
            if (u.Type == UnitType.Ghost) { bob = 0.16f + 0.1f * Mathf.Sin(Time.time * 2.2f + u.Id); lean = 7f; root.Sfx.Play(Sound.Ghost); }
            float full = u.YoungTime > 0 ? Mathf.Lerp(1f, 0.45f, u.YoungTime / Defs.YoungFor) : 1f;
            if (v.T.localScale.x != full) v.T.localScale = Vector3.one * full; // growing, or down from a tower again
            if (u.ScoldTime > 0) lean = 14f; // looks at the ground, ashamed
            v.T.position = v.Pos + Vector3.up * bob;
            v.T.rotation = Quaternion.Euler(lean, v.Yaw, roll);

            float r = u.Def.Radius;
            if (u.Type == UnitType.Ghost) { floor.Disc(new Vector3(v.Pos.x, 0.025f, v.Pos.z), 0.45f, new Color32(190, 215, 255, 40), 20); return; }
            floor.Disc(new Vector3(v.Pos.x, 0.025f, v.Pos.z), Mathf.Max(r, 0.2f) * 1.15f, new Color32(20, 30, 10, 80));
            bool selected = root.IsSelected(u.Id);
            if (selected && u.Type == UnitType.Monk) floor.Ring(new Vector3(v.Pos.x, 0.03f, v.Pos.z), Defs.MonkRange, 0.07f, new Color32(120, 235, 140, 150), 48);
            if (u.Def.Hero && !selected) floor.Ring(new Vector3(v.Pos.x, 0.032f, v.Pos.z), r * 1.25f, 0.05f, new Color32(255, 205, 70, 200), 14);
            if (u.BoostTime > 0) floor.Ring(new Vector3(v.Pos.x, 0.035f, v.Pos.z), r * 1.1f, 0.05f, new Color32(255, 190, 60, 220), 14);
            if (selected) floor.Ring(new Vector3(v.Pos.x, 0.04f, v.Pos.z), r * 1.25f, 0.06f, SelectColor(u.Owner), 14);
            var head = v.Pos + Vector3.up * u.Def.Tall;
            if (u.Owner == 0 && u.Fear >= Defs.Afraid) bars.Bar(head + up * 0.16f, right, up, 0.5f, 0.1f, u.Fear / 100f, new Color32(178, 120, 255, 255));
            if (u.Owner == 0 && u.Sick != Ill.None) bars.Bar(head + up * 0.29f, right, up, 0.5f, 0.1f, u.SickTime / Defs.SickFor, u.Sick == Ill.Fever ? new Color32(255, 130, 50, 255) : new Color32(190, 220, 60, 255));
            if (u.VeilTime > 0) floor.Ring(new Vector3(v.Pos.x, 0.035f, v.Pos.z), r * 1.1f, 0.05f, new Color32(120, 235, 140, 220), 14);
            if (u.Warning > 0)
            {
                // Out of this ring in time and it lets you go
                floor.Ring(new Vector3(v.Pos.x, 0.03f, v.Pos.z), u.Def.Temper, 0.09f, new Color32(255, 140, 50, 200), 48);
                bars.Bar(head + up * 0.3f, right, up, 0.9f, 0.15f, u.Warning / Defs.WarnTime, new Color32(255, 120, 40, 255));
            }
            if (u.Sentry && Sim.Mission != null && !Sim.Mission.Alarmed)
            {
                // How far this guard sees, and how close to calling out
                floor.Ring(new Vector3(v.Pos.x, 0.03f, v.Pos.z), Defs.SentrySight, 0.07f, new Color32(255, 110, 80, 130), 48);
                if (u.SpotTime > 0) bars.Bar(head + up * 0.3f, right, up, 0.9f, 0.15f, u.SpotTime / Defs.SentryDelay, new Color32(255, 90, 50, 255));
            }
            if (u.GuardTime > 0) floor.Ring(new Vector3(v.Pos.x, 0.035f, v.Pos.z), r * 1.1f, 0.06f, new Color32(120, 190, 255, 230), 14);
            if (u.ListenTime > 0) bars.Bar(head + up * 0.28f, right, up, 0.5f, 0.1f, u.ListenTime / Defs.BellTime, new Color32(255, 215, 90, 255));
            if (duel != null && duel.Now == Duel.Part.Dazed)
                for (int i = 0; i < 4; i++) // stars around his head
                {
                    float a = Time.time * 4f + i * Mathf.PI * 0.5f;
                    bars.Cross(head + new Vector3(Mathf.Cos(a) * 0.55f, 0.35f, Mathf.Sin(a) * 0.55f), right, up, 0.13f, new Color32(255, 225, 80, 255));
                }
            if (Sim.Duelist(u)) { bars.Bar(head + up * 0.62f, right, up, 1.7f, 0.17f, u.Hp / u.MaxHp, HealthColor(u.Hp / u.MaxHp)); return; }
            if (u.Healing && u.Owner == 0) bars.Cross(head + up * (0.22f + 0.05f * Mathf.Sin(Time.time * 4f + u.Id)), right, up, 0.13f, new Color32(110, 235, 130, 255));
            if (selected || u.Healing || Flashing(u.Id)) bars.Bar(head, right, up, big ? 0.9f : 0.55f, 0.09f, u.Hp / u.MaxHp, HealthColor(u.Hp / u.MaxHp));
            if (loaded && (v.Puppet == null || !u.Moving))
            {
                // Little load marker behind the villager
                float a = v.Yaw * Mathf.Deg2Rad;
                var back = v.Pos + new Vector3(-Mathf.Sin(a) * 0.2f, 0.62f + bob, -Mathf.Cos(a) * 0.2f);
                float s = 0.06f + u.CarryAmount * 0.007f;
                floor.Quad(back - right * s - up * s, back + right * s - up * s, back + right * s + up * s, back - right * s + up * s, ResColor(u.CarryKind));
            }
        }

        /// <summary>Archers on a watchtower look over its rail. There isn't much room, so they're smaller up there.</summary>
        void StandOnTower(Visual v, Unit u)
        {
            int place = 0;
            foreach (var o in Sim.Units) if (o.Tower == u.Tower && o.Id < u.Id) place++;
            float a = (225f + (place == 0 ? 0f : place == 1 ? -62f : 62f)) * Mathf.Deg2Rad; // the sides that face the camera
            v.Pos = new Vector3(u.X, 0, u.Z);
            v.T.localScale = Vector3.one * 0.66f;
            v.T.SetPositionAndRotation(new Vector3(u.X + Mathf.Sin(a) * 0.4f, 1.5f, u.Z + Mathf.Cos(a) * 0.4f), Quaternion.Euler(0, v.Yaw, 0));
        }

        /// <summary>How fast the legs have to go for the feet to keep up with the ground.</summary>
        static float StepRate(Unit u, Rig rig)
        {
            return Mathf.PI * 2f * u.Def.Speed * (u.Wandering ? Defs.AnimalCalmSpeed / rig.Walk : 1f / (u.Def.Animal || rig.Gallops ? rig.Run : rig.Walk));
        }

        /// <summary>Counts the strokes of the working animation.</summary>
        static int Swing(float phase) { return Mathf.FloorToInt((phase - Mathf.PI * 0.5f) / (Mathf.PI * 2f)); }

        /// <summary>Veiled people turn into green shadows of themselves.</summary>
        static Mesh pale; // the ghost, with its colours in the corners, because see-through things have no texture

        /// <summary>A ghost is see-through in its own colours.</summary>
        static void SetPale(Visual v)
        {
            if (v.Veiled) return;
            v.Veiled = true;
            var r = v.T.GetComponentInChildren<MeshRenderer>();
            if (pale == null)
            {
                var palette = (Texture2D)r.sharedMaterial.GetTexture("_BaseMap");
                pale = Object.Instantiate(v.Shape.sharedMesh);
                var uv = pale.uv;
                var colors = new Color[uv.Length];
                for (int i = 0; i < uv.Length; i++)
                {
                    var c = palette.GetPixel((int)(uv[i].x * palette.width), (int)(uv[i].y * palette.height));
                    colors[i] = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
                }
                pale.colors = colors;
            }
            v.Shape.sharedMesh = pale;
            r.sharedMaterial = Haunting;
        }

        static void SetVeil(Visual v, bool on)
        {
            if (v.Veiled == on) return;
            v.Veiled = on;
            if (v.Renderers == null) { v.Renderers = v.T.GetComponentsInChildren<Renderer>(); v.Own = v.Renderers[0].sharedMaterial; }
            foreach (var r in v.Renderers) r.sharedMaterial = on ? Veil : v.Own;
        }

        void DrawArrow(Projectile p)
        {
            if (Sim.Fog && !Sim.InSight((int)p.X, (int)p.Z)) return;
            float t = Mathf.Clamp01(p.Travelled / Mathf.Max(0.1f, p.Total));
            var target = Sim.Get(p.TargetId);
            if (target == null) return;
            var dir = new Vector3(target.X - p.X, 0, target.Z - p.Z).normalized;
            float arc = Mathf.Min(1.4f, p.Total * 0.18f);
            var pos = new Vector3(p.X, 0.7f + Mathf.Sin(t * Mathf.PI) * arc, p.Z);
            dir.y = Mathf.Cos(t * Mathf.PI) * 0.5f;
            var from = Sim.Get(p.SourceId) as Building;
            if (from != null) { pos.y += 1.2f * (1f - t); dir.y -= 1.2f / Mathf.Max(1f, p.Total); } // down from the top
            var side = root.Cam.Up * 0.025f;
            var tail = pos - dir * 0.45f;
            floor.Quad(tail - side, pos - side, pos + side, tail + side, new Color32(60, 38, 20, 255));
        }

        void UpdateDying(float dt)
        {
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var v = dying[i];
                v.DeadFor += dt;
                bool unit = v.E is Unit;
                if (v.DeadFor > (unit ? 1.6f : 1f)) { Object.Destroy(v.T.gameObject); dying.RemoveAt(i); continue; }
                if (unit)
                {
                    float fall = Mathf.Clamp01(v.DeadFor * 3f), sink = Mathf.Max(0f, v.DeadFor - 0.9f);
                    v.T.rotation = Quaternion.Euler(0, v.Yaw, 85f * fall);
                    v.T.position = v.Pos + Vector3.up * (0.12f * fall - sink * 0.9f);
                }
                else
                {
                    v.T.localScale = new Vector3(1f, 1f - v.DeadFor, 1f);
                    v.T.position = new Vector3(v.E.X + Mathf.Sin(v.DeadFor * 60f) * 0.06f, 0, v.E.Z);
                }
            }
        }

        bool Flashing(int id) { float t; return hitFlash.TryGetValue(id, out t) && Time.time < t; }

        static Color32 SelectColor(int owner) { return owner == 0 ? new Color32(150, 255, 130, 235) : owner == Simulation.Neutral ? new Color32(255, 214, 130, 235) : owner >= 4 ? (Color32)Models.Team[owner] : new Color32(255, 100, 80, 235); }

        static Color32 HealthColor(float f)
        {
            return f > 0.6f ? new Color32(110, 205, 80, 255) : f > 0.3f ? new Color32(240, 180, 50, 255) : new Color32(225, 65, 50, 255);
        }

        public static Color32 ResColor(ResKind k)
        {
            return k == ResKind.Food ? new Color32(214, 74, 70, 255) : k == ResKind.Wood ? new Color32(146, 98, 58, 255) : new Color32(246, 200, 66, 255);
        }
    }
}
