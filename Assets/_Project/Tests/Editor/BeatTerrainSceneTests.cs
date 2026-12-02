using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.Tests.Editor
{
    // The battle scene carries the colliders the movement reads.
    public sealed class BeatTerrainSceneTests
    {
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";
        private Scene scene;
        private bool opened;
        private SerializedObject controller;
        private Transform road;

        [OneTimeSetUp]
        public void Open()
        {
            scene = SceneManager.GetSceneByPath(FieldScene);
            opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Additive);
            var roots = scene.GetRootGameObjects();
            controller = new SerializedObject(roots.Select(r => r.GetComponentInChildren<BeatBattleController>()).First(c => c != null));
            road = roots.First(r => r.name == "Road").transform;
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        private T[] References<T>(string field) where T : Object
        {
            var list = controller.FindProperty(field);
            Assert.IsNotNull(list, field);
            return Enumerable.Range(0, list.arraySize).Select(i => (T)list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }

        // The dirt path is sunk below the grass beside it.
        [Test]
        public void GroundColliders_FollowTheSunkenPath()
        {
            var ground = References<Collider>("groundColliders");
            Assert.AreEqual(road.Cast<Transform>().Count(t => t.name.StartsWith("ground_")), ground.Length);
            Assert.AreEqual(-0.36f, BeatTerrain.Height(new Vector3(5f, 0f, 0f), ground, 9f), 0.02f, "path");
            Assert.AreEqual(0.02f, BeatTerrain.Height(new Vector3(5f, 0f, 6f), ground, 9f), 0.02f, "grass");
        }

        // The telegraph reads its heights from a grid instead of raycasting two thousand times a frame; the grid must still
        // follow the sunken path and its bank.
        [Test]
        public void HeightField_AgreesWithTheGround_OnThePathTheBankAndTheGrass()
        {
            var ground = References<Collider>("groundColliders");
            float halfWidth = controller.FindProperty("roadHalfWidthM").floatValue;
            float minX = controller.FindProperty("roadMinX").floatValue, maxX = controller.FindProperty("roadMaxX").floatValue;
            var field = new BeatHeightField(ground, 0.25f, 0.02f);
            Assert.AreEqual(-0.36f, field.At(new Vector3(5f, 0f, 0f)), 0.02f, "path");
            Assert.AreEqual(0.02f, field.At(new Vector3(5f, 0f, 6f)), 0.02f, "grass");
            var random = new System.Random(7);
            float worst = 0f;
            Vector3 where = default;
            for (int i = 0; i < 3000; i++)
            {
                var p = new Vector3(Mathf.Lerp(minX, maxX, (float)random.NextDouble()), 0f, Mathf.Lerp(-halfWidth - 6f, halfWidth + 6f, (float)random.NextDouble()));
                float off = Mathf.Abs(field.At(p) - BeatTerrain.Height(p, ground, 0.02f));
                if (off > worst) { worst = off; where = p; }
            }
            Assert.LessOrEqual(worst, 0.07f, $"off by {worst:F3} m at {where:F1}");
        }

        [Test]
        public void RocksAndTrees_AreObstacles_GrassTuftsAreNot()
        {
            var obstacles = References<CapsuleCollider>("obstacleColliders");
            var wanted = road.Cast<Transform>().Where(t => t.name.StartsWith("rock_") || t.name.StartsWith("tree_")).ToList();
            CollectionAssert.AreEquivalent(wanted, obstacles.Select(c => c.transform));
            foreach (var c in obstacles)
            {
                float world = c.radius * c.transform.lossyScale.x;
                Assert.AreEqual(c.name.StartsWith("rock_") ? 1.3f : 0.3f, world, 0.01f, c.name);
            }
        }

        // Walks the whole road, both ways, on lanes a quarter metre apart, with the player's and the companions' widths, the
        // way the game moves them (Walk, then Settle's push-out). Nobody may get stuck, end up in an obstacle or leave
        // the road.
        [TestCase(0.4f)]
        [TestCase(0.63f)]
        [TestCase(0.82f)]
        public void RealRoad_EveryLaneCanBeWalkedBothWays(float radius)
        {
            float halfWidth = controller.FindProperty("roadHalfWidthM").floatValue;
            float minX = controller.FindProperty("roadMinX").floatValue, maxX = controller.FindProperty("roadMaxX").floatValue;
            var discs = BeatTerrain.Merge(References<CapsuleCollider>("obstacleColliders")
                .Select(c => new BeatTerrain.Disc(c.transform.TransformPoint(c.center), c.radius * c.transform.lossyScale.x)).ToList(),
                BeatBattleController.PassageM);
            Vector3 Clamp(Vector3 p) => BeatMove.ClampToRoad(p, minX, maxX, halfWidth);
            var problems = new System.Collections.Generic.List<string>();
            foreach (float direction in new[] { 1f, -1f })
                for (float z = -halfWidth; z <= halfWidth; z += 0.25f)
                {
                    float startX = direction > 0f ? minX : maxX, endX = direction > 0f ? maxX : minX;
                    Vector3 p = BeatTerrain.PushOut(new Vector3(startX, 0f, z), radius, discs, halfWidth);
                    Vector3 goal = BeatTerrain.PushOut(Clamp(new Vector3(endX, 0f, z)), radius, discs, halfWidth);
                    int steps = 0;
                    float worst = 0f, widest = 0f;
                    while (BeatMonster.DistFlat(p, goal) > 0.15f && steps < 2500)   // 111 m straight is about 1100
                    {
                        steps++;
                        Vector3 next = Vector3.MoveTowards(p, goal, 0.1f);
                        p = Clamp(BeatTerrain.Step(p, Clamp(next), radius, discs, halfWidth));
                        p = Clamp(BeatTerrain.PushOut(p, radius, discs, halfWidth));
                        foreach (var d in discs) worst = Mathf.Max(worst, radius - d.Gap(p));
                        widest = Mathf.Max(widest, Mathf.Abs(p.z));
                    }
                    if (BeatMonster.DistFlat(p, goal) > 0.15f) problems.Add($"stuck: lane z={z:F2} dir={direction} at {p:F2}");
                    else if (worst > 0.05f) problems.Add($"inside by {worst:F2}: lane z={z:F2} dir={direction}");
                    else if (widest > halfWidth + 0.01f) problems.Add($"off the road to {widest:F2}: lane z={z:F2} dir={direction}");
                }
            Assert.IsEmpty(problems, $"{problems.Count} lanes: " + string.Join("; ", problems.Take(8)));
        }

        // Closing the gaps between obstacles must not wall off open ground: every blocked spot of the real road is
        // within BeatTerrainTests.WallM of a rock or tree that really stands there.
        [Test]
        public void RealRoad_BlocksNothingFarFromARockOrTree()
        {
            float halfWidth = controller.FindProperty("roadHalfWidthM").floatValue;
            float minX = controller.FindProperty("roadMinX").floatValue, maxX = controller.FindProperty("roadMaxX").floatValue;
            var real = References<CapsuleCollider>("obstacleColliders")
                .Select(c => new BeatTerrain.Disc(c.transform.TransformPoint(c.center), c.radius * c.transform.lossyScale.x)).ToList();
            var merged = BeatTerrain.Merge(real, BeatBattleController.PassageM);
            float worst = 0f;
            Vector3 where = default;
            for (float x = minX; x <= maxX; x += 0.25f)
                for (float z = -halfWidth; z <= halfWidth; z += 0.25f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!merged.Any(d => d.Gap(p) < 0f)) continue;
                    float away = real.Min(d => BeatMonster.DistFlat(p, d.Center) - d.Radius);
                    if (away > worst) { worst = away; where = p; }
                }
            Assert.LessOrEqual(worst, BeatTerrainTests.WallM, $"blocked {worst:F2} m from the nearest rock or tree, at {where:F1}");
        }

        [Test]
        public void Characters_HaveBodyCapsules_AsWideAsTheirBodies()
        {
            var config = (BeatGameConfig)controller.FindProperty("config").objectReferenceValue;
            var player = (BeatCharacter)controller.FindProperty("playerBody").objectReferenceValue;
            Assert.IsTrue(player.TryGetComponent<CapsuleCollider>(out var p), "player");
            Assert.IsTrue(p.isTrigger);
            Assert.AreEqual(config.PlayerBodyRadiusM, p.radius * player.transform.lossyScale.x, 0.01f);
            var roster = controller.FindProperty("roster");
            for (int i = 0; i < roster.arraySize; i++)
            {
                var def = (BeatMonsterDef)roster.GetArrayElementAtIndex(i).FindPropertyRelative("def").objectReferenceValue;
                var body = (BeatCharacter)roster.GetArrayElementAtIndex(i).FindPropertyRelative("body").objectReferenceValue;
                Assert.IsTrue(body.TryGetComponent<CapsuleCollider>(out var c), def.Id);
                Assert.IsTrue(c.isTrigger, def.Id);
                // The body is scaled to the monster's size when the fight starts.
                Assert.AreEqual(def.BodyRadiusM, c.radius * def.Scale, 0.01f, def.Id);
            }
        }
    }
}
