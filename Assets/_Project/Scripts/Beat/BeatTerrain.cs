using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The ground under a body: heights are read from the ground colliders (where a body may stand is BeatWalkGrid's business).
    public static class BeatTerrain
    {
        // The top of the ground under `p`, or `fallback` where there is none.
        public static float Height(Vector3 p, IReadOnlyList<Collider> ground, float fallback)
        {
            var down = new Ray(new Vector3(p.x, 20f, p.z), Vector3.down);
            float top = float.NegativeInfinity;
            for (int i = 0; i < ground.Count; i++)
            {
                Bounds b = ground[i].bounds;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                if (ground[i].Raycast(down, out var hit, 40f) && hit.point.y > top) top = hit.point.y;
            }
            return float.IsNegativeInfinity(top) ? fallback : top;
        }

        // The same, for ground that does not move: `bounds[i]` is the bounds of `ground[i]`, read once by the caller (asking a
        // collider for its bounds is a call into the engine each time, which adds up over thousands of points).
        public static float Height(Vector3 p, IReadOnlyList<Collider> ground, Bounds[] bounds, float fallback)
        {
            var down = new Ray(new Vector3(p.x, 20f, p.z), Vector3.down);
            float top = float.NegativeInfinity;
            for (int i = 0; i < bounds.Length; i++)
            {
                Bounds b = bounds[i];
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                if (ground[i].Raycast(down, out var hit, 40f) && hit.point.y > top) top = hit.point.y;
            }
            return float.IsNegativeInfinity(top) ? fallback : top;
        }

        // Lays a flat shape on the ground: every `unit` vertex goes through `toWorld`, then its height becomes the ground's
        // there plus `lift` (so the shape just clears the ground). Fills `world`.
        public static void Drape(Vector3[] unit, Matrix4x4 toWorld, System.Func<Vector3, float> groundY, float lift, Vector3[] world)
        {
            for (int i = 0; i < unit.Length; i++)
            {
                Vector3 p = toWorld.MultiplyPoint3x4(unit[i]);
                p.y = groundY(p) + lift;
                world[i] = p;
            }
        }
    }
}
