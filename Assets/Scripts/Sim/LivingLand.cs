using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>The old villager who comes running when somebody has killed a mother.</summary>
    public class Scolding
    {
        public enum Part { Runs, Talks, Leaves }
        public int Elder, Hunter;
        public Part Now;
        public float Left;  // seconds of this part
        public int Line;    // which of the funny lines, from 0
    }

    // Four Kingdoms is a long game, so its land lives: trees are planted and spread, berries come back, animals have young.
    // A beautiful city makes its people work faster, and the other kings like its ruler more.
    public partial class Simulation
    {
        int forest;          // trees on the map at the beginning. It spreads until there are as many again
        float scoldAfter;    // the old villager rests until then
        float beautySeen;    // the best the player's city has been told about
        readonly float[] beauty = new float[Owners];
        /// <summary>How often a hunter who kills a mother is scolded, from 0 to 1.</summary>
        public float ScoldChance = Defs.ScoldChance;
        public Scolding Scold { get; private set; }

        /// <summary>From 0 to 100.</summary>
        public float Beauty(int owner) { return owner >= 0 && owner < Owners ? beauty[owner] : 0; }
        float BeautyBonus(int owner) { return 1f + Defs.BeautyWork * Beauty(owner) / 100f; }

        /// <summary>A tree or bush that is big enough to be worth anything.</summary>
        public static bool Ripe(ResourceNode n) { return !n.Growing || n.Amount >= n.MaxAmount * Defs.RipeAt; }

        /// <summary>Places where one villager works and that never run out.</summary>
        public static bool IsField(Building b) { return b.Type == BuildingType.Farm || b.Type == BuildingType.GemPit; }
        static ResKind FieldKind(Building b) { return b.Type == BuildingType.GemPit ? ResKind.Gold : ResKind.Food; }

        /// <summary>Nothing is left. In Four Kingdoms a bush fills again.</summary>
        void UsedUp(ResourceNode n)
        {
            if (Realm && n.Kind == ResKind.Food && n.Carcass == 0) { n.Amount = 0; n.Growing = true; }
            else n.Dead = true;
        }

        /// <summary>Called once at the start, and for games saved before the land was alive.</summary>
        void WakeLand()
        {
            forest = Nodes.FindAll(n => n.Kind == ResKind.Wood).Count;
            int i = 0;
            foreach (var u in Units.FindAll(a => !a.Dead && Breeds(a)))
            {
                u.Mother = i++ % 2 == 1;
                u.MateTimer = Defs.YoungEvery * (0.3f + i % 7 * 0.15f);
                if (u.Mother && i % 3 == 0) Birth(u);
            }
        }

        static bool Breeds(Unit u) { return u.Type == UnitType.Deer || u.Type == UnitType.Boar; }

        bool Every(float seconds, float dt) { return (int)(Time / seconds) != (int)((Time - dt) / seconds); }

        void StepLand(float dt)
        {
            if (!Realm) return;
            StepScold(dt);
            if (Every(1f, dt))
                foreach (var n in Nodes)
                {
                    if (!n.Growing || n.Dead) continue;
                    n.Amount += n.MaxAmount / (n.Kind == ResKind.Wood ? Defs.TreeGrows : Defs.BerriesGrow);
                    if (n.Amount >= n.MaxAmount) { n.Amount = n.MaxAmount; n.Growing = false; }
                }
            if (Every(0.5f, dt)) StepYoung(0.5f);
            if (Every(Defs.ForestSpreads, dt)) Spread();
            if (Every(5f, dt)) foreach (int r in Rulers) Admire(r);
        }

        // ---------------------------------------------------------------- Trees

        /// <summary>A seed falls near some tree. The more trees are left, the more often it takes root.</summary>
        void Spread()
        {
            int trees = 0;
            foreach (var n in Nodes) if (n.Kind == ResKind.Wood && !n.Dead) trees++;
            if (trees == 0 || trees >= forest || dice.NextDouble() > trees / (double)forest + 0.2) return;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var tree = Nodes[dice.Next(Nodes.Count)];
                if (tree.Dead || tree.Kind != ResKind.Wood || tree.Growing) continue;
                int x = tree.TileX + dice.Next(-2, 3), y = tree.TileY + dice.Next(-2, 3);
                if (!RoomForTree(x, y) || Buildings.Exists(b => !b.Dead && b.Type != BuildingType.Rock && EdgeDist(x + 0.5f, y + 0.5f, b) < 4f)) continue;
                Plant(x, y);
                return;
            }
        }

        /// <summary>Open earth where a tree would not close a path.</summary>
        bool RoomForTree(int x, int y)
        {
            if (!Map.Buildable(x, y) || !Map.Walkable(x, y) || !Earth(x, y)) return false;
            // Going once around the tile, free ground may begin only once: then both sides stay joined without it
            int starts = 0;
            for (int i = 0; i < 8; i++) if (Around(x, y, i) && !Around(x, y, (i + 7) % 8)) starts++;
            if (starts > 1) return false;
            foreach (var u in Units) if (!u.Dead && (int)u.X == x && (int)u.Z == y) return false;
            return true;
        }

        static readonly int[] RoundX = { 1, 1, 0, -1, -1, -1, 0, 1 }, RoundY = { 0, 1, 1, 1, 0, -1, -1, -1 };
        bool Around(int x, int y, int i) { return Map.Walkable(x + RoundX[i], y + RoundY[i]); }

        bool Earth(int x, int y) { var g = Map.Tiles[Map.Index(x, y)]; return g == Ground.Grass || g == Ground.Dry; }

        ResourceNode Plant(int x, int y)
        {
            var n = SpawnNode(ResKind.Wood, x, y, Defs.TreeWood);
            n.Amount = 1f;
            n.Growing = true;
            return n;
        }

        /// <summary>Trees, roads and grass are marked out like a wall. When the work is done they are no longer buildings.</summary>
        bool Becomes(Building b)
        {
            if (b.Type != BuildingType.Sapling && b.Type != BuildingType.Road && b.Type != BuildingType.Lawn) return false;
            Map.Free(b.TileX, b.TileY, b.Width, b.Depth);
            byId.Remove(b.Id);
            Buildings.Remove(b);
            if (b.Type == BuildingType.Sapling) Plant(b.TileX, b.TileY);
            else Map.SetGround(b.TileX, b.TileY, b.Type == BuildingType.Road ? Ground.Road : Ground.Grass);
            return true;
        }

        /// <summary>Whether the ground itself suits it.</summary>
        bool Suits(BuildingType type, int x, int y)
        {
            var g = Map.Tiles[Map.Index(x, y)];
            return type == BuildingType.Sapling ? Earth(x, y) : type == BuildingType.Road ? g != Ground.Road : type != BuildingType.Lawn || g != Ground.Grass;
        }

        // ---------------------------------------------------------------- Mothers and their young

        void Birth(Unit mother)
        {
            var young = SpawnUnit(Wild, mother.Type, mother.X + 0.4f, mother.Z + 0.3f);
            young.YoungTime = Defs.YoungFor;
            young.MotherId = mother.Id;
            mother.MateTimer = Defs.YoungEvery;
        }

        void StepYoung(float dt)
        {
            int deer = 0, boar = 0;
            foreach (var u in Units) if (!u.Dead && Breeds(u)) { if (u.Type == UnitType.Deer) deer++; else boar++; }
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u.Dead || !Breeds(u)) continue;
                if (u.YoungTime > 0)
                {
                    u.YoungTime -= dt;
                    if (u.YoungTime <= 0) { u.YoungTime = 0; u.MotherId = 0; u.Mother = u.Id % 2 == 0; u.MateTimer = Defs.YoungEvery; continue; }
                    var mother = Get(u.MotherId) as Unit;
                    if (mother == null) { mother = NewMother(u); if (mother == null) continue; u.MotherId = mother.Id; }
                    u.PostX = mother.X; u.PostZ = mother.Z;
                    if (Dist(u, mother) > 2f && u.Order == Order.Idle) { GoHome(u); }
                    continue;
                }
                if (!u.Mother || (u.MateTimer -= dt) > 0) continue;
                u.MateTimer = 10f; // looks again soon
                if ((u.Type == UnitType.Deer ? deer >= Defs.MostDeer : boar >= Defs.MostBoar) || Units.Exists(y => !y.Dead && y.MotherId == u.Id)) continue;
                if (!Units.Exists(o => !o.Dead && o.Type == u.Type && !o.Mother && o.YoungTime <= 0 && Dist(o, u) < 15f)) continue;
                int trees = 0;
                foreach (var n in Nodes) if (n.Kind == ResKind.Wood && !n.Dead && Dist(n, u) < 12f) trees++;
                if (trees < Defs.TreesForYoung) continue;
                Birth(u);
                if (u.Type == UnitType.Deer) deer++; else boar++;
            }
        }

        /// <summary>A young one without its mother goes to the nearest of its kind.</summary>
        Unit NewMother(Unit young)
        {
            Unit best = null;
            float near = 60f;
            foreach (var o in Units)
            {
                if (o.Dead || o == young || o.Type != young.Type || o.YoungTime > 0) continue;
                float d = Dist(o, young);
                if (d < near) { near = d; best = o; }
            }
            return best;
        }

        // ---------------------------------------------------------------- The old villager. Nobody is hurt, and nothing is lost

        void MotherDied(Unit mother, Unit hunter)
        {
            if (!Realm || !mother.Mother || Scold != null || Time < scoldAfter || hunter == null || hunter.Dead || hunter.Owner != 0 || dice.NextDouble() >= ScoldChance) return;
            foreach (var u in Units) if (!u.Dead && u.IsMilitary && Hostile(0, u.Owner) && Dist(u, hunter) < 14f) return; // not in the middle of a fight
            int here = Map.Region(0, (int)hunter.X, (int)hunter.Z);
            double turn = dice.NextDouble() * 6.3;
            for (int i = 0; i < 24; i++)
            {
                double a = turn + i * Math.PI / 6, r = i < 12 ? 10 : 7;
                float x = hunter.X + (float)(Math.Cos(a) * r), z = hunter.Z + (float)(Math.Sin(a) * r);
                if (!Map.WalkableAt(x, z) || Map.Region(0, (int)x, (int)z) != here) continue;
                var elder = SpawnUnit(Neutral, UnitType.Elder, x, z);
                Scold = new Scolding { Elder = elder.Id, Hunter = hunter.Id, Left = 20f, Line = dice.Next(Defs.ScoldLines) };
                scoldAfter = Time + Defs.ScoldRest;
                return;
            }
        }

        void StepScold(float dt)
        {
            if (Scold == null) return;
            var elder = Get(Scold.Elder) as Unit;
            var hunter = Get(Scold.Hunter) as Unit;
            if (elder == null) { Scold = null; return; }
            Scold.Left -= dt;
            switch (Scold.Now)
            {
                case Scolding.Part.Runs:
                    if (hunter == null || Scold.Left <= 0) { Leave(elder); return; }
                    if (Dist(elder, hunter) > 1.25f)
                    {
                        if (elder.Order != Order.Move || Dist(elder.DestX, elder.DestZ, hunter.X, hunter.Z) > 1f) Walk(elder, hunter.X, hunter.Z);
                        if (Dist(elder, hunter) < 4f) hunter.ScoldTime = Math.Max(hunter.ScoldTime, 0.3f); // has seen them coming
                        return;
                    }
                    Scold.Now = Scolding.Part.Talks;
                    Scold.Left = Defs.ScoldTime;
                    hunter.ScoldTime = Defs.ScoldTime;
                    Stop(elder);
                    Emit(EventKind.Scolded, hunter);
                    return;
                case Scolding.Part.Talks:
                    if (hunter == null || Scold.Left <= 0) { Leave(elder); return; }
                    Face(elder, hunter); Face(hunter, elder);
                    elder.Working = true; // shakes the stick
                    return;
                default:
                    if (Scold.Left <= 0 || elder.Order == Order.Idle) { Vanish(elder); Scold = null; }
                    return;
            }
        }

        void Leave(Unit elder)
        {
            Scold.Now = Scolding.Part.Leaves;
            Scold.Left = 9f;
            var hunter = Get(Scold.Hunter);
            float fx = hunter == null ? elder.X + 1f : hunter.X, fz = hunter == null ? elder.Z : hunter.Z, best = -1f, bx = elder.X, bz = elder.Z;
            for (int i = 0; i < 12; i++)
            {
                float x = elder.X + (float)Math.Cos(i * Math.PI / 6) * 10f, z = elder.Z + (float)Math.Sin(i * Math.PI / 6) * 10f;
                if (Map.WalkableAt(x, z) && Dist(x, z, fx, fz) > best) { best = Dist(x, z, fx, fz); bx = x; bz = z; }
            }
            Walk(elder, bx, bz);
        }

        // ---------------------------------------------------------------- Beauty

        void Admire(int owner)
        {
            float sum = 0;
            Building palace = null;
            var seen = new int[Defs.Buildings.Length];
            foreach (var b in Buildings)
            {
                if (b.Dead || !b.Done || b.Owner != owner) continue;
                if (b.Type == BuildingType.Palace) palace = palace ?? b;
                if (b.Def.Beauty > 0) sum += b.Def.Beauty * (seen[(int)b.Type]++ < Defs.SameBeauty ? 1f : 0.2f); // ten of the same are not ten times as beautiful
            }
            if (palace == null) { beauty[owner] = 0; return; }
            int trees = 0, roads = 0;
            foreach (var n in Nodes) if (!n.Dead && n.Kind == ResKind.Wood && Dist(n, palace) < Defs.CityRange) trees++;
            int r = (int)Defs.CityRange, cx = (int)palace.X, cy = (int)palace.Z;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (Map.InBounds(x, y) && Map.Tiles[Map.Index(x, y)] == Ground.Road) roads++;
            sum += Math.Min(15f, trees * 0.3f) + Math.Min(20f, roads * 0.4f);
            beauty[owner] = Math.Min(100f, sum);
            if (owner != 0 || beauty[0] < beautySeen + 25f) return;
            beautySeen = (float)Math.Floor(beauty[0] / 25f) * 25f;
            EmitFor(0, EventKind.Beautiful);
        }
    }
}
