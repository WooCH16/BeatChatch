using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Builds the walkable grid for the island from its colliders. A cell is blocked where there is no ground, where the ground
    // is too steep, or where a blocker (a trunk, a rock, a wall) stands in the band a body occupies above the ground.
    public static class BeatIslandGrid
    {
        public const float SlopeLimitDeg = 40f, BlockBottomM = 0.4f, BlockTopM = 1.5f;
        private const float MarginM = 1f;

        // `ground` gives heights (the highest one wins, as in BeatTerrain.Height); `blockers` are the colliders that block
        // the band 0.4 .. 1.5 m above that height. Cells the start cannot walk to are blocked too.
        public static BeatWalkGrid Bake(IReadOnlyList<Collider> ground, IReadOnlyList<Collider> blockers, Vector3 connectedTo, float cellM = 0.5f)
        {
            var bounds = new Bounds[ground.Count];
            Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity), max = new(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < bounds.Length; i++)
            {
                bounds[i] = ground[i].bounds;
                min = Vector2.Min(min, new Vector2(bounds[i].min.x, bounds[i].min.z));
                max = Vector2.Max(max, new Vector2(bounds[i].max.x, bounds[i].max.z));
            }
            min -= Vector2.one * MarginM;
            max += Vector2.one * MarginM;

            int cols = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / cellM));
            int rows = Mathf.Max(1, Mathf.CeilToInt((max.y - min.y) / cellM));
            var heights = new float[cols * rows];
            for (int iz = 0; iz < rows; iz++)
                for (int ix = 0; ix < cols; ix++)
                    heights[iz * cols + ix] = BeatTerrain.Height(
                        new Vector3(min.x + (ix + 0.5f) * cellM, 0f, min.y + (iz + 0.5f) * cellM), ground, bounds, float.NaN);

            var block = new HashSet<Collider>(blockers);
            var found = new Collider[32];
            // The slope of a cell is the rise across it, from the cell on one side to the cell on the other (two cells apart),
            // so a curb one cell wide (a bridge deck meeting its bank) is stepped over while a bank or a wall is not.
            float maxRise = 2f * cellM * Mathf.Tan(SlopeLimitDeg * Mathf.Deg2Rad);
            float HeightAt(int x, int z) => x < 0 || z < 0 || x >= cols || z >= rows ? float.NaN : heights[z * cols + x];
            Vector3 half = new(cellM * 0.5f, (BlockTopM - BlockBottomM) * 0.5f, cellM * 0.5f);

            bool Blocked(float x, float z)
            {
                int ix = Mathf.FloorToInt((x - min.x) / cellM), iz = Mathf.FloorToInt((z - min.y) / cellM);
                float h = heights[iz * cols + ix];
                if (float.IsNaN(h)) return true;

                // The edge of the ground shows as a missing neighbour, a bank or a wall as too much rise across the cell.
                float left = HeightAt(ix - 1, iz), right = HeightAt(ix + 1, iz), down = HeightAt(ix, iz - 1), up = HeightAt(ix, iz + 1);
                if (float.IsNaN(left) || float.IsNaN(right) || float.IsNaN(down) || float.IsNaN(up)) return true;
                if (Mathf.Abs(right - left) > maxRise || Mathf.Abs(up - down) > maxRise) return true;

                if (block.Count == 0) return false;
                var center = new Vector3(x, h + (BlockBottomM + BlockTopM) * 0.5f, z);
                int n;
                while ((n = Physics.OverlapBoxNonAlloc(center, half, found, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore)) == found.Length)
                    found = new Collider[found.Length * 2];
                for (int i = 0; i < n; i++)
                    if (block.Contains(found[i])) return true;
                return false;
            }

            return BeatWalkGrid.Create(min, max, cellM, Blocked, connectedTo);
        }
    }
}
