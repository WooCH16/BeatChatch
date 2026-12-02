using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Where a body can stand, on a grid of square cells. Each open cell knows how far it is from the nearest blocked one,
    // so a body of any radius can ask "can I be here?" with one lookup. Cells the start cannot walk to are blocked, and
    // so is everything outside the grid. The fight's rules stay in the XZ plane; heights are the ground's business.
    public sealed class BeatWalkGrid
    {
        private readonly float originX, originZ, cell;
        private readonly int cols, rows;
        private readonly bool[] open;
        private readonly float[] clear;   // metres from the cell centre to the edge of the nearest blocked cell; 0 when blocked

        private BeatWalkGrid(Vector2 min, float cellM, int cols, int rows, bool[] open)
        {
            originX = min.x;
            originZ = min.y;
            cell = cellM;
            this.cols = cols;
            this.rows = rows;
            this.open = open;
            clear = Distances(open, cols, rows, cellM);
        }

        // `blockedAt(x, z)` is asked at the centre of every cell. Open cells that do not connect to `connectedTo` are
        // blocked; a blocked `connectedTo` is an error.
        public static BeatWalkGrid Create(Vector2 min, Vector2 max, float cellM, Func<float, float, bool> blockedAt, Vector3 connectedTo)
        {
            int cols = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / cellM));
            int rows = Mathf.Max(1, Mathf.CeilToInt((max.y - min.y) / cellM));
            var open = new bool[cols * rows];
            for (int iz = 0; iz < rows; iz++)
                for (int ix = 0; ix < cols; ix++)
                    open[iz * cols + ix] = !blockedAt(min.x + (ix + 0.5f) * cellM, min.y + (iz + 0.5f) * cellM);

            int sx = Mathf.FloorToInt((connectedTo.x - min.x) / cellM), sz = Mathf.FloorToInt((connectedTo.z - min.y) / cellM);
            if (sx < 0 || sz < 0 || sx >= cols || sz >= rows || !open[sz * cols + sx])
                throw new ArgumentException($"The start {connectedTo} is not on an open cell.", nameof(connectedTo));

            var reached = new bool[open.Length];
            var queue = new Queue<int>();
            reached[sz * cols + sx] = true;
            queue.Enqueue(sz * cols + sx);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % cols, z = i / cols;
                Visit(x - 1, z); Visit(x + 1, z); Visit(x, z - 1); Visit(x, z + 1);
            }
            void Visit(int x, int z)
            {
                if (x < 0 || z < 0 || x >= cols || z >= rows) return;
                int j = z * cols + x;
                if (!open[j] || reached[j]) return;
                reached[j] = true;
                queue.Enqueue(j);
            }
            return new BeatWalkGrid(min, cellM, cols, rows, reached);
        }

        private int CellOf(float x, float z, out bool inside)
        {
            int ix = Mathf.FloorToInt((x - originX) / cell), iz = Mathf.FloorToInt((z - originZ) / cell);
            inside = ix >= 0 && iz >= 0 && ix < cols && iz < rows;
            return inside ? iz * cols + ix : -1;
        }

        private Vector2 CenterOf(int i) => new(originX + (i % cols + 0.5f) * cell, originZ + (i / cols + 0.5f) * cell);

        public float Clearance(float x, float z)
        {
            int i = CellOf(x, z, out bool inside);
            return inside ? clear[i] : 0f;
        }

        public bool CanStand(Vector3 p, float radius)
        {
            int i = CellOf(p.x, p.z, out bool inside);
            return inside && open[i] && clear[i] >= radius;
        }

        // One walking step; the height stays. A step that cannot be taken is tried along x, then along z, so a body
        // heading at a wall at an angle slides along it. One that cannot stand where it is moves to where it can first.
        public Vector3 Step(Vector3 from, Vector3 to, float radius)
        {
            if (!CanStand(from, radius)) from = PushOut(from, radius);
            var full = new Vector3(to.x, from.y, to.z);
            if (CanStand(full, radius)) return full;
            var alongX = new Vector3(to.x, from.y, from.z);
            if (CanStand(alongX, radius)) return alongX;
            var alongZ = new Vector3(from.x, from.y, to.z);
            return CanStand(alongZ, radius) ? alongZ : from;
        }

        // The nearest place `p` can stand, looking only at cells within `maxSearchM` that connect to it through open cells
        // inside that distance, so a wall's other side (or a room reached only the long way round) is never chosen.
        // Where there is none, `p` stays.
        public Vector3 PushOut(Vector3 p, float radius, float maxSearchM = 5f)
        {
            if (CanStand(p, radius)) return p;
            int reach = Mathf.CeilToInt(maxSearchM / cell) + 1;
            int c = CellOf(p.x, p.z, out bool inside);
            int px = Mathf.FloorToInt((p.x - originX) / cell), pz = Mathf.FloorToInt((p.z - originZ) / cell);
            var here = new Vector2(p.x, p.z);

            // Start from p's own cell, or from the nearest open one when p is in a blocked cell.
            int seed = inside && open[c] ? c : -1;
            float best = float.PositiveInfinity;
            if (seed < 0)
                for (int dz = -reach; dz <= reach; dz++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int j = Index(px + dx, pz + dz);
                        if (j < 0 || !open[j]) continue;
                        float d = Vector2.Distance(CenterOf(j), here);
                        if (d < best && d <= maxSearchM) { best = d; seed = j; }
                    }
            if (seed < 0) return p;

            var seen = new HashSet<int> { seed };
            var queue = new Queue<int>();
            queue.Enqueue(seed);
            int found = -1;
            float foundDist = float.PositiveInfinity;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                float d = Vector2.Distance(CenterOf(i), here);
                if (clear[i] >= radius && d < foundDist) { foundDist = d; found = i; }
                int x = i % cols, z = i / cols;
                Spread(x - 1, z); Spread(x + 1, z); Spread(x, z - 1); Spread(x, z + 1);
            }
            void Spread(int x, int z)
            {
                int j = Index(x, z);
                if (j < 0 || !open[j] || !seen.Add(j)) return;
                if (Vector2.Distance(CenterOf(j), here) > maxSearchM) return;
                queue.Enqueue(j);
            }
            if (found < 0) return p;
            Vector2 at = CenterOf(found);
            return new Vector3(at.x, p.y, at.y);
        }

        private int Index(int ix, int iz) => ix < 0 || iz < 0 || ix >= cols || iz >= rows ? -1 : iz * cols + ix;

        // How far a body of `radius` can go from `origin` along `dir` (horizontal) before it can no longer stand, at most
        // `maxLength`. Zero when it cannot stand at the start.
        public float OpenLength(Vector3 origin, Vector3 dir, float maxLength, float radius)
        {
            Vector3 f = new Vector3(dir.x, 0f, dir.z);
            if (f.sqrMagnitude < 1e-8f) return maxLength;
            f.Normalize();
            if (!CanStand(origin, radius)) return 0f;
            const float step = 0.25f;
            float last = 0f;
            for (int i = 1; i * step <= maxLength; i++)
            {
                if (!CanStand(origin + f * (i * step), radius)) return last;
                last = i * step;
            }
            return CanStand(origin + f * maxLength, radius) ? maxLength : last;
        }

        // Whether a body of `radius` can walk from one point to the other through cells it fits in.
        public bool Reachable(Vector3 from, Vector3 to, float radius)
        {
            int a = CellOf(from.x, from.z, out bool inA), b = CellOf(to.x, to.z, out bool inB);
            if (!inA || !inB || !Fits(a, radius) || !Fits(b, radius)) return false;
            var seen = new bool[open.Length];
            var queue = new Queue<int>();
            seen[a] = true;
            queue.Enqueue(a);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                if (i == b) return true;
                int x = i % cols, z = i / cols;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int j = Index(x + dx, z + dz);
                        if (j < 0 || seen[j] || !Fits(j, radius)) continue;
                        // No cutting a corner between two blocked cells.
                        if (dx != 0 && dz != 0 && (!Fits(Index(x + dx, z), radius) || !Fits(Index(x, z + dz), radius))) continue;
                        seen[j] = true;
                        queue.Enqueue(j);
                    }
            }
            return false;
        }

        private bool Fits(int i, float radius) => i >= 0 && open[i] && clear[i] >= radius;

        // Distance from each open cell to the nearest blocked one (the edge of the grid counts as blocked), exact
        // Euclidean, by the two-pass squared distance transform.
        private static float[] Distances(bool[] open, int cols, int rows, float cellM)
        {
            int w = cols + 2, h = rows + 2;
            const double Far = 1e20;
            var sq = new double[w * h];
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    bool inside = x > 0 && z > 0 && x <= cols && z <= rows;
                    sq[z * w + x] = inside && open[(z - 1) * cols + (x - 1)] ? Far : 0.0;
                }

            int n = Mathf.Max(w, h);
            var f = new double[n]; var d = new double[n]; var v = new int[n]; var zz = new double[n + 1];
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++) f[z] = sq[z * w + x];
                Transform(f, h, d, v, zz);
                for (int z = 0; z < h; z++) sq[z * w + x] = d[z];
            }
            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++) f[x] = sq[z * w + x];
                Transform(f, w, d, v, zz);
                for (int x = 0; x < w; x++) sq[z * w + x] = d[x];
            }

            var result = new float[cols * rows];
            for (int z = 0; z < rows; z++)
                for (int x = 0; x < cols; x++)
                    result[z * cols + x] = open[z * cols + x] ? (float)((Math.Sqrt(sq[(z + 1) * w + x + 1]) - 0.5) * cellM) : 0f;
            return result;
        }

        // Lower envelope of parabolas (Felzenszwalb and Huttenlocher): d[q] = min over p of (q - p)^2 + f[p].
        private static void Transform(double[] f, int n, double[] d, int[] v, double[] z)
        {
            int k = 0;
            v[0] = 0;
            z[0] = double.NegativeInfinity;
            z[1] = double.PositiveInfinity;
            for (int q = 1; q < n; q++)
            {
                double s = Cross(f, q, v[k]);
                while (s <= z[k]) { k--; s = Cross(f, q, v[k]); }
                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = double.PositiveInfinity;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                d[q] = (q - v[k]) * (double)(q - v[k]) + f[v[k]];
            }
        }

        private static double Cross(double[] f, int q, int p) => ((f[q] + (double)q * q) - (f[p] + (double)p * p)) / (2.0 * q - 2.0 * p);
    }
}
