using System.Collections.Generic;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Walking on the ground: heights come from the ground colliders, rocks and trees are round obstacles to go around.
    public sealed class BeatTerrainTests
    {
        private const float Body = 0.5f, HalfWidth = 10f;

        private static List<BeatTerrain.Disc> One(float x, float z, float radius) =>
            new() { new BeatTerrain.Disc(new Vector3(x, 0f, z), radius) };

        // Walks 0.1 m a step from `from` straight at `to`, as the companions do; returns the steps taken.
        private static int Walk(Vector3 from, Vector3 to, List<BeatTerrain.Disc> discs, out float highestZ)
        {
            Vector3 p = from;
            highestZ = p.z;
            for (int i = 0; i < 400; i++)
            {
                p = BeatTerrain.Step(p, Vector3.MoveTowards(p, to, 0.1f), Body, discs, HalfWidth);
                highestZ = Mathf.Max(highestZ, p.z);
                foreach (var d in discs)
                    Assert.GreaterOrEqual(BeatMonster.DistFlat(p, d.Center), d.Radius + Body - 1e-3f, $"inside the obstacle at step {i}");
                if (BeatMonster.DistFlat(p, to) < 0.05f) return i;
            }
            Assert.Fail($"never arrived, stopped at {p}");
            return 0;
        }

        [Test]
        public void Step_ClearOfEverything_IsUnchanged()
        {
            var to = new Vector3(1f, -0.36f, 0f);
            Assert.AreEqual(to, BeatTerrain.Step(new Vector3(0.9f, -0.36f, 0f), to, Body, One(5f, 5f, 1f), HalfWidth));
        }

        [TestCase(3f)]     // straight at an obstacle's centre, off the road centre
        [TestCase(0f)]     // and on the road centre, where neither side is nearer it
        public void Step_HeadOn_GoesAroundAndArrives(float z)
        {
            int steps = Walk(new Vector3(-5f, 0f, z), new Vector3(5f, 0f, z), One(0f, z, 1f), out _);
            Assert.Less(steps, 160, "about the 100 steps of the straight line plus the half circle");
        }

        // Between an obstacle and the fence there is no way through: the walker takes the inner side.
        [Test]
        public void Step_ObstacleByTheFence_PassesOnTheRoadSide()
        {
            Walk(new Vector3(-5f, 0f, 9.6f), new Vector3(5f, 0f, 9.6f), One(0f, 9f, 1.3f), out float highest);
            Assert.LessOrEqual(highest, 9.6f + 1e-3f);
        }

        [Test]
        public void Step_TwoObstaclesSideBySide_AreBothAvoided()
        {
            var discs = One(0f, 2f, 1f);
            discs.Add(new BeatTerrain.Disc(new Vector3(0f, 0f, 4.5f), 1f));
            Walk(new Vector3(-6f, 0f, 3f), new Vector3(6f, 0f, 3f), discs, out _);
        }

        [Test]
        public void Step_KeepsTheHeightItStartedAt()
        {
            var p = BeatTerrain.Step(new Vector3(-1.6f, -0.36f, 0f), new Vector3(-1.4f, 0f, 0f), Body, One(0f, 0f, 1f), HalfWidth);
            Assert.AreEqual(-0.36f, p.y, 1e-5f);
        }

        [Test]
        public void PushOut_MovesABodyToTheEdge_AndLeavesAClearOneAlone()
        {
            var discs = One(0f, 3f, 1f);
            var p = BeatTerrain.PushOut(new Vector3(0.5f, 0f, 3f), Body, discs, HalfWidth);
            Assert.AreEqual(1.5f, BeatMonster.DistFlat(p, new Vector3(0f, 0f, 3f)), 1e-4f);
            Assert.Greater(p.x, 0f);
            var clear = new Vector3(4f, 0f, 3f);
            Assert.AreEqual(clear, BeatTerrain.PushOut(clear, Body, discs, HalfWidth));
        }

        [Test]
        public void PushOut_ByTheFence_NeverPushesIntoIt()
        {
            var p = BeatTerrain.PushOut(new Vector3(0.2f, 0f, 9.8f), Body, One(0f, 9f, 1.3f), HalfWidth);
            Assert.Less(p.z, 9f);
            Assert.GreaterOrEqual(BeatMonster.DistFlat(p, new Vector3(0f, 0f, 9f)), 1.8f - 1e-3f);
        }

        // A charge runs along a fixed lane; the drawn position bends round the obstacle without jumping.
        [Test]
        public void Detour_BendsALaneAroundAnObstacle_WithoutJumps()
        {
            var discs = One(0f, 0.1f, 1f);
            Vector3 previous = new(-3f, 0f, 0f);
            for (float x = -3f; x <= 3f; x += 0.05f)
            {
                var p = BeatTerrain.Detour(new Vector3(x, 0f, 0f), Vector3.right, Body, discs, HalfWidth);
                Assert.GreaterOrEqual(BeatMonster.DistFlat(p, discs[0].Center), 1.5f - 1e-3f, $"x={x}");
                Assert.Less(BeatMonster.DistFlat(p, previous), 0.45f, $"jumped at x={x}");
                Assert.AreEqual(x, p.x, 1e-3f, "keeps its place along the lane");
                previous = p;
            }
            Assert.AreEqual(0f, previous.z, 1e-4f, "back on the lane");
        }

        private static bool Blocked(Vector3 p, IReadOnlyList<BeatTerrain.Disc> discs)
        {
            foreach (var d in discs)
                if (d.Gap(p) < 0f) return true;
            return false;
        }

        // How far `p` is from the nearest edge of the obstacles that really stand there (0 inside one).
        private static float FromTheObstacles(Vector3 p, IReadOnlyList<BeatTerrain.Disc> real)
        {
            float nearest = float.MaxValue;
            foreach (var d in real) nearest = Mathf.Min(nearest, BeatMonster.DistFlat(p, d.Center) - d.Radius);
            return Mathf.Max(0f, nearest);
        }

        // The widest an obstacle's invisible part may reach: half the gap it closes, and a little.
        public const float WallM = 1.1f;

        // Two obstacles stacked across the road with too little room between them make a pocket a walker cannot leave,
        // so they become one capsule. What is walled off must stay in the gap: nothing may block ground that is far from both.
        // Obstacles side by side along the road, or far apart, stay as they are.
        [Test]
        public void Merge_ClosesTheGapBetweenObstaclesStackedAcrossTheRoad_AndNothingBeyondIt()
        {
            var rock = new BeatTerrain.Disc(new Vector3(0f, 0f, 0f), 1.3f);
            var tree = new BeatTerrain.Disc(new Vector3(0.6f, 0f, 3.2f), 0.3f);   // a 1.66 m gap
            var real = new List<BeatTerrain.Disc> { rock, tree };
            var merged = BeatTerrain.Merge(real, 1.7f);
            Assert.AreEqual(1, merged.Count, "the pair is one obstacle");
            Vector3 along = BeatMonster.Flat(tree.Center - rock.Center).normalized;
            Assert.IsTrue(Blocked(rock.Center + along * (1.3f + 0.83f), merged), "the middle of the gap is closed");
            for (float x = -5f; x <= 5f; x += 0.1f)
                for (float z = -4f; z <= 7f; z += 0.1f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (Blocked(p, merged)) Assert.LessOrEqual(FromTheObstacles(p, real), WallM, $"walled off {p}");
                }
            var a = new BeatTerrain.Disc(new Vector3(0f, 0f, 0f), 0.3f);
            Assert.AreEqual(2, BeatTerrain.Merge(new List<BeatTerrain.Disc> { a, new(new Vector3(1.2f, 0f, 0.8f), 0.3f) }, 1.7f).Count,
                "side by side along the road");
            Assert.AreEqual(2, BeatTerrain.Merge(new List<BeatTerrain.Disc> { a, new(new Vector3(0f, 0f, 2.5f), 0.3f) }, 1.7f).Count,
                "room to pass between");
        }

        // A capsule is the circle at the closest point of its axis, growing or shrinking from one end to the other.
        [Test]
        public void Capsule_NearestCircleSlidesAlongTheAxis()
        {
            var capsule = new BeatTerrain.Disc(new Vector3(0f, 0f, 0f), 1f, new Vector3(0f, 0f, 4f), 0.5f);
            var behind = capsule.Near(new Vector3(3f, 0f, -2f));
            Assert.AreEqual(0f, behind.Center.z, 1e-4f);
            Assert.AreEqual(1f, behind.Radius, 1e-4f);
            var beyond = capsule.Near(new Vector3(3f, 0f, 6f));
            Assert.AreEqual(4f, beyond.Center.z, 1e-4f);
            Assert.AreEqual(0.5f, beyond.Radius, 1e-4f);
            var side = capsule.Near(new Vector3(3f, 0f, 2f));
            Assert.AreEqual(2f, side.Center.z, 1e-4f);
            Assert.AreEqual(0.75f, side.Radius, 1e-4f);
            Assert.AreEqual(2.25f, capsule.Gap(new Vector3(3f, 0f, 2f)), 1e-4f);
            Assert.Less(capsule.Gap(new Vector3(0.3f, 0f, 2f)), 0f, "inside the part between the ends");
            var plain = new BeatTerrain.Disc(new Vector3(1f, 0f, 1f), 0.5f);
            Assert.AreEqual(plain.Center, plain.Near(new Vector3(9f, 0f, 9f)).Center, "a disc is its own nearest circle");
        }

        // A telegraph is flat shapes laid on whatever ground is under them, a sunken path included.
        [Test]
        public void Drape_PutsEveryVertexOnTheGroundAtTheLift()
        {
            var unit = new[] { Vector3.zero, new Vector3(1f, 0f, 0f), new Vector3(0.5f, 0f, 1f) };
            var world = new Vector3[unit.Length];
            var toWorld = Matrix4x4.TRS(new Vector3(10f, 5f, 20f), Quaternion.Euler(0f, 90f, 0f), new Vector3(2f, 1f, 3f));
            float Ground(Vector3 p) => p.x > 11f ? 1f : -0.36f;
            BeatTerrain.Drape(unit, toWorld, Ground, 0.03f, world);
            for (int i = 0; i < unit.Length; i++)
            {
                Vector3 flat = toWorld.MultiplyPoint3x4(unit[i]);
                Assert.AreEqual(flat.x, world[i].x, 1e-4f, $"x {i}");
                Assert.AreEqual(flat.z, world[i].z, 1e-4f, $"z {i}");
                Assert.AreEqual(Ground(flat) + 0.03f, world[i].y, 1e-4f, $"y {i}");
            }
            Assert.AreEqual(1.03f, world[2].y, 1e-4f, "the vertex over the high ground");
        }

        [Test]
        public void Height_IsTheTopmostGround_OrTheFallbackOffTheGround()
        {
            var low = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var high = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                low.transform.position = new Vector3(500f, -1f, 500f);
                low.transform.localScale = new Vector3(10f, 1f, 10f);    // top at -0.5
                high.transform.position = new Vector3(503f, -0.5f, 500f);
                high.transform.localScale = new Vector3(2f, 1.4f, 2f);   // top at 0.2
                Physics.SyncTransforms();
                var ground = new[] { low.GetComponent<Collider>(), high.GetComponent<Collider>() };
                Assert.AreEqual(-0.5f, BeatTerrain.Height(new Vector3(498f, 3f, 500f), ground, 7f), 1e-4f);
                Assert.AreEqual(0.2f, BeatTerrain.Height(new Vector3(503f, 0f, 500f), ground, 7f), 1e-4f);
                Assert.AreEqual(7f, BeatTerrain.Height(new Vector3(600f, 0f, 500f), ground, 7f), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(low);
                Object.DestroyImmediate(high);
            }
        }
    }
}
