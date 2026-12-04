using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The ground under a body: heights come from the ground colliders, and a telegraph is laid on them.
    public sealed class BeatTerrainTests
    {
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
