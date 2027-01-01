using System;

namespace Lakpura.Sim
{
    public enum Ground : byte { Grass, Dry, Water, Sand }

    /// <summary>Tile grid. Occupied tiles can't be built on; blocked tiles can't be walked on.</summary>
    public class GameMap
    {
        public readonly int Size;
        public readonly Ground[] Tiles;
        public readonly int[] Occupant; // entity id, 0 when free
        public readonly bool[] Blocked;

        public GameMap(int size)
        {
            Size = size;
            Tiles = new Ground[size * size];
            Occupant = new int[size * size];
            Blocked = new bool[size * size];
        }

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Size && y < Size; }
        public int Index(int x, int y) { return y * Size + x; }
        public bool Walkable(int x, int y) { return InBounds(x, y) && !Blocked[y * Size + x]; }
        public bool WalkableAt(float x, float z) { return Walkable((int)Math.Floor(x), (int)Math.Floor(z)); }
        public bool Buildable(int x, int y)
        {
            return InBounds(x, y) && Occupant[y * Size + x] == 0 && Tiles[y * Size + x] != Ground.Water;
        }

        public void SetWater(int x, int y)
        {
            Tiles[Index(x, y)] = Ground.Water;
            Blocked[Index(x, y)] = true;
        }

        public void Occupy(int x, int y, int size, int id, bool block)
        {
            for (int j = y; j < y + size; j++)
                for (int i = x; i < x + size; i++)
                {
                    Occupant[Index(i, j)] = id;
                    Blocked[Index(i, j)] = block;
                }
        }

        public void Free(int x, int y, int size) { Occupy(x, y, size, 0, false); }

        /// <summary>Nearest walkable tile to a point, searching outward in rings.</summary>
        public bool NearestWalkable(float px, float pz, out int rx, out int ry)
        {
            int cx = Math.Max(0, Math.Min(Size - 1, (int)Math.Floor(px)));
            int cy = Math.Max(0, Math.Min(Size - 1, (int)Math.Floor(pz)));
            for (int r = 0; r < Size; r++)
            {
                float best = float.MaxValue;
                rx = ry = -1;
                for (int y = cy - r; y <= cy + r; y++)
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r || !Walkable(x, y)) continue;
                        float dx = x + 0.5f - px, dz = y + 0.5f - pz, d = dx * dx + dz * dz;
                        if (d < best) { best = d; rx = x; ry = y; }
                    }
                if (rx >= 0) return true;
            }
            rx = cx; ry = cy;
            return false;
        }
    }
}
