using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>Random map, mirrored through its centre so both sides start equal.</summary>
    public static class MapGenerator
    {
        public const int MapSize = 64;
        const int BaseTile = 14; // palace corner; the enemy gets the mirrored spot

        public static void Generate(Simulation sim, int seed, Difficulty difficulty = Difficulty.Normal)
        {
            var map = sim.Map;
            var rng = new Random(seed);
            int n = map.Size;

            // Bare earth patches, decoration only
            for (int k = 0; k < 14; k++)
                Blob(rng, rng.Next(n), rng.Next(n), rng.Next(8, 30), (x, y) => { if (map.InBounds(x, y)) map.Tiles[map.Index(x, y)] = Ground.Dry; });

            // Lakes
            for (int k = 0; k < 3; k++)
            {
                int lx = rng.Next(6, n - 6), ly = rng.Next(6, n - 6);
                if (!Open(lx, ly, n, 15)) continue;
                Blob(rng, lx, ly, rng.Next(18, 40), (x, y) =>
                {
                    if (!map.InBounds(x, y) || !Open(x, y, n, 13)) return;
                    map.SetWater(x, y);
                    map.SetWater(n - 1 - x, n - 1 - y);
                });
            }

            int c = BaseTile + 1;
            // Starting resources around the palace
            Patch(sim, rng, c + 1, c - 7, 6, ResKind.Food, 150);
            Patch(sim, rng, c - 7, c + 2, 5, ResKind.Gold, 400);
            Patch(sim, rng, c + 8, c + 4, 26, ResKind.Wood, 100);
            Patch(sim, rng, c - 2, c + 10, 26, ResKind.Wood, 100);
            // Contested resources
            Patch(sim, rng, n / 2 - 2, n / 2 + 1, 5, ResKind.Gold, 500);
            Patch(sim, rng, c + 20, c + 2, 5, ResKind.Food, 150);
            Patch(sim, rng, c + 3, c + 21, 5, ResKind.Gold, 400);
            for (int k = 0; k < 11; k++)
            {
                int fx = rng.Next(3, n - 3), fy = rng.Next(3, n - 3);
                if (Open(fx, fy, n, 12)) Patch(sim, rng, fx, fy, rng.Next(10, 30), ResKind.Wood, 100);
            }

            // Deer close to each base, more further out, and boar that are worth a little trouble
            Herd(sim, rng, c + 8, c - 3, 4, UnitType.Deer);
            Herd(sim, rng, c + 21, c - 4, 4, UnitType.Deer);
            Herd(sim, rng, c + 12, c + 11, 2, UnitType.Boar);
            // Dangerous ones keep away from both bases, and from each other
            Lair(sim, rng, UnitType.Leopard, difficulty == Difficulty.Hard ? 2 : 1, 15f);
            Lair(sim, rng, UnitType.Crocodile, difficulty == Difficulty.Hard ? 2 : 1, 12f);
            Lair(sim, rng, UnitType.WildElephant, difficulty == Difficulty.Easy ? 0 : 1, 16f);
        }

        public static void PlaceStart(Simulation sim)
        {
            int n = sim.Map.Size;
            for (int p = 0; p < 2; p++)
            {
                int corner = p == 0 ? BaseTile : n - 3 - BaseTile;
                sim.SpawnBuilding(p, BuildingType.Palace, corner, corner, true);
                float dir = p == 0 ? 1f : -1f;
                float centre = corner + 1.5f;
                for (int i = 0; i < 4; i++)
                    sim.SpawnUnit(p, UnitType.Villager, centre + dir * (i - 1.5f), centre + dir * 2.6f);
            }
        }

        static bool Open(int x, int y, int n, int radius)
        {
            int a = BaseTile + 1, b = n - 2 - BaseTile;
            return Math.Max(Math.Abs(x - a), Math.Abs(y - a)) > radius && Math.Max(Math.Abs(x - b), Math.Abs(y - b)) > radius;
        }

        /// <summary>Puts pairs of a dangerous animal where it would live. A map without such a place goes without.</summary>
        static void Lair(Simulation sim, Random rng, UnitType type, int count, float away)
        {
            var map = sim.Map;
            int n = map.Size;
            for (int i = 0; i < count; i++)
            {
                var spots = new List<(int, int)>();
                for (int y = 2; y < n - 2; y++) for (int x = 2; x < n - 2; x++) if (Suits(sim, type, x, y, away)) spots.Add((x, y));
                if (spots.Count == 0) return;
                var (sx, sy) = spots[rng.Next(spots.Count)];
                sim.SpawnUnit(Simulation.Wild, type, sx + 0.5f, sy + 0.5f);
                sim.SpawnUnit(Simulation.Wild, type, n - sx - 0.5f, n - sy - 0.5f);
            }
        }

        static bool Suits(Simulation sim, UnitType type, int x, int y, float away)
        {
            var map = sim.Map;
            int n = map.Size, water = 0, trees = 0, open = 0;
            if (!map.Walkable(x, y) || !map.Walkable(n - 1 - x, n - 1 - y)) return false;
            if (Simulation.Dist(x, y, n - 1 - x, n - 1 - y) < 9f) return false;
            foreach (var b in sim.Buildings) if (Simulation.Dist(x + 0.5f, y + 0.5f, b.X, b.Z) < away) return false;
            foreach (var u in sim.Units) if (u.Def.Temper > 0 && Simulation.Dist(x + 0.5f, y + 0.5f, u.X, u.Z) < 9f) return false;
            for (int j = y - 2; j <= y + 2; j++)
                for (int i = x - 2; i <= x + 2; i++)
                {
                    if (!map.InBounds(i, j)) continue;
                    if (map.Walkable(i, j)) open++;
                    else if (map.Tiles[map.Index(i, j)] == Ground.Water) { if (Math.Abs(i - x) + Math.Abs(j - y) <= 2) water++; }
                    else if (map.Inside(i, j)) trees++;
                }
            return type == UnitType.Crocodile ? water >= 3 && open >= 8 : type == UnitType.Leopard ? trees >= 6 && open >= 9 : open >= 23;
        }

        static void Herd(Simulation sim, Random rng, int x, int y, int count, UnitType type)
        {
            int n = sim.Map.Size, tx, ty;
            for (int i = 0; i < count; i++)
            {
                if (!sim.Map.NearestWalkable(x + rng.Next(-1, 3), y + rng.Next(-1, 3), out tx, out ty)) return;
                for (int side = 0; side < 2; side++)
                {
                    var u = sim.SpawnUnit(Simulation.Wild, type, side == 0 ? tx + 0.5f : n - tx - 0.5f, side == 0 ? ty + 0.5f : n - ty - 0.5f);
                    double a = rng.NextDouble() * Math.PI * 2;
                    u.FaceX = (float)Math.Cos(a); u.FaceZ = (float)Math.Sin(a);
                }
            }
        }

        static void Patch(Simulation sim, Random rng, int x, int y, int count, ResKind kind, float amount)
        {
            int n = sim.Map.Size;
            Blob(rng, x, y, count, (tx, ty) =>
            {
                int mx = n - 1 - tx, my = n - 1 - ty;
                if (!sim.Map.Buildable(tx, ty) || !sim.Map.Buildable(mx, my)) return;
                sim.SpawnNode(kind, tx, ty, amount);
                if (mx != tx || my != ty) sim.SpawnNode(kind, mx, my, amount);
            });
        }

        internal static void Blob(Random rng, int x, int y, int count, Action<int, int> visit)
        {
            var edge = new List<(int, int)> { (x, y) };
            var used = new HashSet<(int, int)> { (x, y) };
            while (count-- > 0 && edge.Count > 0)
            {
                // Favour older tiles so that blobs stay round rather than stringy
                int i = Math.Min(rng.Next(edge.Count), rng.Next(edge.Count));
                var (cx, cy) = edge[i];
                edge.RemoveAt(i);
                visit(cx, cy);
                Add(cx + 1, cy); Add(cx - 1, cy); Add(cx, cy + 1); Add(cx, cy - 1);
            }
            void Add(int ax, int ay) { if (used.Add((ax, ay))) edge.Add((ax, ay)); }
        }
    }
}
