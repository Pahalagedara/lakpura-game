using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

namespace Lakpura.EditorTools
{
    /// <summary>Paints the story map, Resources/Island/map.png: the real coast made rounder, with the game's own models on it.</summary>
    public static class IslandPainter
    {
        const string Target = "Assets/Resources/Island/map.png";
        const int W = (int)(StoryMap.Width * K), H = (int)(StoryMap.Height * K);
        const float K = 1.5f;        // pixels per unit of the menu
        const float Cliff = 13f, Beach = 24f;

        static float[] d, high, hills; // distance to the coast (land is above 0), height for shadows, hill field
        static Color[] img;

        [MenuItem("Lakpura/Paint Story Map")]
        public static void Paint()
        {
            var def = IslandDef.Get;
            d = Coast(def);
            Hills();
            Ground();
            Waves();
            Props(def);
            var t = new Texture2D(W, H, TextureFormat.RGB24, false);
            t.SetPixels(img);
            File.WriteAllBytes(Target, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(Target);
            var im = (TextureImporter)AssetImporter.GetAtPath(Target);
            im.mipmapEnabled = false; im.npotScale = TextureImporterNPOTScale.None; im.wrapMode = TextureWrapMode.Clamp; im.maxTextureSize = 2048;
            im.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_5x5 });
            im.SaveAndReimport();
            d = high = hills = null; img = null;
        }

        static Vector2 Px(float lon, float lat) { return (StoryMap.OnMap(lon, lat) + new Vector2(StoryMap.Width, StoryMap.Height) * 0.5f) * K; }

        // ---------------------------------------------------------------- Noise

        static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        static float Fbm(float x, float y, float size) { x /= size; y /= size; return Noise(x, y) * 0.55f + Noise(x * 2.1f + 7, y * 2.1f + 3) * 0.28f + Noise(x * 4.3f + 1, y * 4.3f + 9) * 0.17f; }

        // ---------------------------------------------------------------- Shape

