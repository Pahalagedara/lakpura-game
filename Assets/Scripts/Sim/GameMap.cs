using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    public enum Ground : byte { Grass, Dry, Water, Sand, Road } // saved, so only ever add to the end

    /// <summary>Round map on a tile grid. Occupied tiles can't be built on; blocked tiles can't be walked on.</summary>
    public class GameMap
    {
        public readonly int Size;
        public readonly Ground[] Tiles;
        public readonly int[] Occupant; // entity id, 0 when free
        public readonly bool[] Blocked;
        public readonly bool[] Explored;
        /// <summary>Radius of the playable circle. It stops short of the grid, so the outermost tiles are always cloud.</summary>
        public readonly float Radius;
        readonly bool[] inside;
        readonly byte[] pass;         // one bit for each owner whose people can walk through a blocked tile: an open gate
        readonly int[][] regions = new int[Simulation.Owners][];
        readonly int[] regionsOf = new int[Simulation.Owners];
        readonly Stack<int> flood = new Stack<int>();
        /// <summary>Goes up whenever something is built or cleared away.</summary>
        public int Version { get; private set; }

        public GameMap(int size)
        {
            Size = size;
            Tiles = new Ground[size * size];
            Occupant = new int[size * size];
            Blocked = new bool[size * size];
            Explored = new bool[size * size];
            for (int i = 0; i < regionsOf.Length; i++) regionsOf[i] = -1;
            inside = new bool[size * size];
            pass = new byte[size * size];
            Radius = size * 0.5f - 1.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    inside[y * size + x] = dx * dx + dy * dy <= Radius * Radius;
                }
        }

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Size && y < Size; }
        public bool Inside(int x, int y) { return InBounds(x, y) && inside[y * Size + x]; }
        public int Index(int x, int y) { return y * Size + x; }
        public bool Walkable(int x, int y) { return Inside(x, y) && !Blocked[y * Size + x]; }
        public bool WalkableAt(float x, float z) { return Walkable((int)Math.Floor(x), (int)Math.Floor(z)); }
        /// <summary>Also counts the open gates of this owner and their friends.</summary>
        public bool Walkable(int x, int y, int owner) { return Walkable(x, y) || (owner >= 0 && Inside(x, y) && (pass[y * Size + x] >> owner & 1) != 0); }
        public bool WalkableAt(float x, float z, int owner) { return Walkable((int)Math.Floor(x), (int)Math.Floor(z), owner); }

        /// <summary>Lets some owners through a blocked tile, one bit for each.</summary>
        public void LetPass(int x, int y, byte owners) { pass[Index(x, y)] = owners; Version++; }

        /// <summary>Tiles with the same number can be walked between by this owner's people. 0: nobody can stand there.</summary>
        public int Region(int owner, int x, int y)
        {
            if (!InBounds(x, y)) return 0;
            if (regionsOf[owner] != Version) FindRegions(owner);
            return regions[owner][Index(x, y)];
        }

        void FindRegions(int owner)
        {
            regionsOf[owner] = Version;
            var r = regions[owner] ?? (regions[owner] = new int[Size * Size]);
            Array.Clear(r, 0, r.Length);
            int next = 0;
            for (int i = 0; i < r.Length; i++)
            {
                if (r[i] != 0 || !Walkable(i % Size, i / Size, owner)) continue;
                r[i] = ++next;
                flood.Push(i);
                while (flood.Count > 0)
                {
                    int t = flood.Pop(), x = t % Size, y = t / Size;
                    Spread(r, next, x + 1, y, owner); Spread(r, next, x - 1, y, owner);
                    Spread(r, next, x, y + 1, owner); Spread(r, next, x, y - 1, owner);
                }
            }
        }

        void Spread(int[] r, int number, int x, int y, int owner)
        {
            if (!Walkable(x, y, owner) || r[Index(x, y)] != 0) return;
            r[Index(x, y)] = number;
            flood.Push(Index(x, y));
        }

        public bool Buildable(int x, int y)
        {
            return Inside(x, y) && Occupant[y * Size + x] == 0 && Tiles[y * Size + x] != Ground.Water;
        }

        /// <summary>Tiles whose look has changed since the map was made, for drawing.</summary>
        public readonly List<Tile> Repainted = new List<Tile>();

        /// <summary>Lays a road, or lets grass grow.</summary>
        public void SetGround(int x, int y, Ground g) { Tiles[Index(x, y)] = g; Repainted.Add(new Tile(x, y)); }

        public void SetWater(int x, int y)
        {
            Tiles[Index(x, y)] = Ground.Water;
            Blocked[Index(x, y)] = true;
            Version++;
        }

        public void Occupy(int x, int y, int size, int id, bool block) { Occupy(x, y, size, size, id, block); }

        public void Occupy(int x, int y, int width, int depth, int id, bool block)
        {
            Version++;
            for (int j = y; j < y + depth; j++)
                for (int i = x; i < x + width; i++)
                {
                    pass[Index(i, j)] = 0;
                    Occupant[Index(i, j)] = id;
                    Blocked[Index(i, j)] = block || Tiles[Index(i, j)] == Ground.Water;
                }
        }

        public void Free(int x, int y, int width, int depth) { Occupy(x, y, width, depth, 0, false); }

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
