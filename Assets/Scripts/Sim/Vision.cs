using System;

namespace Lakpura.Sim
{
    // What the player can see. Ground is under cloud until someone goes near it, and then stays clear.
    // People on it, though, are only seen while someone of the player's is near.
    public partial class Simulation
    {
        /// <summary>On when a person is playing. Off while two computer players fight behind the menu.</summary>
        public bool Fog { get; private set; }
        /// <summary>Goes up whenever what the player sees changes, so that the view knows to redraw.</summary>
        public int VisionVersion { get; private set; }
        float visionTimer;
        bool[] visible, before;

        public void EnableFog()
        {
            Fog = true;
            visible = new bool[Map.Tiles.Length];
            before = new bool[Map.Tiles.Length];
            Look();
        }

        /// <summary>Whether this tile is free of cloud.</summary>
        public bool Seen(int x, int y) { return Map.Inside(x, y) && (!Fog || Map.Explored[Map.Index(x, y)]); }
        public bool SeenAt(float x, float z) { return Seen((int)Math.Floor(x), (int)Math.Floor(z)); }

        /// <summary>Whether any part of it stands on cleared ground.</summary>
        public bool Seen(Entity e)
        {
            var b = e as Building;
            if (b == null) return SeenAt(e.X, e.Z);
            for (int y = b.TileY; y < b.TileY + b.Depth; y++)
                for (int x = b.TileX; x < b.TileX + b.Width; x++) if (Seen(x, y)) return true;
            return false;
        }

        /// <summary>Whether someone of the player's is near enough to see this tile now.</summary>
        public bool InSight(int x, int y) { return Map.Inside(x, y) && (!Fog || visible[Map.Index(x, y)]); }
        public bool InSight(Unit u) { return u.Owner == 0 || InSight((int)Math.Floor(u.X), (int)Math.Floor(u.Z)); }

        /// <summary>Other people's buildings stay on show once they have been seen.</summary>
        public bool Shown(Building b) { return !Fog || b.Owner == 0 || b.Spotted; }

        /// <summary>Whether an owner's people can't see this, so can't go after it either.</summary>
        bool HiddenFrom(int owner, Entity e)
        {
            var u = e as Unit;
            if (Duel != null && !Duelist(e)) return true; // the kings see only each other
            if (u != null && u.VeilTime > 0 && u.Owner != owner) return true;
            if (!Fog || owner != 0) return false;
            var b = e as Building;
            return u != null ? !InSight(u) : b != null ? !Shown(b) : !Seen(e);
        }

        void UpdateVision(float dt)
        {
            if (!Fog) return;
            visionTimer -= dt;
            if (visionTimer > 0) return;
            visionTimer = 0.25f;
            Look();
        }

        void Look()
        {
            var last = visible; visible = before; before = last;
            Array.Clear(visible, 0, visible.Length);
            foreach (var u in Units) if (!u.Dead && u.Owner == 0) Clear(u.X, u.Z, u.Def.Hero ? Defs.HeroVision : Defs.UnitVision);
            if (Duel != null) Clear(Duel.X, Duel.Z, Duel.R + 4f);
            foreach (var b in Buildings)
                if (!b.Dead && b.Owner == 0) Clear(b.X, b.Z, b.Size * 0.5f + (b.Type == BuildingType.Watchtower && b.Done ? Defs.TowerVision : Defs.BuildingVision));
            foreach (var b in Buildings)
                if (!b.Spotted)
                    for (int y = b.TileY; y < b.TileY + b.Depth; y++) for (int x = b.TileX; x < b.TileX + b.Width; x++) b.Spotted |= InSight(x, y);
            for (int i = 0; i < visible.Length; i++) if (visible[i] != before[i]) { VisionVersion++; break; }
        }

        void Clear(float x, float z, float r)
        {
            int x0 = (int)Math.Floor(x - r), x1 = (int)Math.Floor(x + r), y0 = (int)Math.Floor(z - r), y1 = (int)Math.Floor(z + r);
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    if (!Map.Inside(tx, ty) || visible[Map.Index(tx, ty)]) continue;
                    float dx = tx + 0.5f - x, dz = ty + 0.5f - z;
                    if (dx * dx + dz * dz > r * r) continue;
                    Map.Explored[Map.Index(tx, ty)] = visible[Map.Index(tx, ty)] = true;
                }
        }

        string PackExplored() { return string.Concat(Array.ConvertAll(Map.Explored, e => e ? "1" : "0")); }

        /// <summary>Saves from before the clouds have no list; they start with what the player's people can see.</summary>
        void UnpackExplored(string s)
        {
            if (s != null && s.Length == Map.Explored.Length)
                for (int i = 0; i < s.Length; i++) Map.Explored[i] = s[i] == '1';
        }
    }
}
