using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    /// <summary>The ground mesh and the team colours. Everything else comes from the pack, through Catalog.</summary>
    public static class Models
    {
        /// <summary>Player, enemy, neutral people.</summary>
        public static readonly Color[] Team = { Rgb(44, 104, 190), Rgb(196, 52, 40), Rgb(206, 160, 70) };
        static readonly Color Water = Rgb(62, 140, 176);

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        public static Mesh Terrain(GameMap map, int seed)
        {
            var m = new MeshBuilder();
            int n = map.Size;
            Color grass = Rgb(126, 164, 78), dry = Rgb(184, 166, 108), sand = Rgb(212, 192, 140);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float noise = Mathf.PerlinNoise(x * 0.17f + seed % 97, y * 0.17f + 9.3f) - 0.5f;
                    float grain = (((x * 73856093) ^ (y * 19349663)) & 15) / 15f - 0.5f;
                    Color c;
                    var g = map.Tiles[map.Index(x, y)];
                    if (g == Ground.Water) c = Water * (1f + noise * 0.25f);
                    else
                    {
                        c = g == Ground.Dry ? dry : g == Ground.Sand ? sand : grass;
                        if (NearWater(map, x, y)) c = Color.Lerp(c, sand, 0.7f);
                        c *= 1f + noise * 0.3f + grain * 0.05f;
                    }
                    m.Flat(x + 0.5f, g == Ground.Water ? -0.06f : 0f, y + 0.5f, 1f, 1f, c);
                }
            // Dark border so the edge of the world reads clearly
            Color rim = Rgb(70, 96, 54);
            m.Flat(n * 0.5f, -0.05f, -20, n + 80, 40, rim).Flat(n * 0.5f, -0.05f, n + 20, n + 80, 40, rim);
            m.Flat(-20, -0.05f, n * 0.5f, 40, n, rim).Flat(n + 20, -0.05f, n * 0.5f, 40, n, rim);
            return m.Build("terrain");
        }

        static bool NearWater(GameMap map, int x, int y)
        {
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                    if (map.InBounds(x + i, y + j) && map.Tiles[map.Index(x + i, y + j)] == Ground.Water) return true;
            return false;
        }
    }
}
