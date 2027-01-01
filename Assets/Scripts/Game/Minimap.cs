using Lakpura.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lakpura
{
    /// <summary>Diamond minimap, turned 45 degrees to match the camera. Tap or drag on it to jump there.</summary>
    public class Minimap : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        GameRoot root;
        Texture2D tex;
        Color32[] ground, pixels;
        float timer, pingUntil;
        int pingX, pingY;
        Simulation drawn;

        public void Init(GameRoot root)
        {
            this.root = root;
            tex = new Texture2D(MapGenerator.MapSize, MapGenerator.MapSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            GetComponent<RawImage>().texture = tex;
        }

        public void Ping(float x, float z) { pingX = (int)x; pingY = (int)z; pingUntil = Time.unscaledTime + 4f; }

        public void Tick(float dt)
        {
            timer -= dt;
            if (timer > 0 && drawn == root.Sim) return;
            timer = 0.25f;
            Redraw();
        }

        void Redraw()
        {
            var map = root.Sim.Map;
            int n = map.Size;
            if (drawn != root.Sim)
            {
                drawn = root.Sim;
                ground = new Color32[n * n];
                pixels = new Color32[n * n];
                for (int i = 0; i < ground.Length; i++)
                    ground[i] = map.Tiles[i] == Ground.Water ? new Color32(62, 140, 176, 255) : map.Tiles[i] == Ground.Sand ? new Color32(212, 192, 140, 255) : map.Tiles[i] == Ground.Dry ? new Color32(160, 144, 92, 255) : new Color32(104, 138, 64, 255);
            }
            ground.CopyTo(pixels, 0);
            foreach (var r in root.Sim.Nodes)
                pixels[map.Index(r.TileX, r.TileY)] = r.Kind == ResKind.Wood ? new Color32(48, 88, 40, 255) : WorldView.ResColor(r.Kind);
            foreach (var b in root.Sim.Buildings)
                for (int y = 0; y < b.Size; y++)
                    for (int x = 0; x < b.Size; x++) pixels[map.Index(b.TileX + x, b.TileY + y)] = Team(b.Owner);
            foreach (var u in root.Sim.Units) Dot((int)u.X, (int)u.Z, u.Owner == 0 ? new Color32(190, 225, 255, 255) : u.Owner == Simulation.Neutral ? new Color32(255, 214, 130, 255) : new Color32(255, 120, 100, 255));

            // Camera marker
            int cx = (int)root.Cam.Focus.x, cy = (int)root.Cam.Focus.z;
            for (int k = -5; k <= 5; k++)
            {
                var white = new Color32(255, 255, 255, 255);
                Dot(cx + k, cy - 5, white); Dot(cx + k, cy + 5, white); Dot(cx - 5, cy + k, white); Dot(cx + 5, cy + k, white);
            }
            if (Time.unscaledTime < pingUntil && (int)(Time.unscaledTime * 4) % 2 == 0)
                for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) Dot(pingX + x, pingY + y, new Color32(255, 240, 60, 255));
            tex.SetPixels32(pixels);
            tex.Apply(false);
        }

        void Dot(int x, int y, Color32 c) { if (root.Sim.Map.InBounds(x, y)) pixels[root.Sim.Map.Index(x, y)] = c; }

        static Color32 Team(int owner) { return Models.Team[owner]; }

        public void OnPointerDown(PointerEventData e) { Jump(e); }
        public void OnDrag(PointerEventData e) { Jump(e); }

        void Jump(PointerEventData e)
        {
            if (!root.InGame || root.Paused) return;
            var rt = (RectTransform)transform;
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out p)) return;
            float n = MapGenerator.MapSize;
            root.Cam.LookAt((p.x / rt.rect.width + 0.5f) * n, (p.y / rt.rect.height + 0.5f) * n);
            timer = 0;
        }
    }
}
