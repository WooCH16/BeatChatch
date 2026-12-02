using System.Collections.Generic;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Baking the walkable grid from real colliders: ground that is there and not too steep, minus what stands in the way.
    public sealed class BeatIslandGridTests
    {
        private readonly List<GameObject> made = new();
        private readonly List<Collider> ground = new(), blockers = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in made) if (go) Object.DestroyImmediate(go);
            made.Clear();
            ground.Clear();
            blockers.Clear();
        }

        private BoxCollider Box(string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            made.Add(go);
            go.transform.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        // 40 x 40 m of flat ground, top at y = 0.
        private void FlatGround() => ground.Add(Box("flat", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f)));

        // A ramp whose top surface starts at `start` (on the ground) and rises along +x at `angleDeg` for `length` metres.
        private BoxCollider Ramp(Vector3 start, float angleDeg, float length, float width)
        {
            const float thickness = 0.2f;
            var rot = Quaternion.Euler(0f, 0f, angleDeg);
            Vector3 center = start + rot * Vector3.right * (length * 0.5f) - rot * Vector3.up * (thickness * 0.5f);
            var ramp = Box("ramp", center, new Vector3(length, thickness, width), rot);
            ground.Add(ramp);
            return ramp;
        }

        private BeatWalkGrid Bake()
        {
            Physics.SyncTransforms();
            return BeatIslandGrid.Bake(ground, blockers, new Vector3(0f, 0f, 0f));
        }

        [Test]
        public void FlatGround_IsWalkableUpToItsEdge_NotBeyond()
        {
            FlatGround();
            var grid = Bake();
            Assert.Greater(grid.Clearance(0f, 0f), 5f);
            Assert.AreEqual(0f, grid.Clearance(19.75f, 0f), "the rim has no ground beyond it");
            Assert.AreEqual(0f, grid.Clearance(25f, 0f), "off the ground");
        }

        [Test]
        public void SteepBank_IsBlocked_GentleSlopeIsNot()
        {
            FlatGround();
            Ramp(new Vector3(5f, 0f, -10f), 20f, 6f, 4f);   // gentle, at z = -10
            Ramp(new Vector3(5f, 0f, 10f), 45f, 6f, 4f);    // steep, at z = +10
            var grid = Bake();
            Assert.Greater(grid.Clearance(7f, -10f), 0f, "a 20 degree slope is walkable");
            Assert.AreEqual(0f, grid.Clearance(7f, 10f), "a 45 degree slope is not");
        }

        [Test]
        public void ALedgeOfHalfAMetre_IsSteppedOver_ACliffIsNot()
        {
            FlatGround();
            // Two raised plates with straight edges: a 0.5 m curb (like where a bridge deck meets its bank) and a 2 m cliff.
            ground.Add(Box("curb", new Vector3(8f, 0.25f, -12f), new Vector3(6f, 0.5f, 6f)));
            ground.Add(Box("cliff", new Vector3(8f, 1f, 12f), new Vector3(6f, 2f, 6f)));
            var grid = Bake();
            Assert.Greater(grid.Clearance(8f, -12f), 0f, "a 0.5 m step is walked up");
            Assert.AreEqual(0f, grid.Clearance(8f, 12f), "a 2 m wall is not");
        }

        [Test]
        public void ATrunkInTheSlab_Blocks_ACrownAboveDoesNot()
        {
            FlatGround();
            blockers.Add(Box("trunk", new Vector3(-5f, 1.5f, -5f), new Vector3(0.6f, 3f, 0.6f)));
            blockers.Add(Box("crown", new Vector3(-5f, 2.25f, 5f), new Vector3(3f, 0.5f, 3f)));   // 2.0 .. 2.5 m up
            var grid = Bake();
            Assert.AreEqual(0f, grid.Clearance(-5f, -5f), "the trunk is in the way");
            Assert.Greater(grid.Clearance(-5f, 5f), 0f, "a body walks under a crown that starts above the slab");
        }

        [Test]
        public void ADeckThatIsGround_IsWalkable()
        {
            FlatGround();
            // A 20 degree ramp up to a deck whose top is 0.85 m above the flat ground; only ground, no blocker.
            Ramp(new Vector3(-16f, 0f, 12f), 20f, 2.5f, 3f);
            float rise = 2.5f * Mathf.Sin(20f * Mathf.Deg2Rad), rampEndX = -16f + 2.5f * Mathf.Cos(20f * Mathf.Deg2Rad), deckEndX = -8f;
            ground.Add(Box("deck", new Vector3((rampEndX + deckEndX) * 0.5f, rise - 0.1f, 12f), new Vector3(deckEndX - rampEndX, 0.2f, 3f)));
            var grid = Bake();
            Assert.Greater(grid.Clearance(-11f, 12f), 0f, "the deck is ground to walk on");
            Assert.IsTrue(grid.Reachable(new Vector3(0f, 0f, 0f), new Vector3(-11f, 0f, 12f), 0.5f), "and it is reached by the ramp");
        }

        [Test]
        public void AnIsolatedPocket_IsDroppedByConnectivity()
        {
            FlatGround();
            // Four tall walls round a 4 x 4 m yard at (-8, -8); the start is outside.
            blockers.Add(Box("n", new Vector3(-8f, 1.5f, -5.5f), new Vector3(7f, 3f, 1f)));
            blockers.Add(Box("s", new Vector3(-8f, 1.5f, -10.5f), new Vector3(7f, 3f, 1f)));
            blockers.Add(Box("e", new Vector3(-5.5f, 1.5f, -8f), new Vector3(1f, 3f, 4f)));
            blockers.Add(Box("w", new Vector3(-10.5f, 1.5f, -8f), new Vector3(1f, 3f, 4f)));
            var grid = Bake();
            Assert.AreEqual(0f, grid.Clearance(-8f, -8f), "the yard cannot be walked to from the start");
            Assert.Greater(grid.Clearance(0f, 0f), 0f);
        }
    }
}
