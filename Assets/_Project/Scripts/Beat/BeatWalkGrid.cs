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

        // Whether a body of `radius` centred at `p` overlaps no blocked cell. Judged at the point itself (the distance to each
        // blocked cell's square), not at its cell's centre: with cells smaller than the body, a centre-only test lets a body
        // stand on only the cells that touch corner to corner along a slanted wall, and so freeze against it.
        public bool CanStand(Vector3 p, float radius)
        {
            int ix = Mathf.FloorToInt((p.x - originX) / cell), iz = Mathf.FloorToInt((p.z - originZ) / cell);
            if (ix < 0 || iz < 0 || ix >= cols || iz >= rows || !open[iz * cols + ix]) return false;
            int span = Mathf.CeilToInt(radius / cell);
            float r2 = radius * radius;
            for (int z = iz - span; z <= iz + span; z++)
                for (int x = ix - span; x <= ix + span; x++)
                {
                    if (x >= 0 && z >= 0 && x < cols && z < rows && open[z * cols + x]) continue;
                    float minX = originX + x * cell, minZ = originZ + z * cell;
                    float dx = Mathf.Max(minX - p.x, 0f, p.x - (minX + cell)), dz = Mathf.Max(minZ - p.z, 0f, p.z - (minZ + cell));
                    if (dx * dx + dz * dz < r2) return false;
                }
            return true;
        }

        // Turned from the heading by these angles (each shortened by the cosine, so the body gives up speed as it turns off its
        // way): the slides tried, besides along x and along z, when a step straight on cannot be taken.
        private static readonly float[] SlideAngles = { 30f, -30f, 60f, -60f };

        // One walking step; the height stays. A step that cannot be taken slides: of the moves along x, along z and turned
        // off the heading by up to 60 degrees, the one that goes furthest the way the body was heading, so a body heading at
        // a wall at any angle goes along it. One that cannot stand where it is moves to where it can first.
        public Vector3 Step(Vector3 from, Vector3 to, float radius)
        {
            if (!CanStand(from, radius)) from = PushOut(from, radius);
            var full = new Vector3(to.x, from.y, to.z);
            if (CanStand(full, radius)) return full;

            var move = new Vector3(to.x - from.x, 0f, to.z - from.z);
            Vector3 best = from;
            float bestAhead = 1e-6f;   // a slide that goes nowhere the body was heading is no slide
            void Try(Vector3 offset)
            {
                var candidate = from + offset;
                float ahead = Vector3.Dot(offset, move);
                if (ahead > bestAhead && CanStand(candidate, radius)) { best = candidate; bestAhead = ahead; }
            }
            Try(new Vector3(move.x, 0f, 0f));
            Try(new Vector3(0f, 0f, move.z));
            foreach (float angle in SlideAngles)
                Try(Quaternion.Euler(0f, angle, 0f) * move * Mathf.Cos(angle * Mathf.Deg2Rad));
            return best;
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
                if (d < foundDist && Fits(i, radius)) { foundDist = d; found = i; }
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

        // Whether a body of `radius` can stand at the centre of cell `i` (the same test CanStand makes anywhere else).
        private bool Fits(int i, float radius)
        {
            if (i < 0 || !open[i]) return false;
            Vector2 c = CenterOf(i);
            return CanStand(new Vector3(c.x, 0f, c.y), radius);
        }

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
