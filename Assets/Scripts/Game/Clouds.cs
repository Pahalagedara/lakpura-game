using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    /// <summary>
    /// The drifting clouds over unexplored ground and all around the round map, and the shade over cleared ground
    /// that nobody is near. Two quads that share one small mask: red is cloud, green is shade.
    /// </summary>
    public class Clouds
    {
        static Texture2D puffs;
        static Material material, shade;

        readonly Simulation sim;
        /// <summary>A cut scene that clears some ground for itself.</summary>
        Cutscene scene;
        readonly Texture2D mask;
        readonly byte[] pixels;
        readonly float[] now, target;
        int version = -1;
        bool moving;

        public Clouds(Transform parent, Simulation sim)
        {
            this.sim = sim;
            int n = sim.Map.Size;
            pixels = new byte[n * n * 2];
            now = new float[n * n * 2];
            target = new float[n * n * 2];
            mask = new Texture2D(n, n, TextureFormat.RG16, false, true) { name = "Cloud mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            if (material == null) material = new Material(Resources.Load<Shader>("Shaders/RtsClouds")) { renderQueue = 2950 }; // over ground marks, under bars
            if (puffs == null) puffs = MakePuffs();
            material.SetTexture("_Puffs", puffs);
            material.SetTexture("_Mask", mask);
            material.SetFloat("_MapSize", n);

            if (shade == null) shade = new Material(Resources.Load<Shader>("Shaders/RtsDim")) { renderQueue = 3050 }; // over models, under bars
            shade.SetTexture("_Mask", mask);
            shade.SetFloat("_MapSize", n);
            Sheet(parent, "Clouds", n, n + 120, material);
            Sheet(parent, "Shade", n, n, shade);

            Retarget();
            target.CopyTo(now, 0);
            Upload();
        }

        static void Sheet(Transform parent, string name, int n, float size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(n * 0.5f, 0.06f, n * 0.5f), Quaternion.Euler(90, 0, 0));
            go.transform.localScale = new Vector3(size, size, 1);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Destroy() { Object.Destroy(mask); }

        public void Light(Cutscene s)
        {
            scene = s;
            Retarget();
            if (s != null) { target.CopyTo(now, 0); Upload(); }
        }

        public void Update(float dt)
        {
            if (version != sim.VisionVersion) Retarget();
            if (!moving) return;
            moving = false;
            float step = dt * 1.6f;
            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] == target[i]) continue;
                now[i] = Mathf.MoveTowards(now[i], target[i], step);
                moving = true;
            }
            Upload();
        }

        /// <summary>1 under cloud or shade, 0 in the clear, averaged with the neighbours so that edges come out round.</summary>
        void Retarget()
        {
            version = sim.VisionVersion;
            int n = sim.Map.Size;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int covered = 0, dark = 0;
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) 
                    {
                        // At the map's edge this opens the view over the sea beyond, as the mask repeats there
                        if (scene != null && scene.Clear(x + i + 0.5f, y + j + 0.5f)) continue;
                        if (!sim.Seen(x + i, y + j)) covered++;
                        if (!sim.InSight(x + i, y + j)) dark++;
                    }
                    target[(y * n + x) * 2] = covered / 9f;
                    target[(y * n + x) * 2 + 1] = dark / 9f;
                }
            moving = true;
        }

        void Upload()
        {
            for (int i = 0; i < now.Length; i++) pixels[i] = (byte)(now[i] * 255f);
            mask.SetPixelData(pixels, 0);
            mask.Apply(false);
        }

        /// <summary>Averages each point with its neighbours up to r away, along x and then y, wrapping at the edges.</summary>
        static float[] Soften(float[] src, int n, int r)
        {
            for (int axis = 0; axis < 2; axis++)
            {
                var dst = new float[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float sum = 0;
                        for (int k = -r; k <= r; k++) sum += axis == 0 ? src[y * n + (x + k + n) % n] : src[(y + k + n) % n * n + x];
                        dst[y * n + x] = sum / (2 * r + 1);
                    }
                src = dst;
            }
            return src;
        }

        /// <summary>A repeating field of overlapping balls. Red is the light on them, alpha their height.</summary>
        static Texture2D MakePuffs()
        {
            const int n = 256;
            var height = new float[n * n];
            var rng = new System.Random(11);
            for (int k = 0; k < 170; k++)
            {
                int cx = rng.Next(n), cy = rng.Next(n), r = rng.Next(14, 40);
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        float d = r * r - x * x - y * y;
                        if (d <= 0) continue;
                        int i = ((cy + y + n) % n) * n + (cx + x + n) % n;
                        height[i] = Mathf.Max(height[i], Mathf.Sqrt(d));
                    }
            }
            for (int pass = 0; pass < 3; pass++) height = Soften(height, n, 4); // no hard creases between the balls
            var px = new Color32[n * n];
            var sun = new Vector3(-0.5f, -0.35f, 0.8f).normalized;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float h = height[y * n + x];
                    float dx = height[y * n + (x + 2) % n] - height[y * n + (x + n - 2) % n], dy = height[(y + 2) % n * n + x] - height[(y + n - 2) % n * n + x];
                    var normal = new Vector3(-dx * 0.25f, -dy * 0.25f, 1f).normalized;
                    byte light = (byte)(255 * Mathf.Clamp01(Vector3.Dot(normal, sun) * 0.75f + 0.25f * h / 50f));
                    px[y * n + x] = new Color32(light, light, light, (byte)(255 * Mathf.Clamp01(h / 40f)));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Cloud puffs", wrapMode = TextureWrapMode.Repeat };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
