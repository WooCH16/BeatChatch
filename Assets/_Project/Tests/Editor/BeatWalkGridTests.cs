using System;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The walkable-cell grid: how far each cell is from the nearest blocked one, and walking, pushing out and lane lengths on it.
    public sealed class BeatWalkGridTests
    {
        private const float Cell = 0.5f, Tol = 0.3f;

        private static BeatWalkGrid Make(Func<float, float, bool> blocked, Vector3? seed = null) =>
            BeatWalkGrid.Create(new Vector2(0f, 0f), new Vector2(20f, 20f), Cell, blocked, seed ?? new Vector3(2f, 0f, 2f));

        // The east half (x >= 10) is blocked.
        private static BeatWalkGrid Wall() => Make((x, z) => x >= 10f);

        // Walks 0.1 m a step from `from` straight at `to` the way the party does, and returns where it ends.
        private static Vector3 Walk(BeatWalkGrid grid, Vector3 from, Vector3 to, float radius, int steps = 200)
        {
            Vector3 p = from;
            for (int i = 0; i < steps; i++) p = grid.Step(p, Vector3.MoveTowards(p, to, 0.1f), radius);
            return p;
        }

        [Test]
        public void Clearance_GrowsAwayFromAWall()
        {
            var grid = Wall();
            Assert.AreEqual(0.25f, grid.Clearance(9.75f, 5f), Tol);
            Assert.AreEqual(4.75f, grid.Clearance(4.75f, 5f), Tol);
            Assert.AreEqual(0f, grid.Clearance(12f, 5f));
            Assert.AreEqual(0f, grid.Clearance(-3f, 5f), "outside the grid is blocked");
        }

        [Test]
        public void CanStand_DependsOnTheBodyRadius()
        {
            var grid = Wall();
            Assert.IsTrue(grid.CanStand(new Vector3(8.5f, 0f, 5f), 1.0f));
            Assert.IsFalse(grid.CanStand(new Vector3(9.5f, 0f, 5f), 1.0f));
            Assert.IsTrue(grid.CanStand(new Vector3(9.5f, 0f, 5f), 0.2f));
        }

        // Standing is judged at the point, not at its cell's centre: with 0.5 m cells a 0.4 m body can stand 0.45 m from a wall.
        [Test]
        public void CanStand_IsJudgedAtThePoint_NotAtTheCellCentre()
        {
            var grid = Wall();
            Assert.IsTrue(grid.CanStand(new Vector3(9.55f, 0f, 5f), 0.4f), "0.45 m from the wall");
            Assert.IsFalse(grid.CanStand(new Vector3(9.7f, 0f, 5f), 0.4f), "0.3 m from the wall");
        }

        // Walls that are not along the grid are staircases of cells. A body that can step somewhere not far off its heading must
        // not freeze (the first Play-mode walk to the first monster froze for 23 s at a river bank like these).
        [TestCase(1.0f, 1.0f)]    // 45 degrees
        [TestCase(0.75f, 1.0f)]   // about 37 degrees
        [TestCase(0.4f, 1.0f)]    // about 22 degrees
        public void Step_NeverFreezesWhileASlideWithinSixtyDegreesExists(float run, float rise)
        {
            // A band 1.5 m wide along (run, rise) through the middle, with the start on one side.
            var n = new Vector2(-rise, run).normalized;
            var grid = Make((x, z) => Mathf.Abs((x - 10f) * n.x + (z - 10f) * n.y) < 0.75f, new Vector3(3f, 0f, 15f));
            const float Len = 0.1f, Radius = 0.4f;
            int frozen = 0, tried = 0;
            Vector3 firstFrozen = default;
            float firstAngle = 0f;
            for (float x = 1f; x < 19f; x += 0.17f)
                for (float z = 1f; z < 19f; z += 0.17f)
                {
                    var from = new Vector3(x, 0f, z);
                    if (!grid.CanStand(from, Radius)) continue;
                    for (int h = 0; h < 16; h++)
                    {
                        float a = h * 22.5f * Mathf.Deg2Rad;
                        var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                        bool canMove = false;
                        foreach (float off in new[] { 0f, 30f, -30f, 60f, -60f })
                        {
                            var cand = from + Quaternion.Euler(0f, off, 0f) * dir * (Len * Mathf.Cos(off * Mathf.Deg2Rad));
                            if (grid.CanStand(cand, Radius)) { canMove = true; break; }
                        }
                        if (!canMove) continue;
                        tried++;
                        if (grid.Step(from, from + dir * Len, Radius) == from)
                        {
                            if (frozen++ == 0) { firstFrozen = from; firstAngle = h * 22.5f; }
                        }
                    }
                }
            Assert.Greater(tried, 10000);
            Assert.AreEqual(0, frozen, $"{frozen} of {tried} pushes froze where a slide existed; first at {firstFrozen} heading {firstAngle} degrees");
        }

        [Test]
        public void Step_HeadOnIntoAWall_Stops()
        {
            var grid = Wall();
            Vector3 end = Walk(grid, new Vector3(8f, 0f, 5f), new Vector3(12f, 0f, 5f), 0.5f);
            Assert.LessOrEqual(end.x, 9.5f);
            Assert.GreaterOrEqual(end.x, 9.2f, "it walks right up to the wall");
            Assert.AreEqual(5f, end.z, 1e-3f);
        }

        [Test]
        public void Step_AtAnAngleIntoAWall_SlidesAlongIt()
        {
            var grid = Wall();
            Vector3 end = Walk(grid, new Vector3(8f, 0f, 5f), new Vector3(10.5f, 0f, 9f), 0.5f);
            Assert.LessOrEqual(end.x, 9.5f);
            Assert.AreEqual(9f, end.z, 0.15f, "it goes on along the wall to its goal");
        }

        [Test]
        public void Step_KeepsTheHeightItWasGiven()
        {
            var grid = Wall();
            Assert.AreEqual(1.5f, grid.Step(new Vector3(5f, 1.5f, 5f), new Vector3(5.1f, 9f, 5f), 0.5f).y);
        }

        [Test]
        public void Step_NeverEndsWhereTheBodyCannotStand()
        {
            // A round rock at (10, 10) and a wall from x = 17 on.
            var grid = Make((x, z) => x >= 17f || (x - 10f) * (x - 10f) + (z - 10f) * (z - 10f) < 9f);
            var rng = new System.Random(7);
            Vector3 p = new Vector3(4f, 0f, 4f);
            for (int i = 0; i < 500; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                p = grid.Step(p, p + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * 0.3f, 0.6f);
                Assert.IsTrue(grid.CanStand(p, 0.6f), $"stood where it cannot at step {i}: {p}");
            }
        }

        [Test]
        public void PushOut_MovesToTheNearestStandableSpot()
        {
            var grid = Wall();
            Vector3 p = grid.PushOut(new Vector3(10.4f, 0f, 5f), 0.5f);
            Assert.IsTrue(grid.CanStand(p, 0.5f));
            Assert.LessOrEqual(p.x, 9.5f);
            Assert.Less(Vector3.Distance(p, new Vector3(10.4f, 0f, 5f)), 1.6f);
            var fine = new Vector3(5f, 0f, 5f);
            Assert.AreEqual(fine, grid.PushOut(fine, 0.5f), "a place it can stand is left alone");
        }

        [Test]
        public void PushOut_DoesNotJumpAcrossAWall()
        {
            // Two walls (x 7..8 and 9..10) leave a 1 m pocket, open only at z >= 15, more than the search away.
            var grid = Make((x, z) => z < 15f && ((x >= 7f && x < 8f) || (x >= 9f && x < 10f)));
            var inTheWall = new Vector3(9.1f, 0f, 5f);
            Vector3 p = grid.PushOut(inTheWall, 0.3f, 3f);
            Assert.AreEqual(inTheWall, p, "no room in its own pocket: it stays rather than land on the far side");
        }

        [Test]
        public void KeepsOnlyCellsConnectedToTheSeed()
        {
            var grid = Make((x, z) => x >= 10f && x < 10.5f);
            Assert.AreEqual(0f, grid.Clearance(15f, 5f), "the far side is cut off from the start");
            Assert.IsFalse(grid.Reachable(new Vector3(2f, 0f, 2f), new Vector3(15f, 0f, 5f), 0.3f));
            Assert.IsTrue(grid.Reachable(new Vector3(2f, 0f, 2f), new Vector3(8f, 0f, 18f), 0.3f));
        }

        [Test]
        public void Create_RejectsABlockedSeed()
        {
            Assert.Throws<ArgumentException>(() => Make((x, z) => x < 5f, new Vector3(2f, 0f, 2f)));
        }

        [Test]
        public void Reachable_NeedsRoomForTheBody()
        {
            // A 2 m doorway (z 9..11) in a wall at x 10..10.5: a thin body fits through, a wide one does not.
            var grid = Make((x, z) => x >= 10f && x < 10.5f && (z < 9f || z >= 11f));
            Assert.IsTrue(grid.Reachable(new Vector3(2f, 0f, 2f), new Vector3(15f, 0f, 10f), 0.3f));
            Assert.IsFalse(grid.Reachable(new Vector3(2f, 0f, 2f), new Vector3(15f, 0f, 10f), 1.5f));
        }

        [Test]
        public void OpenLength_StopsInFrontOfAnObstacle()
        {
            var grid = Wall();
            Assert.AreEqual(4.5f, grid.OpenLength(new Vector3(5f, 0f, 5f), Vector3.right, 20f, 0.5f), 0.5f);
            Assert.AreEqual(3f, grid.OpenLength(new Vector3(5f, 0f, 5f), Vector3.left, 3f, 0.5f), 1e-3f);
        }

        [Test]
        public void OpenLength_ZeroWhenTheStartIsBlocked()
        {
            Assert.AreEqual(0f, Wall().OpenLength(new Vector3(10.5f, 0f, 5f), Vector3.left, 5f, 0.5f));
        }
    }
}
