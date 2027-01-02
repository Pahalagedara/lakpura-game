using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    /// <summary>The ground and the team colours. Everything else comes from the pack, through Catalog.</summary>
    public static class Models
    {
        /// <summary>By owner: player, enemy, neutral people, animals, and two more kingdoms.</summary>
        public static readonly Color[] Team = { Rgb(44, 104, 190), Rgb(196, 52, 40), Rgb(206, 160, 70), Rgb(206, 150, 92), Rgb(38, 150, 70), Rgb(250, 206, 40) };

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        const int Fine = 4; // ground texels per tile

        /// <summary>A flat sheet under the whole map and the clouds around it.</summary>
        public static Mesh Terrain(int n)
        {
            var m = new Mesh { name = "terrain" };
            m.vertices = new[] { new Vector3(-60, 0, -60), new Vector3(-60, 0, n + 60), new Vector3(n + 60, 0, n + 60), new Vector3(n + 60, 0, -60) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// What the ground shader draws from: how much water (red), sand (green) and dry earth (blue) is around each
        /// point, blended smoothly between tiles, and some noise (alpha).
        /// </summary>
        public static Texture2D GroundMap(GameMap map, int seed)
        {
            int n = map.Size, size = n * Fine;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { name = "Ground map", wrapMode = TextureWrapMode.Clamp };
            Repaint(t, map, seed, 0, 0, n, n);
            t.Apply(false);
            return t;
        }

        /// <summary>Draws some tiles of the ground map again. Call Apply afterwards.</summary>
        public static void Repaint(Texture2D t, GameMap map, int seed, int tileX, int tileY, int wide, int deep)
        {
            int n = map.Size, size = wide * Fine;
            var px = new Color32[size * deep * Fine];
            var wx = new float[3]; var wy = new float[3];
            for (int j = 0; j < deep * Fine; j++)
            {
                float y = tileY + (j + 0.5f) / Fine;
                Weights(y, wy);
                for (int i = 0; i < size; i++)
                {
                    float x = tileX + (i + 0.5f) / Fine, water = 0, sand = 0, dry = 0;
                    Weights(x, wx);
                    for (int b = 0; b < 3; b++)
                        for (int a = 0; a < 3; a++)
                        {
                            var g = map.Tiles[map.Index(Mathf.Clamp((int)x + a - 1, 0, n - 1), Mathf.Clamp((int)y + b - 1, 0, n - 1))];
                            float w = wx[a] * wy[b];
                            if (g == Ground.Water) water += w; else if (g == Ground.Sand) sand += w; else if (g == Ground.Dry) dry += w;
                        }
                    float noise = Mathf.PerlinNoise(x * 0.17f + seed % 97, y * 0.17f + 9.3f) * 0.7f + Mathf.PerlinNoise(x * 0.9f + 31f, y * 0.9f + seed % 89) * 0.3f;
                    px[j * size + i] = new Color32((byte)(water * 255), (byte)(sand * 255), (byte)(dry * 255), (byte)(Mathf.Clamp01(noise) * 255));
                }
            }
            t.SetPixels32(tileX * Fine, tileY * Fine, size, deep * Fine, px);
        }

        /// <summary>How much the tile before, at and after a position count (quadratic spline).</summary>
        static void Weights(float p, float[] w)
        {
            float f = p - Mathf.Floor(p) - 0.5f;
            w[0] = 0.5f * (0.5f - f) * (0.5f - f);
            w[1] = 0.75f - f * f;
            w[2] = 0.5f * (0.5f + f) * (0.5f + f);
        }
    }
}
