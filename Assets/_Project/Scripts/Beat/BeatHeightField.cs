using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The height of the ground on a grid, read from the ground colliders the first time a grid point is needed and blended
    // between the four points around a position. A telegraph asks for some two thousand heights every frame; this answers
    // each from memory instead of a raycast.
    public sealed class BeatHeightField
    {
        private readonly IReadOnlyList<Collider> ground;
        private readonly Bounds[] bounds;
        private readonly float cell, fallback;
        private readonly Dictionary<long, float> corners = new();

        public BeatHeightField(IReadOnlyList<Collider> ground, float cellM, float fallback)
        {
            this.ground = ground;
            cell = cellM;
            this.fallback = fallback;
            bounds = new Bounds[ground.Count];
            for (int i = 0; i < bounds.Length; i++) bounds[i] = ground[i].bounds;
        }

        public float At(Vector3 p)
        {
            float gx = p.x / cell, gz = p.z / cell;
            int ix = Mathf.FloorToInt(gx), iz = Mathf.FloorToInt(gz);
            float fx = gx - ix, fz = gz - iz;
            float low = Mathf.Lerp(Corner(ix, iz), Corner(ix + 1, iz), fx);
            float high = Mathf.Lerp(Corner(ix, iz + 1), Corner(ix + 1, iz + 1), fx);
            return Mathf.Lerp(low, high, fz);
        }

        // Reads the heights of a rectangle now, so nothing has to be read while the game runs.
        public void Warm(float minX, float maxX, float minZ, float maxZ)
        {
            for (int ix = Mathf.FloorToInt(minX / cell); ix <= Mathf.CeilToInt(maxX / cell); ix++)
                for (int iz = Mathf.FloorToInt(minZ / cell); iz <= Mathf.CeilToInt(maxZ / cell); iz++)
                    Corner(ix, iz);
        }

        private float Corner(int ix, int iz)
        {
            long key = ((long)ix << 32) ^ (uint)iz;
            if (!corners.TryGetValue(key, out float h))
                corners[key] = h = BeatTerrain.Height(new Vector3(ix * cell, 0f, iz * cell), ground, bounds, fallback);
            return h;
        }
    }
}
