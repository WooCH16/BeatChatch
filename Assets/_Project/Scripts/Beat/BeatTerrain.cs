using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Walking on the ground. Heights are read from the ground colliders. Rocks and trees are round obstacles in the XZ
    // plane that a body goes around; `halfWidth` is how far from the road centre (z = 0) a body may walk, so an obstacle
    // with no room beside it (the fence, or another obstacle) is passed on its other side.
    public static class BeatTerrain
    {
        // A round obstacle, or a capsule: the shape of two round ones with the ground between them filled in (the circle
        // grows or shrinks along its axis from one end radius to the other).
        public readonly struct Disc
        {
            public readonly Vector3 Center;
            public readonly float Radius;
            public readonly Vector3 End;       // the other end of a capsule; the same as Center for a plain disc
            public readonly float EndRadius;

            public Disc(Vector3 center, float radius) { Center = center; Radius = radius; End = center; EndRadius = radius; }

            public Disc(Vector3 center, float radius, Vector3 end, float endRadius)
            {
                Center = center;
                Radius = radius;
                End = end;
                EndRadius = endRadius;
            }

            public Vector3 Middle => (Center + End) * 0.5f;
            public float Top => Mathf.Max(Center.z + Radius, End.z + EndRadius);
            public float Bottom => Mathf.Min(Center.z - Radius, End.z - EndRadius);

            // The round part of this obstacle nearest to `p`: itself for a disc, the circle at the closest point of the
            // axis for a capsule. Everything that pushes a body out or turns it works on that circle.
            public Disc Near(Vector3 p)
            {
                Vector3 axis = BeatMonster.Flat(End - Center);
                float length2 = axis.sqrMagnitude;
                if (length2 < 1e-8f) return this;
                float t = Mathf.Clamp01(Vector3.Dot(BeatMonster.Flat(p - Center), axis) / length2);
                return new Disc(Center + axis * t, Mathf.Lerp(Radius, EndRadius, t));
            }

            // How far `p` is outside the obstacle (negative inside it).
            public float Gap(Vector3 p)
            {
                Disc near = Near(p);
                return BeatMonster.DistFlat(p, near.Center) - near.Radius;
            }
        }

        private const float HeadOnLean = 0.1f;    // below this a walker is heading straight at the centre

        // One step from `from` to `to` (horizontal; the height stays). Heading into an obstacle turns the step along its
        // edge, to the side the walker already leans to, so it goes round instead of stopping.
        public static Vector3 Step(Vector3 from, Vector3 to, float bodyRadius, IReadOnlyList<Disc> discs, float halfWidth)
        {
            Vector3 p = to;
            Vector3 move = BeatMonster.Flat(to - from);
            float length = move.magnitude;
            for (int i = 0; i < discs.Count; i++)
            {
                var d = discs[i].Near(p);
                float reach = d.Radius + bodyRadius;
                if (length < 1e-6f || BeatMonster.DistFlat(p, d.Center) >= reach) continue;
                Vector3 outward = BeatMonster.Flat(from - d.Center);
                outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : -move / length;
                if (Vector3.Dot(move, outward) >= 0f) continue;   // already leaving; PushOut below keeps it outside
                var along = new Vector3(-outward.z, 0f, outward.x);
                int side = PassSide(discs, i, d, bodyRadius, halfWidth);
                if (side != 0 && Mathf.Abs(move.x) > 0.3f * length)
                {
                    // Round the open side, the same way all the way: the turn that points down the road when there.
                    along *= -side * Mathf.Sign(move.x);
                }
                else
                {
                    float lean = Vector3.Dot(move, along) / length;
                    if (Mathf.Abs(lean) < HeadOnLean ? along.z * RoadSide(discs[i]) < 0f : lean < 0f) along = -along;
                }
                p = from + along * length;
            }
            p = PushOut(p, bodyRadius, discs, halfWidth);
            p.y = from.y;
            return p;
        }

        // A body found inside an obstacle (spawned, shoved or aiming there) is put on its edge.
        public static Vector3 PushOut(Vector3 p, float bodyRadius, IReadOnlyList<Disc> discs, float halfWidth)
        {
            for (int pass = 0; pass < 8; pass++)   // again for obstacles that stand side by side
                for (int i = 0; i < discs.Count; i++)
                {
                    var d = discs[i].Near(p);
                    float reach = d.Radius + bodyRadius;
                    Vector3 off = BeatMonster.Flat(p - d.Center);
                    float dist = off.magnitude;
                    if (dist >= reach - 1e-4f) continue;
                    Vector3 edge = dist > 1e-5f ? off * (reach / dist) : new Vector3(0f, 0f, RoadSide(discs[i]) * reach);
                    int side = PassSide(discs, i, d, bodyRadius, halfWidth);
                    if (side != 0 && edge.z * side < 0f && Mathf.Abs(d.Center.z) + reach > halfWidth)
                    {
                        float x = Mathf.Clamp(off.x, -reach, reach);
                        edge = new Vector3(x, 0f, side * Mathf.Sqrt(reach * reach - x * x));
                    }
                    p = new Vector3(d.Center.x + edge.x, p.y, d.Center.z + edge.z);
                }
            return p;
        }

        // For a body placed along a fixed lane (a charge): it keeps its place along the lane and bends sideways round the
        // obstacle, so it never jumps and is back on the lane afterwards.
        public static Vector3 Detour(Vector3 p, Vector3 lane, float bodyRadius, IReadOnlyList<Disc> discs, float halfWidth)
        {
            Vector3 forward = BeatMonster.Flat(lane).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            for (int i = 0; i < discs.Count; i++)
            {
                var d = discs[i].Near(p);
                float reach = d.Radius + bodyRadius;
                Vector3 off = BeatMonster.Flat(p - d.Center);
                if (off.magnitude >= reach) continue;
                float along = Vector3.Dot(off, forward);
                float lateral = Vector3.Dot(off, right);
                int open = PassSide(discs, i, d, bodyRadius, halfWidth);
                float toOpen = right.z * (open != 0 ? open : RoadSide(discs[i]));
                float side = lateral >= 0f ? 1f : -1f;
                if ((open != 0 || Mathf.Abs(lateral) < 1e-3f) && Mathf.Abs(toOpen) > 1e-3f) side = Mathf.Sign(toOpen);
                float need = Mathf.Sqrt(Mathf.Max(0f, reach * reach - along * along));
                Vector3 q = d.Center + forward * along + right * (side * need);
                p = new Vector3(q.x, p.y, q.z);
            }
            return p;
        }

        // Obstacles stacked across the road (more apart in z than in x) with less than `passage` between their edges leave a
        // pocket that would trap a walker going down the road. Each such pair becomes one capsule, so what is walled off
        // is the gap between them and nothing beyond it.
        public static List<Disc> Merge(IReadOnlyList<Disc> discs, float passage)
        {
            var joined = new bool[discs.Count];
            var capsules = new List<Disc>();
            for (int i = 0; i < discs.Count; i++)
                for (int j = i + 1; j < discs.Count; j++)
                {
                    Disc a = discs[i], b = discs[j];
                    Vector3 gap = BeatMonster.Flat(b.Center - a.Center);
                    float dist = gap.magnitude;
                    if (Mathf.Abs(gap.z) <= Mathf.Abs(gap.x) || dist - a.Radius - b.Radius >= passage
                        || dist <= Mathf.Abs(a.Radius - b.Radius)) continue;
                    capsules.Add(new Disc(a.Center, a.Radius, b.Center, b.Radius));
                    joined[i] = joined[j] = true;
                }
            var all = new List<Disc>();
            for (int i = 0; i < discs.Count; i++)
                if (!joined[i]) all.Add(discs[i]);
            all.AddRange(capsules);
            return all;
        }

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

        // +1 or -1: the z direction from this obstacle toward the road centre.
        private static int RoadSide(in Disc d) => d.Middle.z > 0f ? -1 : 1;

        // The only z side a body of this size can pass obstacle `i` on: -1 or +1 when the fence or a neighbouring
        // obstacle closes the other one, 0 when both are open (or both closed). `d` is the round part of it nearest the body.
        private static int PassSide(IReadOnlyList<Disc> discs, int i, in Disc d, float bodyRadius, float halfWidth)
        {
            float reach = d.Radius + bodyRadius;
            bool closedUp = discs[i].Top + bodyRadius > halfWidth;
            bool closedDown = discs[i].Bottom - bodyRadius < -halfWidth;
            for (int j = 0; j < discs.Count; j++)
            {
                if (j == i) continue;
                Disc other = discs[j].Near(d.Center);
                Vector3 gap = other.Center - d.Center;
                if (BeatMonster.Flat(gap).magnitude >= reach + other.Radius + bodyRadius) continue;
                if (Mathf.Abs(gap.z) <= Mathf.Abs(gap.x)) continue;
                if (gap.z > 0f) closedUp = true;
                else closedDown = true;
            }
            if (closedUp == closedDown) return 0;
            return closedUp ? -1 : 1;
        }
    }
}
