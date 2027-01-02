using Lakpura.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lakpura
{
    /// <summary>Round minimap, turned 45 degrees to match the camera. Tap or drag on it to jump there.</summary>
    public class Minimap : MonoBehaviour, IPointerDownHandler, IDragHandler, ICanvasRaycastFilter
    {
        GameRoot root;
        Texture2D tex;
        Color32[] ground, pixels;
        float timer, pingUntil;
        int pingX, pingY;
        Simulation drawn;
        readonly System.Collections.Generic.List<Goal> goals = new System.Collections.Generic.List<Goal>();

        public void Init(GameRoot root)
        {
            this.root = root;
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
                if (tex == null || tex.width != n)
                {
                    if (tex != null) Destroy(tex);
                    tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                    GetComponent<RawImage>().texture = tex;
                }
                ground = new Color32[n * n];
                pixels = new Color32[n * n];
                for (int i = 0; i < ground.Length; i++)
                    ground[i] = map.Tiles[i] == Ground.Water ? new Color32(62, 140, 176, 255) : map.Tiles[i] == Ground.Sand ? new Color32(212, 192, 140, 255) : map.Tiles[i] == Ground.Dry ? new Color32(160, 144, 92, 255) : new Color32(104, 138, 64, 255);
            }
            for (int i = 0; i < ground.Length; i++) pixels[i] = map.Tiles[i] == Ground.Road ? new Color32(206, 186, 140, 255) : ground[i];
            foreach (var r in root.Sim.Nodes)
                if (root.Sim.Seen(r)) pixels[map.Index(r.TileX, r.TileY)] = r.Kind == ResKind.Wood ? new Color32(48, 88, 40, 255) : WorldView.ResColor(r.Kind);
            foreach (var b in root.Sim.Buildings)
                if (root.Sim.Shown(b)) for (int y = 0; y < b.Depth; y++)
                    for (int x = 0; x < b.Width; x++) pixels[map.Index(b.TileX + x, b.TileY + y)] = Team(b.Owner);
            var cloud = new Color32(214, 222, 232, 255);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) 
                if (!root.Sim.Seen(x, y)) pixels[y * n + x] = cloud;
                else if (!root.Sim.InSight(x, y)) { var c = pixels[y * n + x]; pixels[y * n + x] = new Color32((byte)(c.r * 2 / 3), (byte)(c.g * 2 / 3), (byte)(c.b * 2 / 3), 255); }
            int thick = n > 64 ? 2 : 1; // people still show on a big map
            foreach (var u in root.Sim.Units) if (root.Sim.InSight(u)) for (int dot = 0; dot < thick * thick; dot++) Dot((int)u.X + dot % 2, (int)u.Z + dot / 2, u.Owner >= 4 ? Color32.Lerp(Team(u.Owner), new Color32(255, 255, 255, 255), 0.35f) : u.Owner == 0 ? new Color32(190, 225, 255, 255) : u.Owner == Simulation.Neutral ? new Color32(255, 214, 130, 255) : u.Owner == Simulation.Wild ? (u.Def.Temper > 0 ? new Color32(255, 130, 40, 255) : new Color32(206, 150, 92, 255)) : new Color32(255, 120, 100, 255));

            if (root.Sim.Mission != null)
            {
                root.Sim.Mission.GetGoals(goals);
                foreach (var g in goals) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) Dot((int)g.X + x, (int)g.Z + y, new Color32(255, 200, 40, 255));
            }

            // Camera marker
            int cx = (int)root.Cam.Focus.x, cy = (int)root.Cam.Focus.z;
            for (int k = -5; k <= 5; k++)
            {
                var white = new Color32(40, 30, 20, 255); // dark, to show on ground and cloud alike
                Dot(cx + k, cy - 5, white); Dot(cx + k, cy + 5, white); Dot(cx - 5, cy + k, white); Dot(cx + 5, cy + k, white);
            }
            if (Time.unscaledTime < pingUntil && (int)(Time.unscaledTime * 4) % 2 == 0)
                for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) Dot(pingX + x, pingY + y, new Color32(255, 240, 60, 255));
            tex.SetPixels32(pixels);
            tex.Apply(false);
        }

        void Dot(int x, int y, Color32 c) { if (root.Sim.Map.InBounds(x, y)) pixels[root.Sim.Map.Index(x, y)] = c; }

        static Color32 Team(int owner) { return Models.Team[owner]; }

        /// <summary>Only the circle takes touches, not the corners of the square around it.</summary>
        public bool IsRaycastLocationValid(Vector2 screen, Camera cam)
        {
            var rt = (RectTransform)transform;
            Vector2 p;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, cam, out p) && p.magnitude <= rt.rect.width * 0.5f;
        }

        public void OnPointerDown(PointerEventData e) { Jump(e); }
        public void OnDrag(PointerEventData e) { Jump(e); }

        void Jump(PointerEventData e)
        {
            if (!root.InGame || root.Paused) return;
            var rt = (RectTransform)transform;
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out p)) return;
            float n = root.Sim.Map.Size;
            root.Cam.LookAt((p.x / rt.rect.width + 0.5f) * n, (p.y / rt.rect.height + 0.5f) * n);
            timer = 0;
        }
    }
}
