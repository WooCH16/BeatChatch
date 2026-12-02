using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The telegraph is laid over the ground vertex by vertex, so its pieces must be small enough to follow the bank of
    // the sunken path (under a metre wide).
    public sealed class BeatTelegraphGeometryTests
    {
        private const float LongestEdgeM = 0.85f;

        private static BeatMonsterDef[] Defs()
        {
            var defs = AssetDatabase.FindAssets("t:BeatMonsterDef")
                .Select(g => AssetDatabase.LoadAssetAtPath<BeatMonsterDef>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            Assert.IsNotEmpty(defs);
            return defs;
        }

        // Longest triangle edge of a unit mesh once scaled by (sx, 1, sz).
        private static float Longest(Mesh mesh, float sx, float sz)
        {
            var v = mesh.vertices;
            var t = mesh.triangles;
            float longest = 0f;
            for (int i = 0; i < t.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 d = v[t[i + k]] - v[t[i + (k + 1) % 3]];
                    longest = Mathf.Max(longest, new Vector2(d.x * sx, d.z * sz).magnitude);
                }
            return longest;
        }

        [Test]
        public void EveryShape_IsCutFineEnoughAtTheLargestMonster()
        {
            var defs = Defs();
            float reach = defs.Max(d => d.ReachM), fan = defs.Max(d => d.FanRangeM);
            float width = defs.Max(d => d.ChargeWidthM), length = defs.Max(d => d.ChargeLengthM);
            Assert.LessOrEqual(reach, BeatTelegraphGeometry.LargestReachM, "a monster reaches further than the shapes were cut for");
            Assert.LessOrEqual(fan, BeatTelegraphGeometry.LargestFanM, "a fan reaches further than the shapes were cut for");
            Assert.LessOrEqual(width, BeatTelegraphGeometry.LaneWidthM, "a charge lane is wider than the shapes were cut for");
            Assert.LessOrEqual(length, BeatTelegraphGeometry.LaneLengthM, "a charge lane is longer than the shapes were cut for");
            Assert.LessOrEqual(Longest(BeatTelegraphGeometry.Disc(), reach, reach), LongestEdgeM, "disc");
            Assert.LessOrEqual(Longest(BeatTelegraphGeometry.Ring(), reach, reach), LongestEdgeM, "ring");
            Assert.LessOrEqual(Longest(BeatTelegraphGeometry.Sector(), fan, fan), LongestEdgeM, "fan");
            Assert.LessOrEqual(Longest(BeatTelegraphGeometry.SectorOutline(), fan, fan), LongestEdgeM, "fan outline");
            Assert.LessOrEqual(Longest(BeatTelegraphGeometry.LaneFill(), width, length), LongestEdgeM, "lane");
            Assert.LessOrEqual(Longest(BeatTelegraphGeometry.LaneOutline(), width, length), LongestEdgeM, "lane outline");
        }

        [Test]
        public void Shapes_StayOnTheUnitFootprint()
        {
            Assert.AreEqual(1f, BeatTelegraphGeometry.Disc().bounds.extents.x, 1e-3f, "disc radius 1");
            var lane = BeatTelegraphGeometry.LaneFill().bounds;
            Assert.AreEqual(new Vector3(0f, 0f, 0.5f), lane.center);
            Assert.AreEqual(new Vector3(0.5f, 0f, 0.5f), lane.extents);
            Assert.Greater(BeatTelegraphGeometry.SectorOutline().vertexCount, 0);
        }
    }
}
