using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>
    /// The big map of Four Kingdoms. Every kingdom gets the same land around its palace; everything further out is random,
    /// with a river from one side of the island to the other that can be crossed at a few fords.
    /// </summary>
    public static class RealmGenerator
    {
        public const int MapSize = 128;
        const int Reach = 30, Home = 19; // from the middle of the map to a palace along x and z; free land around a palace

        /// <summary>The middle tile of a kingdom's palace.</summary>
        public static Tile Seat(KingdomDef k) { return new Tile(MapSize / 2 + k.DirX * Reach, MapSize / 2 + k.DirY * Reach); }

        public static void Generate(Simulation sim, int seed, Difficulty difficulty, List<KingdomDef> kingdoms)
        {
            var map = sim.Map;
            var rng = new Random(seed);
            int n = map.Size;
            for (int k = 0; k < 50; k++) MapGenerator.Blob(rng, rng.Next(n), rng.Next(n), rng.Next(10, 45), (x, y) => { if (map.InBounds(x, y)) map.Tiles[map.Index(x, y)] = Ground.Dry; });

            var fords = River(map, rng);
            for (int k = 0; k < 9; k++)
            {
                int lx = rng.Next(8, n - 8), ly = rng.Next(8, n - 8);
                MapGenerator.Blob(rng, lx, ly, rng.Next(25, 65), (x, y) => { if (map.InBounds(x, y) && Wild(x, y, Home) && !Near(fords, x, y, 7)) map.SetWater(x, y); });
            }

            for (int i = 0; i < kingdoms.Count; i++) Settle(sim, kingdoms[i], Simulation.Rulers[i], seed);

            // Hills, many of them around Maya
            for (int k = 0; k < 20; k++)
            {
                int hx = rng.Next(6, n - 6), hy = rng.Next(6, n - 6);
                if (k < 7) { double a = rng.NextDouble() * Math.PI * 2; var s = Seat(Defs.Kingdoms[2]); hx = s.X + (int)(Math.Cos(a) * 25); hy = s.Y + (int)(Math.Sin(a) * 25); }
                for (int i = rng.Next(3, 7); i > 0; i--)
                {
                    int x = hx + rng.Next(-4, 5), y = hy + rng.Next(-4, 5);
                    if (Wild(x, y, Home) && !Near(fords, x, y, 6) && sim.CanPlace(BuildingType.Rock, x, y)) sim.SpawnBuilding(Simulation.Neutral, BuildingType.Rock, x, y, true);
                }
            }

            for (int k = 0; k < 13; k++) Scatter(sim, rng, fords, 5, ResKind.Gold, 500);
            for (int k = 0; k < 16; k++) Scatter(sim, rng, fords, 6, ResKind.Food, 150);
            for (int k = 0; k < 42; k++) Scatter(sim, rng, fords, rng.Next(14, 36), ResKind.Wood, 100);

            for (int k = 0; k < 13; k++) Herd(sim, rng, UnitType.Deer, 4, 15, 0);
            for (int k = 0; k < 8; k++) Herd(sim, rng, UnitType.Boar, 2, 17, 0);
            int danger = difficulty == Difficulty.Easy ? 2 : difficulty == Difficulty.Hard ? 6 : 4;
            for (int k = 0; k < danger; k++) { Herd(sim, rng, UnitType.Leopard, 1, 24, 0); Herd(sim, rng, UnitType.Crocodile, 1, 22, 3); }
            if (difficulty != Difficulty.Easy) for (int k = 0; k < danger - 1; k++) Herd(sim, rng, UnitType.WildElephant, 1, 25, 0);
        }

        /// <summary>Winds across the whole island, and returns its fords.</summary>
        static List<Tile> River(GameMap map, Random rng)
        {
            int n = map.Size;
            bool alongX = rng.Next(2) == 0;
            double a = rng.NextDouble() * 6, b = rng.NextDouble() * 6;
            var fords = new List<Tile>();
            var line = new int[n];
            for (int t = 0; t < n; t++) line[t] = (int)(n / 2 + 7 * Math.Sin(t * 0.07 + a) + 2.5 * Math.Sin(t * 0.19 + b));
            for (int k = 0; k < 5; k++) { int t = 20 + k * 22 + rng.Next(-4, 5); fords.Add(alongX ? new Tile(t, line[t]) : new Tile(line[t], t)); }
            for (int t = 0; t < n; t++)
                for (int w = -4; w <= 4; w++)
                {
                    int x = alongX ? t : line[t] + w, y = alongX ? line[t] + w : t;
                    bool ford = false;
                    foreach (var f in fords) ford |= Math.Abs((alongX ? f.X : f.Y) - t) <= 2;
                    if (Math.Abs(w) <= 2 && !ford) map.SetWater(x, y); else if (map.Tiles[map.Index(x, y)] != Ground.Water) map.Tiles[map.Index(x, y)] = Ground.Sand;
                }
            return fords;
        }

        /// <summary>A palace, its people and what they live on for the first age. The same for every kingdom, turned towards the middle.</summary>
        static void Settle(Simulation sim, KingdomDef k, int owner, int seed)
        {
            var rng = new Random(seed + 1);
            var s = Seat(k);
            sim.SpawnBuilding(owner, BuildingType.Palace, s.X - 1, s.Y - 1, true);
            for (int i = 0; i < 6; i++) sim.SpawnUnit(owner, UnitType.Villager, s.X + 0.5f + (i % 3 - 1), s.Y + 0.5f - k.DirY * (2.6f + i / 3));
            Patch(1, -7, 7, ResKind.Food, 150);
            Patch(-7, 2, 6, ResKind.Gold, 400);
            Patch(8, 4, 28, ResKind.Wood, 100);
            Patch(-2, 10, 28, ResKind.Wood, 100);
            Patch(-10, -8, 26, ResKind.Wood, 100);
            Patch(13, -5, 6, ResKind.Food, 150);
            Patch(6, 14, 6, ResKind.Gold, 400);
            for (int i = 0; i < 5; i++) sim.SpawnUnit(Simulation.Wild, UnitType.Deer, s.X + 0.5f - k.DirX * (9 + i % 3), s.Y + 0.5f + k.DirY * (3 + i / 3));

            void Patch(int u, int v, int count, ResKind kind, float amount)
            {
                MapGenerator.Blob(rng, u, v, count, (a, b) =>
                {
                    int x = s.X - k.DirX * a, y = s.Y - k.DirY * b;
                    if (sim.Map.Buildable(x, y)) sim.SpawnNode(kind, x, y, amount);
                });
            }
        }

        static void Scatter(Simulation sim, Random rng, List<Tile> fords, int count, ResKind kind, float amount)
        {
            int px = rng.Next(4, MapSize - 4), py = rng.Next(4, MapSize - 4);
            MapGenerator.Blob(rng, px, py, count, (x, y) =>
            {
                if (Wild(x, y, 16) && !Near(fords, x, y, 6) && sim.Map.Buildable(x, y) && sim.Map.Tiles[sim.Map.Index(x, y)] != Ground.Sand) sim.SpawnNode(kind, x, y, amount);
            });
        }

        /// <summary>Animals on open ground away from every palace, near water if they need it.</summary>
        static void Herd(Simulation sim, Random rng, UnitType type, int count, int away, int water)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                int x = rng.Next(4, MapSize - 4), y = rng.Next(4, MapSize - 4), open = 0, wet = 0;
                if (!sim.Map.Walkable(x, y) || !Wild(x, y, away)) continue;
                for (int j = y - 2; j <= y + 2; j++)
                    for (int i = x - 2; i <= x + 2; i++)
                        if (sim.Map.Walkable(i, j)) open++; else if (sim.Map.InBounds(i, j) && sim.Map.Tiles[sim.Map.Index(i, j)] == Ground.Water) wet++;
                if (wet < water || open < (water > 0 ? 8 : 18)) continue;
                if (Defs.Of(type).Temper > 0 && sim.Units.Exists(u => u.Def.Temper > 0 && Simulation.Dist(u.X, u.Z, x, y) < 12)) continue;
                for (int i = 0; i < count; i++) sim.SpawnUnit(Simulation.Wild, type, x + 0.5f + i % 2, y + 0.5f + i / 2);
                return;
            }
        }

        /// <summary>Not on the land of any kingdom, even one that nobody rules in this game.</summary>
        static bool Wild(int x, int y, int away)
        {
            foreach (var k in Defs.Kingdoms) { var s = Seat(k); if (Simulation.Dist(x, y, s.X, s.Y) < away) return false; }
            return true;
        }

        static bool Near(List<Tile> spots, int x, int y, int r) { foreach (var s in spots) if (Simulation.Dist(x, y, s.X, s.Y) < r) return true; return false; }
    }
}
