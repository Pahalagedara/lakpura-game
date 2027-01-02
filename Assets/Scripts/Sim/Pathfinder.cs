using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>A* over the tile grid. Arrays are reused, so a search allocates nothing.</summary>
    public class Pathfinder
    {
        const float Diagonal = 1.41421356f;
        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        readonly GameMap map;
        readonly float[] g, f;
        readonly int[] parent, seen, closed, heap;
        readonly List<int> tiles = new List<int>();
        int heapCount, stamp, who;

        public Pathfinder(GameMap map)
        {
            this.map = map;
            int n = map.Size * map.Size;
            g = new float[n]; f = new float[n];
            parent = new int[n]; seen = new int[n]; closed = new int[n];
            heap = new int[n * 8 + 8];
        }

        /// <summary>
        /// Finds a path from a point to the rectangle (gx, gy, w, h), grown by <paramref name="grow"/> tiles.
        /// Fills <paramref name="path"/> and returns true when the goal is reachable. If it isn't,
        /// the path leads to the closest reachable tile and the result is false.
        /// The owner decides which gates are open.
        /// </summary>
        public bool Find(float sx, float sz, int gx, int gy, int w, int h, int grow, List<Vec2> path, int owner = -1)
        {
            path.Clear();
            who = owner;
            int size = map.Size;
            int startX = Clamp((int)Math.Floor(sx)), startY = Clamp((int)Math.Floor(sz));
            int x0 = gx - grow, y0 = gy - grow, x1 = gx + w - 1 + grow, y1 = gy + h - 1 + grow;

            stamp++;
            heapCount = 0;
            int start = startY * size + startX;
            g[start] = 0; f[start] = H(startX, startY, x0, y0, x1, y1);
            parent[start] = -1; seen[start] = stamp;
            Push(start);

            int best = start;
            float bestH = f[start];
            bool found = false;

            while (heapCount > 0)
            {
                int cur = Pop();
                if (closed[cur] == stamp) continue;
                closed[cur] = stamp;
                int cx = cur % size, cy = cur / size;
                bool curOpen = map.Walkable(cx, cy, who);

                if (curOpen && cx >= x0 && cx <= x1 && cy >= y0 && cy <= y1) { best = cur; found = true; break; }
                float curH = f[cur] - g[cur];
                if (curH < bestH - 0.001f && curOpen) { bestH = curH; best = cur; }

                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + DX[d], ny = cy + DY[d];
                    if (!map.InBounds(nx, ny)) continue;
                    int n = ny * size + nx;
                    if (closed[n] == stamp) continue;
                    // A unit that starts on a blocked tile (something was built on it) may walk out.
                    if (curOpen && !map.Walkable(nx, ny, who)) continue;
                    if (d >= 4 && curOpen && (!map.Walkable(cx, ny, who) || !map.Walkable(nx, cy, who))) continue;

                    float ng = g[cur] + (d >= 4 ? Diagonal : 1f) + (map.Walkable(nx, ny, who) ? 0f : 4f);
                    if (seen[n] == stamp && ng >= g[n]) continue;
                    seen[n] = stamp;
                    g[n] = ng;
                    f[n] = ng + H(nx, ny, x0, y0, x1, y1);
                    parent[n] = cur;
                    Push(n);
                }
            }

            tiles.Clear();
            for (int t = best; t != -1; t = parent[t]) tiles.Add(t);
            tiles.Reverse();
            Smooth(sx, sz, path);
            return found;
        }

        /// <summary>Drops waypoints that can be skipped by walking in a straight line.</summary>
        void Smooth(float sx, float sz, List<Vec2> path)
        {
            int size = map.Size;
            if (tiles.Count == 1)
            {
                path.Add(new Vec2(tiles[0] % size + 0.5f, tiles[0] / size + 0.5f));
                return;
            }
            float px = sx, pz = sz;
            int i = 0;
            while (i < tiles.Count - 1)
            {
                int next = i + 1;
                for (int j = Math.Min(tiles.Count - 1, i + 16); j > i + 1; j--)
                    if (Clear(px, pz, tiles[j] % size + 0.5f, tiles[j] / size + 0.5f)) { next = j; break; }
                i = next;
                px = tiles[i] % size + 0.5f; pz = tiles[i] / size + 0.5f;
                path.Add(new Vec2(px, pz));
            }
        }

        bool Clear(float ax, float az, float bx, float bz)
        {
            const float r = 0.25f;
            float dx = bx - ax, dz = bz - az;
            int steps = (int)(Math.Sqrt(dx * dx + dz * dz) / 0.2f) + 1;
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps, x = ax + dx * t, z = az + dz * t;
                if (!map.WalkableAt(x - r, z - r, who) || !map.WalkableAt(x + r, z - r, who) ||
                    !map.WalkableAt(x - r, z + r, who) || !map.WalkableAt(x + r, z + r, who)) return false;
            }
            return true;
        }

        int Clamp(int v) { return Math.Max(0, Math.Min(map.Size - 1, v)); }

        static float H(int x, int y, int x0, int y0, int x1, int y1)
        {
            int dx = Math.Max(0, Math.Max(x0 - x, x - x1)), dy = Math.Max(0, Math.Max(y0 - y, y - y1));
            int min = Math.Min(dx, dy), max = Math.Max(dx, dy);
            return max - min + min * Diagonal;
        }

        void Push(int n)
        {
            int i = heapCount++;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (f[heap[p]] <= f[n]) break;
                heap[i] = heap[p];
                i = p;
            }
            heap[i] = n;
        }

        int Pop()
        {
            int top = heap[0], last = heap[--heapCount], i = 0;
            while (true)
            {
                int c = i * 2 + 1;
                if (c >= heapCount) break;
                if (c + 1 < heapCount && f[heap[c + 1]] < f[heap[c]]) c++;
                if (f[heap[c]] >= f[last]) break;
                heap[i] = heap[c];
                i = c;
            }
            heap[i] = last;
            return top;
        }
    }
}
