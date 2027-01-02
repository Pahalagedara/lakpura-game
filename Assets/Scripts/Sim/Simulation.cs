using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>
    /// The whole game, with no Unity code in it. The player's taps and the enemy AI both act only
    /// through the Cmd* methods, which check ownership and cost.
    /// </summary>
    public partial class Simulation
    {
        public readonly GameMap Map;
        /// <summary>0 is the player and 1 the enemy. 4 and up are more kingdoms, in Four Kingdoms.</summary>
        public readonly Player[] Players = new Player[Owners];
        public const int Neutral = 2, Wild = 3, Owners = 6;
        public readonly List<Unit> Units = new List<Unit>();
        public readonly List<Building> Buildings = new List<Building>();
        public readonly List<ResourceNode> Nodes = new List<ResourceNode>();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        /// <summary>Things that happened since the view last cleared this list.</summary>
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly List<EnemyAI> AIs = new List<EnemyAI>();
        public float Time;
        public int Winner = -1;
        /// <summary>Set in campaign missions. It then decides who wins, instead of the palaces.</summary>
        public MissionRunner Mission;
        /// <summary>What the player may build, or null for everything.</summary>
        public HashSet<BuildingType> Allowed;
        /// <summary>Units a mission lets the player train besides the usual ones.</summary>
        public readonly List<UnitType> ExtraUnits = new List<UnitType>();

        readonly Dictionary<int, Entity> byId = new Dictionary<int, Entity>();
        readonly Pathfinder pathfinder;
        int nextId = 1;
        float alertTimer;

        internal Simulation(int size = MapGenerator.MapSize)
        {
            for (int i = 0; i < Owners; i++) Players[i] = new Player { Index = i };
            Map = new GameMap(size);
            pathfinder = new Pathfinder(Map);
        }

        public static Simulation NewGame(int seed, Difficulty difficulty)
        {
            for (int attempt = 0; ; attempt++)
            {
                var sim = new Simulation();
                MapGenerator.PlaceStart(sim);
                MapGenerator.Generate(sim, seed + attempt * 7919, difficulty);
                // Lakes and forests must not cut the two bases off from each other
                var a = sim.Buildings[0]; var b = sim.Buildings[1];
                bool connected = sim.pathfinder.Find(a.X, a.Z + 3, b.TileX, b.TileY, 3, 3, 1, new List<Vec2>());
                if (!connected && attempt < 50) continue;
                sim.AIs.Add(new EnemyAI(sim, 1, difficulty));
                sim.UpdatePopulation();
                return sim;
            }
        }

        /// <summary>Sacred places, monks and the people with them, and archers on a tower: nobody attacks these.</summary>
        public static bool Safe(Entity e) { var b = e as Building; return b != null ? b.Def.Sacred : e is Unit && (((Unit)e).Def.Peaceful || ((Unit)e).Tower != 0); }

        /// <summary>Whether this owner's people fight it.</summary>
        public bool Foe(int owner, Entity e) { return Hostile(owner, e.Owner) && !Safe(e); }

        public bool CanBuildType(int owner, BuildingType t) { return !Defs.Of(t).Fixed && (Realm || !Defs.Of(t).Realm) && (owner != 0 || Allowed == null || Allowed.Contains(t)); }

        /// <summary>What an owner can train at a building.</summary>
        public List<UnitType> Trains(Building b)
        {
            var list = new List<UnitType>(b.Def.Trains);
            if (b.Owner == 0) foreach (var t in ExtraUnits) if (Defs.Of(t).TrainedAt == b.Type) list.Add(t);
            return list;
        }

        // ---------------------------------------------------------------- Lookup

        public Entity Get(int id) { Entity e; return byId.TryGetValue(id, out e) && !e.Dead ? e : null; }

        public static float Dist(Entity a, Entity b) { return Dist(a.X, a.Z, b.X, b.Z); }
        public static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Distance from a point to the edge of an entity's footprint.</summary>
        public static float EdgeDist(float x, float z, Entity e)
        {
            var b = e as Building;
            if (b != null) return RectDist(x, z, b.TileX, b.TileY, b.Width, b.Depth);
            var n = e as ResourceNode;
            if (n != null) return RectDist(x, z, n.TileX, n.TileY, 1, 1);
            return Math.Max(0f, Dist(x, z, e.X, e.Z) - ((Unit)e).Def.Radius);
        }

        static float RectDist(float x, float z, int tx, int ty, int width, int depth)
        {
            float dx = Math.Max(0f, Math.Max(tx - x, x - (tx + width)));
            float dz = Math.Max(0f, Math.Max(ty - z, z - (ty + depth)));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public bool HasFinished(int owner, BuildingType type)
        {
            foreach (var b in Buildings) if (!b.Dead && b.Owner == owner && b.Type == type && b.Done) return true;
            return false;
        }

        // ---------------------------------------------------------------- Spawning

        /// <summary>Strong Medicine: more full health. A hurt unit stays as hurt as it was.</summary>
        static void Strengthen(Unit u)
        {
            float full = (float)Math.Floor(u.MaxHp * Defs.MedicineHealth + 0.51f); // whole numbers, halves go up
            u.Hp *= full / u.MaxHp;
            u.MaxHp = full;
        }

        /// <summary>A unit changes sides, and gets what its new people have learned.</summary>
        public void Join(Unit u, int owner)
        {
            if (Players[owner].Medicine && !Players[u.Owner].Medicine) Strengthen(u);
            u.Owner = owner;
            Halt(u);
        }

        public Unit SpawnUnit(int owner, UnitType type, float x, float z)
        {
            int tx, ty;
            if (!Map.WalkableAt(x, z) && Map.NearestWalkable(x, z, out tx, out ty)) { x = tx + 0.5f; z = ty + 0.5f; }
            var d = Defs.Of(type);
            var u = new Unit { Id = nextId++, Owner = owner, Type = type, X = x, Z = z, Hp = d.Hp, MaxHp = d.Hp };
            if (owner >= 0 && Players[owner].Medicine) Strengthen(u);
            u.AcquireTimer = (u.Id % 10) * 0.05f; // spread the searches over several ticks
            if (d.Animal) { u.PostX = x; u.PostZ = z; } // its home
            Units.Add(u);
            byId[u.Id] = u;
            return u;
        }

        public Building SpawnBuilding(int owner, BuildingType type, int tx, int ty, bool finished, bool turned = false)
        {
            var d = Defs.Of(type);
            var b = new Building
            {
                Id = nextId++, Owner = owner, Type = type, TileX = tx, TileY = ty, Turned = turned,
                X = tx + d.Width(turned) * 0.5f, Z = ty + d.Depth(turned) * 0.5f, MaxHp = d.Hp,
                Hp = finished ? d.Hp : d.Hp * 0.1f, Progress = finished ? 1f : 0f
            };
            Map.Occupy(tx, ty, b.Width, b.Depth, b.Id, type != BuildingType.Farm && !d.Flat);
            OpenGate(b);
            if (type == BuildingType.Reservoir) b.Title = FreeWewaName();
            Buildings.Add(b);
            byId[b.Id] = b;
            return b;
        }

        /// <summary>A finished gate lets its owner's people and neutral people through the middle. Call this when it's finished or changes hands.</summary>
        internal void OpenGate(Building b)
        {
            if (b.Type != BuildingType.Gate) return;
            int who = 0;
            if (b.Done) for (int o = 0; o < Players.Length; o++) if (o != Wild && !Hostile(b.Owner, o)) who |= 1 << o;
            Map.LetPass(b.TileX + b.Width / 2, b.TileY + b.Depth / 2, (byte)who);
        }

        /// <summary>The first name that no wewa on the map has. Empty when they are all taken.</summary>
        string FreeWewaName()
        {
            var names = Mission != null && Mission.Def.wewas.Length > 0 ? Mission.Def.wewas : Defs.WewaNames;
            foreach (var n in names) if (!Buildings.Exists(b => !b.Dead && b.Title == n)) return n;
            return "";
        }

        public ResourceNode SpawnNode(ResKind kind, int tx, int ty, float amount)
        {
            var n = new ResourceNode
            {
                Id = nextId++, Kind = kind, TileX = tx, TileY = ty, X = tx + 0.5f, Z = ty + 0.5f,
                Amount = amount, MaxAmount = amount, Hp = 1, MaxHp = 1
            };
            Map.Occupy(tx, ty, 1, n.Id, true);
            Nodes.Add(n);
            byId[n.Id] = n;
            return n;
        }

        // ---------------------------------------------------------------- Commands

        static void SetOrder(Unit u, Order order, int target)
        {
            u.Order = order;
            u.TargetId = target;
            u.Guarding = false;
            u.Tower = 0; // comes down
            ClearPath(u);
            u.PathFails = 0;
            u.Working = false;
        }

        /// <summary>Sends units to a point, each to its own tile. With attack set they fight whatever they meet.</summary>
        public void CmdMove(int owner, List<Unit> units, float x, float z, bool attack)
        {
            int cx = (int)Math.Floor(x), cy = (int)Math.Floor(z);
            if (!Map.Walkable(cx, cy) && !Map.NearestWalkable(x, z, out cx, out cy)) return;
            int ring = 0, step = 0;
            foreach (var u in units)
            {
                if (u.Dead || u.Owner != owner) continue;
                int tx = cx, ty = cy;
                while (ring < 12)
                {
                    bool ok = RingTile(cx, cy, ring, step, out tx, out ty);
                    step++;
                    if (!ok) { ring++; step = 0; continue; }
                    if (Map.Walkable(tx, ty)) break;
                }
                if (ring >= 12) { tx = cx; ty = cy; }
                SetOrder(u, attack && u.IsMilitary ? Order.AttackMove : Order.Move, 0);
                u.DestX = tx + 0.5f; u.DestZ = ty + 0.5f;
            }
        }

        static bool RingTile(int cx, int cy, int ring, int step, out int x, out int y)
        {
            x = cx; y = cy;
            if (ring == 0) return step == 0;
            int side = ring * 2;
            if (step >= side * 4) return false;
            int k = step % side;
            switch (step / side)
            {
                case 0: x = cx - ring + k; y = cy - ring; break;
                case 1: x = cx + ring; y = cy - ring + k; break;
                case 2: x = cx + ring - k; y = cy + ring; break;
                default: x = cx - ring; y = cy + ring - k; break;
            }
            return true;
        }

        /// <summary>What tapping a target means: gather it, build it, repair it or attack it.</summary>
        public void CmdTarget(int owner, List<Unit> units, Entity target)
        {
            if (target == null || target.Dead || AtPeace(target)) return;
            var others = new List<Unit>();
            var tower = target as Building;
            int room = tower != null ? Room(tower) : 0;
            foreach (var u in units)
            {
                if (u.Dead || u.Owner != owner) continue;
                var b = target as Building;
                var n = target as ResourceNode;
                var animal = IsAnimal(target) ? (Unit)target : null;
                u.Prey = animal != null ? animal.Type : n != null ? n.Carcass : 0;
                if (animal != null && u.IsWorker) { SetOrder(u, Order.Hunt, animal.Id); u.GatherKind = ResKind.Food; }
                else if (!u.Def.Peaceful && (animal != null || Foe(owner, target))) SetOrder(u, Order.Attack, target.Id);
                else if (n != null && u.IsWorker) { SetOrder(u, Order.Gather, n.Id); u.GatherKind = n.Kind; }
                else if (b != null && b.Owner == owner && u.IsWorker)
                {
                    if (!b.Done || b.Hp < b.MaxHp) SetOrder(u, Order.Build, b.Id);
                    else if (IsField(b)) { SetOrder(u, Order.Gather, b.Id); u.GatherKind = FieldKind(b); }
                    else if (b.IsDropOff && u.Carrying) { SetOrder(u, Order.Return, 0); }
                    else others.Add(u);
                }
                else if (room > 0 && b.Owner == owner && CanClimb(u)) { room--; SetOrder(u, Order.Climb, b.Id); }
                else others.Add(u);
            }
            if (others.Count > 0) CmdMove(owner, others, target.X, target.Z, false);
        }

        public static bool CanClimb(Unit u) { return u.Def.Ranged && !u.Def.Animal; }

        /// <summary>How many archers stand on a tower.</summary>
        public int OnTop(Building b) { int n = 0; foreach (var u in Units) if (!u.Dead && u.Tower == b.Id) n++; return n; }

        /// <summary>How many more archers a tower has room for, with those on their way.</summary>
        public int Room(Building b)
        {
            if (b.Type != BuildingType.Watchtower || !b.Done) return 0;
            int n = Defs.TowerRoom;
            foreach (var u in Units) if (!u.Dead && (u.Tower == b.Id || (u.Order == Order.Climb && u.TargetId == b.Id))) n--;
            return Math.Max(0, n);
        }

        /// <summary>Calls the archers down from a tower, to where they climbed up.</summary>
        public void CmdComeDown(int owner, Building b)
        {
            if (b == null || b.Dead || b.Owner != owner) return;
            foreach (var u in Units) if (!u.Dead && u.Tower == b.Id) BackToPost(u);
        }

        /// <summary>Give the owner to also rule out ground that is still under cloud for them.</summary>
        public bool CanPlace(BuildingType type, int tx, int ty, int owner = -1, bool turned = false)
        {
            var d = Defs.Of(type);
            if (owner == 0 && Mission != null && Mission.Def.arena.r > 0 && RectDist(Mission.Def.arena.x, Mission.Def.arena.y, tx, ty, d.Width(turned), d.Depth(turned)) < Mission.Def.arena.r + 2f) return false; // kept free for the duel
            for (int y = ty; y < ty + d.Depth(turned); y++)
                for (int x = tx; x < tx + d.Width(turned); x++)
                    if (!(Map.Buildable(x, y) || ((type == BuildingType.Gate || type == BuildingType.Watchtower) && WallAt(owner, x, y) != null)) || (owner == 0 && !Seen(x, y)) || (d.Line && !Suits(type, x, y))) return false;
            return true;
        }

        /// <summary>This owner's wall on a tile, or null.</summary>
        public Building WallAt(int owner, int x, int y)
        {
            var b = Map.InBounds(x, y) ? Get(Map.Occupant[Map.Index(x, y)]) as Building : null;
            return b != null && b.Type == BuildingType.Wall && b.Owner == owner ? b : null;
        }

        /// <summary>The tiles of a wall between two points: along the longer way first, then round one corner. Leaves out tiles that are taken.</summary>
        public void WallLine(int owner, int x0, int y0, int x1, int y1, List<Tile> line)
        {
            line.Clear();
            bool alongX = Math.Abs(x1 - x0) >= Math.Abs(y1 - y0);
            int x = x0, y = y0;
            for (int n = 0; n < Defs.WallLimit; n++)
            {
                if (CanPlace(BuildingType.Wall, x, y, owner)) line.Add(new Tile(x, y));
                if (x == x1 && y == y1) return;
                if (x != x1 && (alongX || y == y1)) x += Math.Sign(x1 - x); else y += Math.Sign(y1 - y);
            }
        }

        public static Cost WallCost(int tiles, BuildingType type = BuildingType.Wall)
        {
            var c = Defs.Of(type).Cost;
            return new Cost(c.Food * tiles, c.Wood * tiles, c.Gold * tiles);
        }

        /// <summary>Builds many pieces of wall at once, or trees, road or grass, or none. Returns null on success, or the reason it failed.</summary>
        public string CmdBuildWall(int owner, List<Tile> line, List<Unit> builders, BuildingType type = BuildingType.Wall)
        {
            var d = Defs.Of(type);
            var p = Players[owner];
            if (!CanBuildType(owner, type)) return "You can't build that yet";
            if (p.Age < d.Age) return "Needs the " + Defs.Ages[d.Age].Name;
            var free = line.FindAll(t => CanPlace(type, t.X, t.Y, owner));
            if (free.Count == 0) return "Can't build there";
            if (!p.CanAfford(WallCost(free.Count, type))) return "Not enough resources";
            p.Pay(WallCost(free.Count, type));
            var made = free.ConvertAll(t => SpawnBuilding(owner, type, t.X, t.Y, false));
            var workers = builders.FindAll(u => !u.Dead && u.Owner == owner && u.IsWorker);
            for (int i = 0; i < workers.Count; i++) { SetOrder(workers[i], Order.Build, made[i * made.Count / workers.Count].Id); workers[i].Prey = 0; }
            return null;
        }

        /// <summary>Returns null on success, or the reason it failed.</summary>
        public string CmdBuild(int owner, BuildingType type, int tx, int ty, List<Unit> builders, bool turned = false)
        {
            var d = Defs.Of(type);
            var p = Players[owner];
            if (!CanBuildType(owner, type)) return "You can't build that yet";
            if (p.Age < d.Age) return "Needs the " + Defs.Ages[d.Age].Name;
            if (!p.CanAfford(d.Cost)) return "Not enough resources";
            if (!CanPlace(type, tx, ty, owner, turned)) return "Can't build there";
            p.Pay(d.Cost);
            // A gate or tower takes the place of the walls it stands on
            for (int y = ty; y < ty + d.Depth(turned); y++)
                for (int x = tx; x < tx + d.Width(turned); x++)
                {
                    var wall = WallAt(owner, x, y);
                    if (wall == null) continue;
                    p.Refund(TakeDownValue(wall));
                    byId.Remove(wall.Id);
                    Buildings.Remove(wall);
                }
            var b = SpawnBuilding(owner, type, tx, ty, false, turned);
            foreach (var u in builders)
                if (!u.Dead && u.Owner == owner && u.IsWorker) { SetOrder(u, Order.Build, b.Id); u.Prey = 0; }
            return null;
        }

        /// <summary>What the owner gets back for taking a building down.</summary>
        public static Cost TakeDownValue(Building b)
        {
            var c = b.Def.Cost;
            return new Cost(Part(c.Food), Part(c.Wood), Part(c.Gold));
        }

        static int Part(int amount) { return (int)Math.Round(amount * Defs.TakeDownRefund); }

        /// <summary>Null if the owner may take this building down, or the reason why not.</summary>
        public string WhyKeep(int owner, Building b)
        {
            if (b == null || b.Dead || b.Owner != owner || b.Def.Fixed) return "You can't take that down";
            if (!CanBuildType(owner, b.Type)) return "You couldn't build it again here";
            if (b.Def.Sacred && b.Done) return "A sacred place is never taken down";
            if (b.Advancing) return "Wait until the new age has begun";
            if (b.Brewing) return "Wait until the medicine is ready";
            if (b.Type == BuildingType.Palace && b.Done && !Buildings.Exists(o => o != b && !o.Dead && o.Owner == owner && o.Type == BuildingType.Palace && o.Done)) return "You need a palace";
            return null;
        }

        /// <summary>Takes down one's own building for a part of its price. Returns null on success, or the reason it failed.</summary>
        public string CmdTakeDown(int owner, Building b)
        {
            string why = WhyKeep(owner, b);
            if (why != null) return why;
            while (b.Queue.Count > 0) CmdCancelTrain(owner, b);
            Players[owner].Refund(TakeDownValue(b));
            b.Dead = true;
            Emit(EventKind.BuildingDestroyed, b);
            return null;
        }

        public string CmdTrain(int owner, Building b, UnitType type)
        {
            if (b == null || b.Dead || b.Owner != owner || !b.Done) return "Building isn't ready";
            if (!Trains(b).Contains(type)) return "Can't train that here";
            if (b.Queue.Count >= Defs.QueueLimit) return "Queue is full";
            var p = Players[owner];
            var d = Defs.Of(type);
            if (p.Age < d.Age) return "Needs the " + Defs.Ages[d.Age].Name;
            if (d.Limit > 0)
            {
                int have = 0;
                foreach (var u in Units) if (!u.Dead && u.Owner == owner && u.Type == type) have++;
                foreach (var o in Buildings) if (!o.Dead && o.Owner == owner) foreach (var q in o.Queue) if (q == type) have++;
                if (have >= d.Limit) return "You can have " + d.Limit + " " + d.Plural.ToLower();
            }
            if (p.PopUsed >= p.MaxPop) return "Population limit reached";
            if (p.PopUsed >= p.PopCap) return "Build more houses";
            if (!p.CanAfford(d.Cost)) return "Not enough resources";
            p.Pay(d.Cost);
            b.Queue.Add(type);
            p.PopUsed++;
            return null;
        }

        public void CmdCancelTrain(int owner, Building b)
        {
            if (b == null || b.Dead || b.Owner != owner || b.Queue.Count == 0) return;
            int last = b.Queue.Count - 1;
            Players[owner].Refund(Defs.Of(b.Queue[last]).Cost);
            b.Queue.RemoveAt(last);
            if (b.Queue.Count == 0) b.TrainProgress = 0;
            UpdatePopulation();
        }

        /// <summary>Null if the owner could start Strong Medicine here, apart from the price, or the reason why not.</summary>
        public string WhyNoMedicine(int owner, Building b)
        {
            if (b == null || b.Dead || b.Owner != owner || b.Type != BuildingType.Hospital || !b.Done) return "Needs a hospital";
            if (Players[owner].Medicine) return "Your people already have it";
            if (Buildings.Exists(o => !o.Dead && o.Owner == owner && o.Brewing)) return "It's already being made";
            return null;
        }

        public string CmdMedicine(int owner, Building b)
        {
            string why = WhyNoMedicine(owner, b);
            if (why != null) return why;
            if (!Players[owner].CanAfford(Defs.MedicineCost)) return "Not enough resources";
            Players[owner].Pay(Defs.MedicineCost);
            b.Brewing = true;
            b.BrewProgress = 0;
            return null;
        }

        public string CmdAdvance(int owner, Building palace)
        {
            var p = Players[owner];
            if (palace == null || palace.Dead || palace.Owner != owner || palace.Type != BuildingType.Palace || !palace.Done) return "Needs a palace";
            if (p.Age + 1 >= Defs.Ages.Length) return "This is the last age";
            var next = Defs.Ages[p.Age + 1];
            foreach (var b in Buildings) if (!b.Dead && b.Owner == owner && b.Advancing) return "Already advancing";
            if (!HasFinished(owner, next.Needs)) return "Build a " + Defs.Of(next.Needs).Name.ToLower() + " first";
            if (!p.CanAfford(next.Cost)) return "Not enough resources";
            p.Pay(next.Cost);
            palace.Advancing = true;
            palace.AdvanceProgress = 0;
            return null;
        }

        /// <summary>Uses a hero's ability. Returns null on success, or the reason it failed.</summary>
        public string CmdAbility(int owner, Unit hero)
        {
            if (hero == null || hero.Dead || hero.Owner != owner || hero.Def.Ability == null) return "No ability";
            if (hero.AbilityTimer > 0) return "Ready in " + (int)Math.Ceiling(hero.AbilityTimer) + " seconds";
            if (hero.Type == UnitType.Kuveni || hero.Type == UnitType.Valagamba)
            {
                bool smoke = hero.Type == UnitType.Valagamba;
                float time = smoke ? Defs.SmokeTime : Defs.VeilTime;
                if (!smoke && !NearTrees(hero.X, hero.Z)) return hero.Def.Name + " must be near trees";
                var near = Units.FindAll(u => !u.Dead && u != hero && u.Owner == owner && u.IsMilitary && Dist(u, hero) <= Defs.VeilRange);
                near.Sort((a, b) => Dist(a, hero).CompareTo(Dist(b, hero)));
                hero.VeilTime = time;
                for (int i = 0; i < near.Count && i < (smoke ? Defs.SmokeUnits : Defs.VeilUnits); i++) near[i].VeilTime = time;
            }
            else if (hero.Type == UnitType.Pandukabhaya || hero.Type == UnitType.Kavantissa)
            {
                foreach (var u in Units)
                    if (!u.Dead && u.Owner == owner && Dist(u, hero) <= Defs.CommonCauseRange) u.Hp = Math.Min(u.MaxHp, u.Hp + u.MaxHp * Defs.CommonCauseHeal);
            }
            else if (hero.Type == UnitType.Tissa)
            {
                foreach (var u in Units) if (!u.Dead && u.Owner == owner && u.IsWorker && Dist(u, hero) <= Defs.HelpingRange) u.BoostTime = Defs.HelpingTime;
            }
            else if (hero.Type == UnitType.Dutugemunu)
            {
                var near = Units.FindAll(u => !u.Dead && u != hero && u.Owner == owner && u.IsMilitary && u.Tower == 0 && Dist(u, hero) <= Defs.ChampionsRange);
                near.Sort((a, b) => Dist(a, hero).CompareTo(Dist(b, hero)));
                for (int i = 0; i < near.Count && i < Defs.Champions; i++) near[i].GuardTime = Defs.ChampionsTime;
            }
            else if (hero.Type == UnitType.Elara)
            {
                foreach (var u in Units) if (!u.Dead && Foe(owner, u) && Dist(u, hero) <= Defs.BellRange) u.ListenTime = Defs.BellTime;
            }
            else if (hero.Type == UnitType.Kandula) hero.BoostTime = Defs.GateBreakerTime;
            else if (hero.Type == UnitType.DutugemunuMounted || hero.Type == UnitType.ElaraMounted)
            {
                string why = StartCharge(hero);
                if (why != null) return why;
            }
            else foreach (var u in Units)
                if (!u.Dead && u.Owner == owner && u.IsMilitary && Dist(u, hero) <= Defs.LionsCallRange) u.BoostTime = Defs.LionsCallTime;
            hero.AbilityTimer = hero.Def.AbilityCooldown;
            Emit(EventKind.Ability, hero);
            return null;
        }

        public void CmdRally(int owner, Building b, float x, float z, Entity target)
        {
            if (b == null || b.Dead || b.Owner != owner || b.Def.Trains.Length == 0) return;
            b.HasRally = true;
            b.RallyX = x; b.RallyZ = z;
            b.RallyTargetId = target is ResourceNode ? target.Id : 0;
        }

        // ---------------------------------------------------------------- Update

        public void Step()
        {
            if (Winner >= 0) return;
            const float dt = Defs.Tick;
            Time += dt;
            alertTimer -= dt;

            if (Duel != null)
            {
                StepDuel(dt);
                UpdateVision(dt);
                if (Mission != null) Mission.Step(dt);
                RemoveDead();
                return;
            }
            foreach (var ai in AIs) ai.Step(dt);
            for (int i = 0; i < Units.Count; i++) if (!Units[i].Dead) UpdateUnit(Units[i], dt);
            Separate(dt);
            for (int i = 0; i < Buildings.Count; i++) if (!Buildings[i].Dead) UpdateBuilding(Buildings[i], dt);
            foreach (var u in Units) if (!u.Dead && u.Type == UnitType.Monk && u.Owner != Neutral) Heal(u, Defs.MonkRange, Defs.MonkHeals, dt);
            foreach (var b in Buildings) if (b.Type == BuildingType.Cave) Shelter(b, dt);
            foreach (var p in Projectiles) UpdateProjectile(p, dt);

            if (Appetite > 0) Eat(dt);
            RemoveDead();
            UpdateVision(dt);
            UpdatePopulation();
            StepFriendship(dt);
            StepLand(dt);
            StepNight(dt);
            if (Mission != null) Mission.Step(dt); else CheckWinner();
        }

        // ---------------------------------------------------------------- Dry seasons and hungry people (only in missions)

        /// <summary>The rain has failed: paddy fields away from a wewa give nothing.</summary>
        public bool Drought;
        /// <summary>Food that each of the player's people eats in a minute. 0: nobody has to eat.</summary>
        public float Appetite;
        /// <summary>How much more the player's villagers bring in, such as 0.1 for 10%.</summary>
        public float GatherBonus;
        float hunger, warnTimer;

        public int People(int owner) { int n = 0; foreach (var u in Units) if (!u.Dead && u.Owner == owner) n++; return n; }

        void Eat(float dt)
        {
            var p = Players[0];
            float each = Appetite / 60f * People(0);
            p.Stock[0] = Math.Max(0, p.Stock[0] - each * dt);
            warnTimer -= dt;
            if (p.Stock[0] < each * Defs.FoodWarning && warnTimer <= 0) { warnTimer = Defs.FoodWarning; EmitFor(0, EventKind.FoodLow); }
            if (p.Stock[0] > 0) { hunger = Math.Max(0, hunger - dt); return; }
            hunger += dt;
            if (hunger < Defs.HungerPatience) return;
            hunger = 0;
            var leaver = Units.Find(u => !u.Dead && u.Owner == 0 && u.Type == UnitType.Villager && u.Order == Order.Idle) ?? Units.FindLast(u => !u.Dead && u.Owner == 0 && u.Type == UnitType.Villager);
            if (leaver == null) return;
            Emit(EventKind.PersonLeft, leaver);
            Vanish(leaver);
        }

        /// <summary>
        /// The player's people rest in a cave. In one out in the forest nobody sees them either, as long as they stand still
        /// and nobody is on their heels. A cave that has become their home hides no one: there they have to defend themselves.
        /// </summary>
        void Shelter(Building cave, float dt)
        {
            int room = Defs.CaveRoom;
            foreach (var u in Units)
            {
                if (room == 0) return;
                if (u.Dead || u.Owner != 0 || u.Order != Order.Idle || u.Tower != 0 || u.HurtTime > 0 || Dist(u, cave) > Defs.CaveRange) continue;
                room--;
                u.Hp = Math.Min(u.MaxHp, u.Hp + u.MaxHp * Defs.CaveHeals * dt);
                if (cave.Owner != 0) u.VeilTime = Math.Max(u.VeilTime, 0.3f);
            }
        }

        void EmitFor(int owner, EventKind kind) { if (Events.Count < 500) Events.Add(new SimEvent { Kind = kind, Owner = owner }); }

        void RemoveDead()
        {
            Projectiles.RemoveAll(p => p.Dead);
            for (int i = Units.Count - 1; i >= 0; i--)
                if (Units[i].Dead) { byId.Remove(Units[i].Id); Units.RemoveAt(i); }
            for (int i = Buildings.Count - 1; i >= 0; i--)
                if (Buildings[i].Dead)
                {
                    var b = Buildings[i];
                    Map.Free(b.TileX, b.TileY, b.Width, b.Depth);
                    byId.Remove(b.Id);
                    Buildings.RemoveAt(i);
                }
            for (int i = Nodes.Count - 1; i >= 0; i--)
                if (Nodes[i].Dead)
                {
                    Map.Free(Nodes[i].TileX, Nodes[i].TileY, 1, 1);
                    byId.Remove(Nodes[i].Id);
                    Nodes.RemoveAt(i);
                }
        }

        /// <summary>Takes a unit off the map without a death.</summary>
        public void Vanish(Unit u)
        {
            if (u.Dead) return;
            u.Dead = true;
            ReleaseFarm(u);
            Emit(EventKind.Vanished, u);
        }

        internal void UpdatePopulation()
        {
            foreach (var p in Players) { p.PopCap = 0; p.PopUsed = 0; }
            foreach (var u in Units) Players[u.Owner].PopUsed++;
            foreach (var b in Buildings)
            {
                if (b.Done) Players[b.Owner].PopCap += b.Def.Pop;
                Players[b.Owner].PopUsed += b.Queue.Count;
            }
            foreach (var p in Players) p.PopCap = Math.Min(p.PopCap, p.MaxPop);
        }

        void CheckWinner()
        {
            if (Realm) { CheckKingdoms(); return; }
            bool a = HasFinished(0, BuildingType.Palace), b = HasFinished(1, BuildingType.Palace);
            if (!a) Winner = 1; else if (!b) Winner = 0;
        }

        /// <summary>Takes care of the owner's hurt people nearby. Two hospitals or monks don't heal anyone faster than one.</summary>
        void Heal(Entity b, float range, float rate, float dt)
        {
            foreach (var u in Units)
            {
                if (u.Dead || u.Healing || u.HurtTime > 0 || u.Owner != b.Owner || u.Hp >= u.MaxHp || Dist(u, b) > range) continue;
                u.Hp = Math.Min(u.MaxHp, u.Hp + u.MaxHp * rate * dt);
                u.Healing = true;
            }
        }

        /// <summary>How many people a hospital is taking care of.</summary>
        public int Patients(Building b)
        {
            int n = 0;
            foreach (var u in Units) if (!u.Dead && u.Healing && u.Owner == b.Owner && Dist(u, b) <= Defs.HospitalRange) n++;
            return n;
        }

        void UpdateBuilding(Building b, float dt)
        {
            if (!b.Done) return;
            if (b.RepairTime > 0) b.RepairTime -= dt;
            if (b.Type == BuildingType.Hospital) Heal(b, Defs.HospitalRange, Defs.HospitalHeals, dt);
            if (b.Type == BuildingType.Wedagedara) Heal(b, Defs.CureRange, Defs.WedagedaraHeals, dt);
            var d = b.Def;

            if (b.Queue.Count > 0)
            {
                b.TrainProgress += dt;
                var ud = Defs.Of(b.Queue[0]);
                if (b.TrainProgress >= ud.TrainTime)
                {
                    var type = b.Queue[0];
                    b.Queue.RemoveAt(0);
                    b.TrainProgress = 0;
                    Produce(b, type);
                }
            }

            if (b.Brewing)
            {
                b.BrewProgress += dt;
                if (b.BrewProgress >= Defs.MedicineTime)
                {
                    b.Brewing = false;
                    Players[b.Owner].Medicine = true;
                    foreach (var u in Units) if (!u.Dead && u.Owner == b.Owner) Strengthen(u);
                    Emit(EventKind.MedicineReady, b);
                }
            }

            if (b.Advancing)
            {
                b.AdvanceProgress += dt;
                if (b.AdvanceProgress >= Defs.Ages[Players[b.Owner].Age + 1].Time)
                {
                    b.Advancing = false;
                    b.AdvanceProgress = 0;
                    Players[b.Owner].Age++;
                    Emit(EventKind.AgeUp, b);
                }
            }

            if (d.Damage > 0)
            {
                b.Cooldown -= dt;
                if (b.Cooldown <= 0)
                {
                    b.Cooldown = 0.3f;
                    var target = TowerTarget(b, d.Range);
                    if (target != null) { Shoot(b, target, d.Damage); b.Cooldown = d.Cooldown; }
                }
            }
        }

        /// <summary>The nearest enemy, or angry animal, that can be shot from a building.</summary>
        Unit TowerTarget(Building b, float range)
        {
            Unit target = null;
            foreach (var u in Units)
            {
                if (u.Dead || !(Foe(b.Owner, u) || Menaces(u, b.Owner)) || HiddenFrom(b.Owner, u)) continue;
                float dist = EdgeDist(u.X, u.Z, b);
                if (dist < range) { range = dist; target = u; }
            }
            return target;
        }

        void Produce(Building b, UnitType type)
        {
            // Leave by the side nearest the rally point
            float dx = (b.HasRally ? b.RallyX : Map.Size * 0.5f) - b.X, dz = (b.HasRally ? b.RallyZ : Map.Size * 0.5f) - b.Z;
            float m = Math.Max(Math.Abs(dx), Math.Abs(dz));
            if (m < 0.01f) { dx = 0; dz = -1; m = 1; }
            float r = b.Size * 0.5f + 0.5f;
            var u = SpawnUnit(b.Owner, type, b.X + dx / m * r, b.Z + dz / m * r);
            if (b.HasRally)
            {
                var one = new List<Unit> { u };
                var node = Get(b.RallyTargetId) as ResourceNode;
                if (node != null && u.IsWorker) CmdTarget(b.Owner, one, node);
                else CmdMove(b.Owner, one, b.RallyX, b.RallyZ, true);
            }
            Emit(EventKind.UnitTrained, u);
        }

        // ---------------------------------------------------------------- Combat

        void Shoot(Entity from, Entity target, float damage)
        {
            Emit(EventKind.Shoot, from);
            Projectiles.Add(new Projectile
            {
                Id = nextId++, Owner = from.Owner, SourceId = from.Id, TargetId = target.Id,
                X = from.X, Z = from.Z, StartX = from.X, StartZ = from.Z, Damage = damage,
                Total = Math.Max(0.1f, Dist(from, target))
            });
        }

        void UpdateProjectile(Projectile p, float dt)
        {
            var target = Get(p.TargetId);
            if (target == null) { p.Dead = true; return; }
            float step = 11f * dt, d = Dist(p.X, p.Z, target.X, target.Z);
            p.Travelled += step;
            if (d <= step) { p.Dead = true; Damage(target, p.Damage, p.Owner, Get(p.SourceId), true); return; }
            p.Total = p.Travelled + d;
            p.X += (target.X - p.X) / d * step;
            p.Z += (target.Z - p.Z) / d * step;
        }

        void Damage(Entity target, float amount, int attackerOwner, Entity source, bool ranged = false)
        {
            if (target.Dead || Safe(target) || AtPeace(target)) return; // an arrow may still be on its way
            var u = target as Unit;
            if (u != null && u.GuardTime > 0) amount *= Defs.ChampionsGuard;
            target.Hp -= amount;
            Emit(EventKind.Hit, target, ranged);
            if (Duel != null) { if (target.Hp <= (target.Id == Duel.Foe ? Duel.FoeStops : 0)) EndDuel(u); return; } // nobody dies in front of everyone
            if (target.Owner == 0 && alertTimer <= 0) { alertTimer = 12f; Emit(EventKind.UnderAttack, target, false, IsAnimal(source) ? ((Unit)source).Type : 0); }

            if (u != null) u.HurtTime = Defs.HealDelay;
            if (u != null && u.Def.Animal && u.Def.GivesUp && u.Hp <= u.MaxHp * Defs.GiveUpHealth && (u.Hp > 0 || u.Def.Unkillable)) { GiveUp(u, source); return; }
            if (target.Hp <= 0)
            {
                target.Dead = true;
                if (u != null && u.Def.Animal) { AnimalDied(u); MotherDied(u, source as Unit); }
                else if (u != null)
                {
                    Players[attackerOwner].Kills++;
                    Players[u.Owner].Losses++;
                    Remember(u, attackerOwner);
                    ReleaseFarm(u);
                    Emit(EventKind.UnitDied, u);
                    if (u.Owner == 0 && Mission != null && Mission.Returns(u.Type)) Emit(EventKind.HeroFell, u);
                }
                else
                {
                    if (((Building)target).Type == BuildingType.Palace) Players[target.Owner].BeatenBy = attackerOwner;
                    Remember(target, attackerOwner);
                    Emit(EventKind.BuildingDestroyed, target);
                }
            }
            else if (u != null && u.Def.Animal) Provoke(u, source);
            else if (u != null && u.IsMilitary && u.Order == Order.Idle && source != null && !source.Dead)
                Guard(u, source);
        }

        /// <summary>Goes after an enemy without having been told to, and remembers where it stood.</summary>
        static void Guard(Unit u, Entity enemy)
        {
            SetOrder(u, Order.Attack, enemy.Id);
            u.Guarding = true;
            u.PostX = u.X; u.PostZ = u.Z;
        }

        /// <summary>Whether a unit can walk up to something, or shoot it from where it stands. False when walls, water or trees keep them apart.</summary>
        bool CanReach(Unit u, Entity e)
        {
            int from = Map.Region(u.Owner, (int)Math.Floor(u.X), (int)Math.Floor(u.Z));
            if (from == 0 || (u.Def.Ranged && EdgeDist(u.X, u.Z, e) <= u.Def.Range)) return true;
            int x0 = (int)Math.Floor(e.X), y0 = (int)Math.Floor(e.Z), x1 = x0, y1 = y0;
            var b = e as Building;
            if (b != null) { x0 = b.TileX - 1; y0 = b.TileY - 1; x1 = b.TileX + b.Width; y1 = b.TileY + b.Depth; }
            else if (e is ResourceNode) { x0--; y0--; x1++; y1++; }
            else if (Map.Region(u.Owner, x0, y0) == 0) return true; // in a doorway
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) if (Map.Region(u.Owner, x, y) == from) return true;
            return false;
        }

        /// <summary>The wall or gate to break when a unit can't get to where it was sent. Null when the way is open. Gates are weaker, so they come first.</summary>
        Building Barrier(Unit u)
        {
            int from = Map.Region(u.Owner, (int)Math.Floor(u.X), (int)Math.Floor(u.Z)), to = Map.Region(u.Owner, (int)Math.Floor(u.DestX), (int)Math.Floor(u.DestZ));
            if (from == 0 || to == 0 || from == to) return null;
            Building best = null;
            float bestD = Defs.BreachSight;
            foreach (var b in Buildings)
            {
                if (b.Dead || !b.IsBarrier || !Foe(u.Owner, b) || HiddenFrom(u.Owner, b)) continue;
                float d = EdgeDist(u.X, u.Z, b) - (b.Type == BuildingType.Gate ? 4f : 0f);
                if (d < bestD && CanReach(u, b)) { bestD = d; best = b; }
            }
            return best;
        }

        /// <summary>The best thing to attack nearby. Idle soldiers leave a quiet outpost alone, so that they don't spoil a surprise.</summary>
        Entity Acquire(Unit u, float range, bool idle = false)
        {
            Entity best = null;
            float bestScore = range;
            foreach (var o in Units)
            {
                if (o.Dead || !(Foe(u.Owner, o) || Menaces(o, u.Owner)) || HiddenFrom(u.Owner, o)) continue;
                if (idle && o.Sentry && o.SpotTime <= 0 && Mission != null && !Mission.Alarmed) continue;
                float d = Dist(u, o);
                if (d > range) continue;
                if (!o.IsMilitary) d += 2f; // soldiers first
                if (d < bestScore && CanReach(u, o)) { bestScore = d; best = o; }
            }
            if (best != null) return best;
            foreach (var b in Buildings)
            {
                if (b.Dead || !Foe(u.Owner, b) || HiddenFrom(u.Owner, b) || b.Type == BuildingType.Wall || (idle && b.Type == BuildingType.SignalFire)) continue;
                float d = EdgeDist(u.X, u.Z, b);
                if (b.Def.Damage <= 0) d += 1.5f;
                if (d < bestScore && CanReach(u, b)) { bestScore = d; best = b; }
            }
            return best;
        }

        internal void Emit(EventKind kind, Entity e, bool ranged = false, UnitType by = 0)
        {
            if (Events.Count < 500)
                Events.Add(new SimEvent { Kind = kind, Owner = e.Owner, EntityId = e.Id, X = e.X, Z = e.Z, Type = e is Unit ? ((Unit)e).Type : 0, Ranged = ranged, By = by });
        }
    }
}
