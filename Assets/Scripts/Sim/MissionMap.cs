using System;

namespace Lakpura.Sim
{
    /// <summary>Draws a mission's map recipe. The same seed always gives the same map.</summary>
    public static class MissionMap
    {
        public static void Build(Simulation sim, MissionDef def)
        {
            var rng = new Random(def.seed);
            var keep = new bool[sim.Map.Tiles.Length]; // where nothing may grow
            foreach (var f in def.map)
            {
                var feature = f;
                switch (f.shape)
                {
                    case "Rect":
                        for (int y = f.y; y < f.y + f.h; y++) for (int x = f.x; x < f.x + f.w; x++) Paint(sim, feature, x, y, keep);
                        break;
                    case "Line":
                        int steps = Math.Max(1, 2 * Math.Max(Math.Abs(f.x2 - f.x), Math.Abs(f.y2 - f.y)));
                        for (int i = 0; i <= steps; i++)
                        {
                            int lx = f.x + (int)Math.Round((f.x2 - f.x) * i / (double)steps) - f.w / 2, ly = f.y + (int)Math.Round((f.y2 - f.y) * i / (double)steps) - f.w / 2;
                            for (int y = ly; y < ly + f.w; y++) for (int x = lx; x < lx + f.w; x++) Paint(sim, feature, x, y, keep);
                        }
                        break;
                    case "Coast":
                        for (int y = 0; y < sim.Map.Size; y++)
                        {
                            int edge = f.x + (int)Math.Round(Math.Sin(y * 0.33) * 1.2 + Math.Sin(y * 0.11 + 1) * 1.5);
                            for (int x = 0; x < edge + f.w; x++)
                                if (x < edge && sim.Map.Occupant[sim.Map.Index(x, y)] == 0) sim.Map.SetWater(x, y); // never under the ship
                                else if (sim.Map.InBounds(x, y)) sim.Map.Tiles[sim.Map.Index(x, y)] = Ground.Sand;
                        }
                        break;
                    case "Blob": MapGenerator.Blob(rng, f.x, f.y, f.count, (x, y) => Paint(sim, feature, x, y, keep)); break;
                    default: throw new ArgumentException("Unknown map shape: " + f.shape);
                }
            }
        }

        static void Paint(Simulation sim, MapFeature f, int x, int y, bool[] keep)
        {
            var map = sim.Map;
            if (!map.InBounds(x, y)) return;
            bool kept = keep[map.Index(x, y)];
            if (f.kind == "Path" || f.kind == "Clear") keep[map.Index(x, y)] = true;
            if (map.Occupant[map.Index(x, y)] != 0) return;
            switch (f.kind)
            {
                case "Clear": break;
                case "Water": if (!kept) map.SetWater(x, y); break; // paths become fords
                case "Sand":
                case "Dry":
                case "Path":
                    if (map.Tiles[map.Index(x, y)] != Ground.Water) map.Tiles[map.Index(x, y)] = f.kind == "Sand" ? Ground.Sand : Ground.Dry;
                    break;
                default: if (map.Buildable(x, y) && !kept) sim.SpawnNode(Names.Parse<ResKind>(f.kind), x, y, f.amount); break;
            }
        }
    }

    public static class Names
    {
        /// <summary>Reads an enum name from a mission file, with an error that says what was wrong.</summary>
        public static T Parse<T>(string name) where T : struct
        {
            T v;
            if (!string.IsNullOrEmpty(name) && !char.IsDigit(name[0]) && Enum.TryParse(name, out v)) return v;
            throw new ArgumentException("'" + name + "' is not a " + typeof(T).Name);
        }
    }
}