        static float[] Coast(IslandDef def)
        {
            var mask = new float[W * H];
            for (int c = 0; c < def.coasts.Length; c++)
            {
                var p = new List<Vector2>();
                var pts = def.coasts[c].points;
                for (int i = 0; i + 1 < pts.Length; i += 2) p.Add(Px(pts[i], pts[i + 1]));
                Parallel.For(0, H, y =>
                {
                    var cut = new List<float>();
                    for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                        if (p[i].y > y != p[j].y > y) cut.Add((p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x);
                    cut.Sort();
                    for (int k = 0; k + 1 < cut.Count; k += 2) for (int x = Mathf.Max(0, (int)cut[k]); x <= cut[k + 1] && x < W; x++) mask[y * W + x] = 1;
                });
                if (c == 0) continue;
                foreach (var q in p) // small islands are drawn larger than life
                    for (int y = -9; y <= 9; y++) for (int x = -9; x <= 9; x++)
                        if (x * x + y * y < 82) mask[((int)q.y + y) * W + (int)q.x + x] = 1;
            }
            for (int i = 0; i < 3; i++) mask = Blur(mask, 4);
            var inside = Distance(mask, false);
            var outside = Distance(mask, true);
            var r = new float[W * H];
            for (int i = 0; i < r.Length; i++) r[i] = inside[i] - outside[i];
            r = Blur(r, 2);
            Parallel.For(0, H, y => { for (int x = 0; x < W; x++) r[y * W + x] += (Fbm(x, y, 22) - 0.5f) * 9f; });
            return r;
        }

        static float[] Blur(float[] a, int r)
        {
            var b = new float[a.Length]; var c = new float[a.Length];
            Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { float s = 0; for (int k = -r; k <= r; k++) s += a[y * W + Mathf.Clamp(x + k, 0, W - 1)]; b[y * W + x] = s / (2 * r + 1); } });
            Parallel.For(0, W, x => { for (int y = 0; y < H; y++) { float s = 0; for (int k = -r; k <= r; k++) s += b[Mathf.Clamp(y + k, 0, H - 1) * W + x]; c[y * W + x] = s / (2 * r + 1); } });
            return c;
        }

        /// <summary>Distance to the nearest pixel on the other side.</summary>
        static float[] Distance(float[] mask, bool toLand)
        {
            var g = new float[W * H];
            Parallel.For(0, W, x =>
            {
                float n = 9999;
                for (int y = 0; y < H; y++) { n = mask[y * W + x] > 0.5f == toLand ? 0 : n + 1; g[y * W + x] = n; }
                n = 9999;
                for (int y = H - 1; y >= 0; y--) { n = mask[y * W + x] > 0.5f == toLand ? 0 : n + 1; g[y * W + x] = Mathf.Min(g[y * W + x], n); }
            });
            var r = new float[W * H];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float best = g[y * W + x] * g[y * W + x];
                    for (int k = 1; k * k < best && k < 220; k++)
                    {
                        if (x - k >= 0) { float v = g[y * W + x - k]; best = Mathf.Min(best, v * v + k * k); }
                        if (x + k < W) { float v = g[y * W + x + k]; best = Mathf.Min(best, v * v + k * k); }
                    }
                    r[y * W + x] = Mathf.Min(220f, Mathf.Sqrt(best));
                }
            });
            return r;
        }

        static readonly float[] Levels = { 0.34f, 0.60f, 0.86f };

        static void Hills()
        {
            // lon, lat, size, height: the central hills, Knuckles, Namunukula, and single rocks that are famous for it
            var bumps = new[] { new[] { 80.68f, 6.95f, 62, 1f }, new[] { 80.85f, 7.38f, 30, 0.75f }, new[] { 81.08f, 6.88f, 26, 0.6f }, new[] { 80.45f, 6.55f, 22, 0.45f },
                new[] { 80.65f, 8.115f, 17, 0.56f }, new[] { 80.76f, 7.957f, 12, 0.56f }, new[] { 81.45f, 7.28f, 18, 0.5f } };
            hills = new float[W * H];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float h = 0;
                    foreach (var b in bumps) { var p = Px(b[0], b[1]); float r2 = (x - p.x) * (x - p.x) + (y - p.y) * (y - p.y); h += b[3] * Mathf.Exp(-r2 / (2 * b[2] * b[2])); }
                    hills[y * W + x] = h * (0.82f + 0.36f * Fbm(x + 300, y, 30));
                }
            });
            hills = Blur(hills, 2);
        }

        /// <summary>Pixels above (or below, if negative) the edge of a hill step.</summary>
        static float Step(int x, int y, float level)
        {
            int i = y * W + x;
            if (x < 1 || y < 1 || x > W - 2 || y > H - 2) return -99;
            float gx = (hills[i + 1] - hills[i - 1]) * 0.5f, gy = (hills[i + W] - hills[i - W]) * 0.5f;
            return Mathf.Clamp((hills[i] - level) / Mathf.Max(0.004f, Mathf.Sqrt(gx * gx + gy * gy)), -99, 99);
        }

        // Sandy coasts: lon, lat, size. Everywhere else the coast is rock
        static readonly float[][] Sands = { new[] { 79.87f, 8.50f, 50 }, new[] { 79.82f, 7.25f, 62 }, new[] { 81.25f, 8.75f, 42 }, new[] { 81.85f, 6.95f, 48 }, new[] { 80.5f, 5.95f, 40 }, new[] { 80.3f, 9.8f, 34 }, new[] { 81.7f, 7.8f, 38 } };

        static bool Sandy(int x, int y) { return Sand(x, y) + (Fbm(x, y + 500, 26) - 0.5f) * 0.5f > 0.5f; }

        /// <summary>1 in the middle of a beach, 0.5 at its ends, 0 away from it.</summary>
        static float Sand(int x, int y)
        {
            float s = 0;
            foreach (var b in Sands) { var p = Px(b[0], b[1]); s = Mathf.Max(s, 1.5f - Vector2.Distance(p, new Vector2(x, y)) / b[2]); }
            return s;
        }

        static readonly Vector2[][] Rivers =
        {
            Line(80.66f, 7.28f, 80.85f, 7.24f, 81.0f, 7.45f, 80.99f, 7.75f, 81.1f, 8.05f, 81.2f, 8.3f, 81.27f, 8.47f), // Mahaweli
            Line(80.5f, 8.12f, 80.4f, 8.4f, 80.2f, 8.62f, 79.95f, 8.83f),                                          // Malwathu Oya
            Line(80.5f, 7.0f, 80.2f, 7.0f, 79.8f, 6.97f),                                                           // Kelani
            Line(80.9f, 6.72f, 80.95f, 6.45f, 80.98f, 6.1f),                                                        // Walawe
            Line(81.05f, 7.15f, 81.3f, 7.25f, 81.5f, 7.5f, 81.72f, 7.6f),                                           // Gal Oya
        };
        // Wewas: lon, lat, size. Anuradhapura, Kala Wewa, Minneriya, Padaviya, Senanayake
        static readonly float[][] Lakes = { new[] { 80.33f, 8.30f, 8 }, new[] { 80.53f, 8.0f, 9 }, new[] { 80.90f, 8.06f, 11 }, new[] { 80.77f, 8.82f, 9 }, new[] { 81.5f, 7.15f, 10 }, new[] { 80.98f, 6.33f, 8 } };

        static Vector2[] Line(params float[] p) { var l = new Vector2[p.Length / 2]; for (int i = 0; i < l.Length; i++) l[i] = new Vector2(p[2 * i], p[2 * i + 1]); return l; }

        /// <summary>Pixels from the edge of fresh water; below 0 is in it.</summary>
        static float Fresh(int x, int y)
        {
            float best = 99;
            float wx = x + (Fbm(x, y + 90, 26) - 0.5f) * 22, wy = y + (Fbm(x + 90, y, 26) - 0.5f) * 22;
            foreach (var r in Rivers)
                for (int i = 0; i + 1 < r.Length; i++)
                {
                    Vector2 a = Px(r[i].x, r[i].y), b = Px(r[i + 1].x, r[i + 1].y), p = new Vector2(wx, wy);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                    best = Mathf.Min(best, Vector2.Distance(p, a + (b - a) * t) - (1.6f + (i + t) * 0.45f));
                }
            foreach (var l in Lakes) best = Mathf.Min(best, Vector2.Distance(Px(l[0], l[1]), new Vector2((x + wx) * 0.5f, (y + wy) * 0.5f)) - l[2]);
            return best;
        }

        // ---------------------------------------------------------------- Paint

        static Color C(int rgb) { return new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f); }
        static float Smooth(float a, float b, float v) { return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v)); }

        static Color Rock(float across, int x, int y)
        {
            float layer = across * 3.4f + Fbm(x, y, 14) * 1.6f;
            layer -= Mathf.Floor(layer);
            var c = Color.Lerp(C(0x6b5645), C(0xb39c83), Mathf.Clamp01(across * 0.55f + Fbm(x + 40, y, 9) * 0.6f));
            c *= layer < 0.2f ? 0.66f : layer < 0.34f ? 1.14f : 1f;
            return c * Mathf.Lerp(0.55f, 1f, Mathf.Min(Smooth(0, 0.16f, across), Smooth(1, 0.9f, across)));
        }

        static Color Grass(int x, int y)
        {
            float n = Fbm(x, y, 60), m = Fbm(x + 700, y + 200, 17);
            var c = Color.Lerp(C(0x4f8f22), C(0x8bc53c), n * 0.75f + m * 0.35f);
            float dry = Smooth(0.45f, 0.75f, Fbm(x + 90, y + 400, 110) + (x + y * 0.8f - W * 0.25f - H * 0.4f) / 1600f);
            c = Color.Lerp(c, C(0xb9bf52), dry * 0.45f);
            float tuft = Hash(x / 2, y / 2);
            return c * (tuft > 0.965f ? 1.22f : tuft < 0.05f ? 0.84f : 1f);
        }

        static void Ground()
        {
            img = new Color[W * H];
            high = new float[W * H];
            var sandy = new bool[W * H];
            var fresh = new float[W * H];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (d[i] > -40 && d[i] < 40) sandy[i] = Sandy(x, y);
                    fresh[i] = d[i] > -2 ? Fresh(x, y) : 99;
                    if (d[i] <= 0) continue;
                    high[i] = sandy[i] ? Mathf.Min(3f, d[i] * 0.15f) : Mathf.Min(1, d[i] / Cliff) * 11f;
                    foreach (float l in Levels) high[i] += Mathf.Clamp01((Step(x, y, l) + Cliff) / Cliff) * 11f;
                }
            });
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    var sea = Sea(x, y, -d[i]);
                    Color land;
                    if (sandy[i] && d[i] < Beach + (Fbm(x, y, 12) - 0.5f) * 16f)
                    {
                        land = Color.Lerp(C(0xd99f63), C(0xf3d596), Mathf.Clamp01(d[i] / Beach + (Fbm(x, y, 16) - 0.4f)));
                        if (Hash(x / 2, y / 2) > 0.97f) land *= 0.88f;
                        land *= Mathf.Lerp(0.82f, 1f, Smooth(0, 4, d[i]));
                    }
                    else if (!sandy[i] && d[i] < Cliff) land = Rock(d[i] / Cliff, x, y);
                    else
                    {
                        land = Grass(x, y);
                        float rim = d[i] - Cliff;
                        foreach (float l in Levels)
                        {
                            float s = Step(x, y, l);
                            if (s < 0 && s > -Cliff) { land = Rock((s + Cliff) / Cliff, x, y); rim = 99; break; }
                            if (s >= 0) rim = Mathf.Min(rim, s);
                        }
                        if (!sandy[i] && rim < 5) land = Color.Lerp(land, C(0x3c7420), 0.55f * (1 - rim / 5)); // grass hanging over the edge
                    }
                    if (fresh[i] < 2.5f)
                    {
                        var water = Color.Lerp(C(0x2f8fb5), C(0x6cc6d6), Smooth(0, -5, fresh[i]) * 0.3f + Fbm(x, y, 9) * 0.5f);
                        land = Color.Lerp(water, land * 0.62f, Smooth(-0.8f, 0.6f, fresh[i]));
                    }
                    var c = Color.Lerp(sea, land, Smooth(-0.8f, 0.8f, d[i]));

                    // The sun stands in the upper left
                    float shade = 0;
                    for (int k = 2; k <= 26; k += 2)
                    {
                        int sx = x - (int)(k * 0.75f), sy = y + (int)(k * 0.66f);
                        if (sx < 0 || sy >= H) break;
                        shade = Mathf.Max(shade, Mathf.Clamp01((high[sy * W + sx] - high[i] - k * 0.62f) / 3f));
                    }
                    c = Color.Lerp(c, new Color(c.r * 0.52f, c.g * 0.58f, c.b * 0.68f), shade * 0.85f);
                    c.a = 1;
                    img[i] = c;
                }
            });
        }

        static Color Sea(int x, int y, float off)
        {
            float sandy = off < 200 ? Smooth(0, 1.1f, Sand(x, y)) : 0;
            float near = Mathf.Exp(-Mathf.Max(0, off) / 46f), n = Fbm(x, y, 95);
            var c = Color.Lerp(C(0x0d4a72), C(0x1b7fa3), n * 0.7f + near * 0.35f);
            c = Color.Lerp(c, Color.Lerp(C(0x3fb0b8), C(0x7fd6c6), sandy), near * (0.5f + 0.3f * sandy));
            float ripple = Fbm(x * 0.45f, y * 1.5f, 13);
            c *= 0.94f + ripple * 0.12f;
            float u = off + (Fbm(x, y, 15) - 0.5f) * 11f, gap = Fbm(x + 60, y + 60, 24);
            float foam = Mathf.Max(Line(u - 4f, 1.9f) * Smooth(0.28f, 0.4f, gap), Mathf.Max(Line(u - 12f, 1.1f) * 0.8f * Smooth(0.42f, 0.55f, gap), Line(u - 21f, 0.8f) * 0.5f * Smooth(0.5f, 0.62f, gap)));
            return Color.Lerp(c, C(0xe4f6f6), foam * 0.9f);
        }

        static float Line(float off, float width) { return 1 - Smooth(width * 0.5f, width * 0.5f + 1.2f, Mathf.Abs(off)); }

        /// <summary>White crests on the open sea.</summary>
        static void Waves()
        {
            var rng = new Random(4);
            var used = new List<Vector2>();
            for (int tries = 0; tries < 900 && used.Count < 46; tries++)
            {
                var p = new Vector2(rng.Next(30, W - 30), rng.Next(30, H - 30));
                if (d[(int)p.y * W + (int)p.x] > -52 || used.Exists(q => Vector2.Distance(p, q) < 92)) continue;
                used.Add(p);
                float r = 16 + (float)rng.NextDouble() * 26, lean = 2.0f + (float)rng.NextDouble() * 0.7f, span = 0.55f + (float)rng.NextDouble() * 0.45f;
                for (int y = (int)-r - 6; y <= r + 6; y++) for (int x = (int)-r - 6; x <= r + 6; x++)
                {
                    int px = (int)p.x + x, py = (int)p.y + y;
                    if (px < 0 || py < 0 || px >= W || py >= H) continue;
                    float a = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(y, x) * Mathf.Rad2Deg, lean * Mathf.Rad2Deg)) * Mathf.Deg2Rad / span;
                    if (a > 1) continue;
                    float back = r - Mathf.Sqrt(x * x + y * y) + (Fbm(px, py, 8) - 0.5f) * 5f; // foam trails behind the crest
                    float v = Mathf.Max(Line(back, 2.6f * (1 - a * a)), back > 0 && back < 9 * (1 - a) ? Smooth(0.5f, 0.6f, Noise(px / 2.6f, py / 2.6f)) * 0.6f : 0);
                    img[py * W + px] = Color.Lerp(img[py * W + px], C(0xd9f0f2), v * 0.8f * (1 - a * a * 0.5f));
                }
            }
        }

        // ---------------------------------------------------------------- Models

        class Prop { public string Name; public Vector2 At; public float Size, Yaw; }
        class Shot { public Color[] Pixels; public int Size; public float Foot; }

        static void Props(IslandDef def)
        {
            var all = new List<Prop>();
            void Put(string name, float lon, float lat, float size, float yaw) { all.Add(new Prop { Name = name, At = Px(lon, lat), Size = size, Yaw = yaw }); }
            Put("VijayaShip", 79.30f, 7.42f, 132, 60);
            Put("YakkhaHut", 80.06f, 8.24f, 44, 150); Put("YakkhaHut", 80.19f, 8.14f, 36, 200);
            Put("Palace_Blue", 80.47f, 8.42f, 58, 180); Put("Dagoba", 80.36f, 8.76f, 60, 180);
            Put("WildElephant", 81.32f, 6.62f, 46, 120); Put("WildElephant", 81.20f, 6.52f, 36, 140);
            Put("Leopard", 81.56f, 6.78f, 32, 230); Put("Deer", 80.98f, 8.72f, 28, 130); Put("Deer", 81.06f, 8.66f, 28, 220);
            Put("Crocodile", 81.22f, 8.02f, 36, 60); Put("PaddyField", 81.06f, 7.92f, 34, 180); Put("PaddyField", 81.62f, 7.36f, 34, 180);
            Put("House_Blue", 80.43f, 7.52f, 32, 180); Put("House_Blue", 80.52f, 7.46f, 30, 200); Put("Cow_White", 80.33f, 7.45f, 24, 140);
            Put("PaddyField", 80.24f, 7.62f, 34, 180); Put("House_Blue", 80.35f, 9.18f, 30, 170);

            var clear = new List<Vector3>(); // x, y, radius that trees keep away from
            foreach (var p in all) clear.Add(new Vector3(p.At.x, p.At.y + p.Size * 0.2f, p.Size * 0.62f));
            foreach (var t in def.towns) { var p = Px(t.lon, t.lat); for (int k = 0; k < 5; k++) clear.Add(new Vector3(p.x + (t.left ? -24 : 24) * k, p.y, 20)); }
            foreach (var c in def.chapters) { var p = Px(c.lon, c.lat); clear.Add(new Vector3(p.x, p.y, 16)); }

            var rng = new Random(11);
            var trees = new List<Vector2>();
            for (int tries = 0; tries < 9000 && trees.Count < 330; tries++)
            {
                var p = new Vector2(rng.Next(20, W / 2 + 60), rng.Next(20, H - 20));
                int x = (int)p.x, y = (int)p.y;
                float shore = d[y * W + x];
                if (shore < 20 || Fresh(x, y) < 9) continue;
                bool onEdge = false;
                foreach (float l in Levels) { float s = Step(x, y, l); onEdge |= s < 4 && s > -Cliff - 3; }
                if (onEdge || clear.Exists(c => Vector2.Distance(p, new Vector2(c.x, c.y)) < c.z)) continue;
                float wood = Fbm(x + 50, y + 800, 70);
                if (shore > 46 && wood < 0.5f) continue; // groups of trees with open ground between
                if (trees.Exists(q => Vector2.Distance(p, q) < 15)) continue;
                trees.Add(p);
                bool palm = shore < 46 || rng.NextDouble() < 0.12;
                all.Add(new Prop { Name = palm ? "CoconutPalm" : rng.Next(3) == 0 ? "TreeSmall" : "TreeLarge", At = p, Size = palm ? rng.Next(36, 46) : rng.Next(25, 33), Yaw = rng.Next(4) * 90 });
            }
            for (int tries = 0, n = 0; tries < 4000 && n < 20; tries++)
            {
                var p = new Vector2(rng.Next(20, W / 2 + 80), rng.Next(20, H - 20));
                float off = d[(int)p.y * W + (int)p.x];
                if (off > -13 || off < -32 || Sandy((int)p.x, (int)p.y) || all.Exists(q => q.Name == "Boulder" && Vector2.Distance(q.At, p) < 46)) continue;
                all.Add(new Prop { Name = "Boulder", At = p, Size = rng.Next(14, 25), Yaw = rng.Next(360) });
                n++;
            }
            all.Sort((a, b) => b.At.y.CompareTo(a.At.y)); // the nearer ones over the farther ones

            var shots = new Dictionary<string, Shot>();
            foreach (var p in all) { string key = Key(p); if (!shots.ContainsKey(key)) shots[key] = Take(p); }

            var shadow = new float[W * H];
            foreach (var p in all)
            {
                var s = shots[Key(p)];
                for (int y = 0; y < s.Size; y++) for (int x = 0; x < s.Size; x++)
                {
                    float a = s.Pixels[y * s.Size + x].a, up = y - s.Foot;
                    if (a < 0.3f) continue;
                    int px = (int)(p.At.x + x - s.Size * 0.5f + Mathf.Max(0, up) * 0.55f) + 2, py = (int)(p.At.y + up * 0.45f) - 2;
                    for (int k = 0; k < 2; k++) if (px + k >= 0 && py >= 0 && px + k < W && py < H) shadow[py * W + px + k] = Mathf.Max(shadow[py * W + px + k], a);
                }
            }
            shadow = Blur(shadow, 1);
            for (int i = 0; i < img.Length; i++) { var c = img[i]; float v = shadow[i] * 0.5f; img[i] = new Color(c.r * (1 - v), c.g * (1 - v * 0.9f), c.b * (1 - v * 0.75f), 1); }
            foreach (var p in all)
            {
                var s = shots[Key(p)];
                int left = (int)(p.At.x - s.Size * 0.5f), low = (int)(p.At.y - s.Foot);
                for (int y = 0; y < s.Size; y++) for (int x = 0; x < s.Size; x++)
                {
                    int px = left + x, py = low + y;
                    if (px < 0 || py < 0 || px >= W || py >= H) continue;
                    var c = s.Pixels[y * s.Size + x];
                    if (c.a > 0) img[py * W + px] = Color.Lerp(img[py * W + px], new Color(c.r, c.g, c.b, 1), c.a);
                }
            }
        }

        static string Key(Prop p) { return p.Name + p.Size + "/" + p.Yaw; }

        /// <summary>A picture of a model from above, with a dark outline. Two shots, on black and on white, give its transparency.</summary>
        static Shot Take(Prop p)
        {
            const int Fine = 4;
            int size = Mathf.CeilToInt(p.Size) + 6, n = size * Fine;
            var scene = EditorSceneManager.NewPreviewScene();
            var rt = new RenderTexture(n, n, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                var prefab = Array.Find(Catalog.Get.prefabs, x => x.name == p.Name);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.rotation = Quaternion.Euler(0, p.Yaw, 0);
                var sun = new GameObject("Sun").AddComponent<Light>();
                EditorSceneManager.MoveGameObjectToScene(sun.gameObject, scene);
                sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1f, 0.97f, 0.88f);
                sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, -0.8f, -0.25f));
                var cam = new GameObject("Camera").AddComponent<Camera>();
                EditorSceneManager.MoveGameObjectToScene(cam.gameObject, scene);
                cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.orthographic = true; cam.allowHDR = false;
                cam.transform.rotation = Quaternion.Euler(58, 0, 0);
                var box = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) box.Encapsulate(r.bounds);
                var inv = Quaternion.Inverse(cam.transform.rotation);
                float half = 0;
                for (int k = 0; k < 8; k++)
                {
                    var q = inv * Vector3.Scale(box.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1));
                    half = Mathf.Max(half, Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)));
                }
                cam.orthographicSize = half * size / (size - 6f);
                cam.transform.position = box.center - cam.transform.forward * 20;
                cam.nearClipPlane = 1; cam.farClipPlane = 60; cam.targetTexture = rt;
                var black = Shoot(cam, rt, Color.black);
                var white = Shoot(cam, rt, Color.white);
                var s = new Shot { Size = size, Pixels = new Color[size * size] };
                s.Foot = ((inv * (go.transform.position - cam.transform.position)).y / cam.orthographicSize * 0.5f + 0.5f) * size;
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    Color sum = Color.clear;
                    for (int j = 0; j < Fine; j++) for (int i = 0; i < Fine; i++)
                    {
                        int at = (y * Fine + j) * n + x * Fine + i;
                        float a = Mathf.Clamp01(1 - (white[at].g - black[at].g));
                        sum.r += black[at].r; sum.g += black[at].g; sum.b += black[at].b; sum.a += a;
                    }
                    if (sum.a > 0.01f) s.Pixels[y * size + x] = new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / (Fine * Fine));
                }
                var plain = (Color[])s.Pixels.Clone();
                for (int y = 1; y < size - 1; y++) for (int x = 1; x < size - 1; x++)
                {
                    int i = y * size + x;
                    float round = Mathf.Max(Mathf.Max(plain[i - 1].a, plain[i + 1].a), Mathf.Max(plain[i - size].a, plain[i + size].a)) * 0.75f;
                    float a = Mathf.Max(plain[i].a, round);
                    if (a > plain[i].a) s.Pixels[i] = Color.Lerp(new Color(0.10f, 0.09f, 0.06f, a), new Color(plain[i].r, plain[i].g, plain[i].b, a), plain[i].a);
                }
                return s;
            }
            finally
            {
                RenderTexture.active = null;
                EditorSceneManager.ClosePreviewScene(scene);
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        static Color[] Shoot(Camera cam, RenderTexture rt, Color back)
        {
            cam.backgroundColor = back;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            var px = t.GetPixels();
            UnityEngine.Object.DestroyImmediate(t);
            return px;
        }
    }
}
