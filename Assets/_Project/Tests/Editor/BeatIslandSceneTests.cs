using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.Tests.Editor
{
    // The battle scene carries the island: its colliders, the places read from its markers, and room to stand and walk there.
    public sealed class BeatIslandSceneTests
    {
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";
        private Scene scene;
        private bool opened;
        private SerializedObject controller;
        private Transform island;
        private BeatWalkGrid grid;
        private Vector3 start, portal;
        private Vector3[] sites;
        private float biggestBody, bakeMs;

        [OneTimeSetUp]
        public void Open()
        {
            scene = SceneManager.GetSceneByPath(FieldScene);
            opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Additive);
            var roots = scene.GetRootGameObjects();
            controller = new SerializedObject(roots.Select(r => r.GetComponentInChildren<BeatBattleController>()).First(c => c != null));
            island = roots.FirstOrDefault(r => r.name == "Island")?.transform;
            Physics.SyncTransforms();
            if (island == null) return;   // the first test says so; the others would only repeat it

            start = controller.FindProperty("playerStart").vector3Value;
            portal = controller.FindProperty("portal").vector3Value;
            var list = controller.FindProperty("encounterSites");
            sites = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).vector3Value).ToArray();
            var roster = controller.FindProperty("roster");
            biggestBody = Enumerable.Range(0, roster.arraySize)
                .Max(i => ((BeatMonsterDef)roster.GetArrayElementAtIndex(i).FindPropertyRelative("def").objectReferenceValue).BodyRadiusM);

            var timer = System.Diagnostics.Stopwatch.StartNew();
            grid = BeatIslandGrid.Bake(References<Collider>("groundColliders"), References<Collider>("blockerColliders"), start);
            bakeMs = timer.ElapsedMilliseconds;
            TestContext.WriteLine($"ISLE grid baked in {bakeMs:0} ms; sites {sites.Length}; biggest body {biggestBody:0.0} m");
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

        private Transform Find(string name) => island.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        [Test]
        public void TheIslandIsInTheScene_AndTheRoadIsGone()
        {
            Assert.IsNotNull(island, "no Island in the scene (run BeatCatch > Beat Melee > Build Island)");
            Assert.IsNull(scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Road"), "the old road is still there");

            var ground = References<Collider>("groundColliders");
            var blockers = References<Collider>("blockerColliders");
            CollectionAssert.AreEquivalent(new[] { "map_terrain", "prop_bridge_col" }, ground.Select(c => c.name));
            CollectionAssert.AreEquivalent(
                new[] { "prop_camp_col", "prop_giant_tree_col", "prop_ore_col", "prop_rocks_col", "prop_ruins_col", "prop_trees_col" },
                blockers.Select(c => c.name));
            Assert.IsTrue(ground.Concat(blockers).All(c => c is MeshCollider m && m.sharedMesh != null && !m.convex), "mesh colliders with their mesh");
            Assert.IsTrue(blockers.Concat(ground.Where(c => c.name.EndsWith("_col"))).All(c => !c.GetComponent<MeshRenderer>().enabled),
                "collision meshes are not drawn");
            Assert.IsNull(Find("map_water").GetComponent<Collider>(), "the water has no collider");
            Assert.Greater(Find("map_water").GetComponent<MeshFilter>().sharedMesh.uv2.Length, 0, "the mask data in uv2 survived the import");
        }

        [Test]
        public void SpawnsAreReadFromTheMap()
        {
            Assert.AreEqual(Find("Spawn_Player").position.x, start.x, 1e-3f);
            Assert.AreEqual(Find("Spawn_Player").position.z, start.z, 1e-3f);
            Assert.AreEqual(Find("Spawn_Portal").position.x, portal.x, 1e-3f);
            Assert.AreEqual(Find("Spawn_Portal").position.z, portal.z, 1e-3f);

            var markers = island.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("Spawn_") && t.name != "Spawn_Player" && t.name != "Spawn_Portal").Select(t => t.position).ToList();
            Assert.AreEqual(markers.Count, sites.Length, "one site per monster marker");
            foreach (var site in sites)
            {
                float nearest = markers.Min(m => BeatMonster.DistFlat(m, site));
                Assert.LessOrEqual(nearest, 5f, $"site {site} is further than 5 m from every marker");
            }
            for (int i = 1; i < sites.Length; i++)
                Assert.GreaterOrEqual(BeatMonster.DistFlat(start, sites[i]), BeatMonster.DistFlat(start, sites[i - 1]) - 1e-3f, $"site {i} is nearer than site {i - 1}");
        }

        [Test]
        public void SitesFitTheBiggestBody()
        {
            Assert.GreaterOrEqual(biggestBody, 1.5f, "the roster's largest body (the wolf)");
            for (int i = 0; i < sites.Length; i++)
                Assert.IsTrue(grid.CanStand(sites[i], biggestBody), $"site {i} {sites[i]}: clearance {grid.Clearance(sites[i].x, sites[i].z):0.00} m, needs {biggestBody:0.0}");
        }

        // Every animal stands in the field at once, so each needs a site of its own.
        [Test]
        public void EveryAnimalHasASiteOfItsOwn()
        {
            var roster = controller.FindProperty("roster");
            Assert.GreaterOrEqual(sites.Length, roster.arraySize, "fewer sites than animals: some would stand on top of each other");
        }

        // Spawn_Bear holds the bear, Spawn_Boar the boar, Spawn_Wolf the wolf, Spawn_Deer the spirit deer; the rabbit has no
        // marker of its own and stands at a marker nobody else is named for.
        [Test]
        public void EachAnimalStandsAtTheMarkerNamedForIt()
        {
            var names = controller.FindProperty("encounterSiteNames");
            Assert.AreEqual(sites.Length, names.arraySize, "a name for every site (run Build Island)");
            var siteNames = Enumerable.Range(0, names.arraySize).Select(i => names.GetArrayElementAtIndex(i).stringValue).ToArray();
            var roster = controller.FindProperty("roster");
            var ids = Enumerable.Range(0, roster.arraySize)
                .Select(i => ((BeatMonsterDef)roster.GetArrayElementAtIndex(i).FindPropertyRelative("def").objectReferenceValue).Id).ToArray();
            var at = BeatCourse.AssignSites(ids, siteNames);
            for (int i = 0; i < ids.Length; i++)
            {
                var marker = island.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Spawn_" + siteNames[at[i]]);
                Assert.IsNotNull(marker, $"{ids[i]}: no marker for site {siteNames[at[i]]}");
                Assert.LessOrEqual(BeatMonster.DistFlat(marker.position, sites[at[i]]), 5f, $"{ids[i]} at {siteNames[at[i]]}");
                if (ids[i] != "rabbit") StringAssert.EndsWith(siteNames[at[i]].ToLowerInvariant(), ids[i], $"{ids[i]} stands at Spawn_{siteNames[at[i]]}");
            }
            Assert.AreEqual(ids.Length, at.Distinct().Count(), "no two animals share a site");
        }

        [Test]
        public void TheStartAndThePortalHaveRoomForTheParty()
        {
            // The party is the player and animals no bigger than a companion; 1 m covers any of them.
            Assert.IsTrue(grid.CanStand(start, 1f), $"start clearance {grid.Clearance(start.x, start.z):0.00} m");
            Assert.IsTrue(grid.CanStand(portal, 1f), $"portal clearance {grid.Clearance(portal.x, portal.z):0.00} m");
        }

        [Test]
        public void EverySiteAndThePortalAreReachableFromTheStart()
        {
            const float Body = 0.5f;
            for (int i = 0; i < sites.Length; i++)
                Assert.IsTrue(grid.Reachable(start, sites[i], Body), $"site {i} {sites[i]} cannot be walked to from {start}");
            Assert.IsTrue(grid.Reachable(start, portal, Body), "the portal cannot be walked to");
            foreach (var site in sites)
                Assert.IsTrue(grid.Reachable(site, portal, Body), $"the portal cannot be walked to from {site}");
        }

        [Test]
        public void GroundHeightIsReadAtEverySpawn()
        {
            var ground = References<Collider>("groundColliders");
            foreach (var p in sites.Concat(new[] { start, portal }))
            {
                float h = BeatTerrain.Height(p, ground, float.NaN);
                Assert.IsFalse(float.IsNaN(h), $"no ground under {p}");
                Assert.AreEqual(p.y, h, 1.5f, $"the ground under {p}");
            }
        }

        // The telegraph reads its heights from a grid instead of raycasting two thousand times a frame; wherever a body can
        // stand, the grid must agree with the ground it stands for.
        [Test]
        public void HeightField_AgreesWithTheGround_WhereABodyCanWalk()
        {
            var ground = References<Collider>("groundColliders");
            var field = new BeatHeightField(ground, 0.25f, 0.02f);
            var random = new System.Random(7);
            float worst = 0f;
            Vector3 where = default;
            int sampled = 0;
            foreach (var centre in sites.Concat(new[] { start }))
                for (int i = 0; i < 600; i++)
                {
                    var p = new Vector3(centre.x + ((float)random.NextDouble() * 2f - 1f) * 15f, 0f, centre.z + ((float)random.NextDouble() * 2f - 1f) * 15f);
                    if (grid.Clearance(p.x, p.z) < 0.5f) continue;
                    float truth = BeatTerrain.Height(p, ground, float.NaN);
                    float diff = Mathf.Abs(field.At(p) - truth);
                    sampled++;
                    if (diff > worst) { worst = diff; where = p; }
                }
            TestContext.WriteLine($"ISLE height field: {sampled} samples, worst difference {worst:0.000} m at {where}");
            Assert.Greater(sampled, 1000);
            Assert.LessOrEqual(worst, 0.15f, $"worst at {where}");
        }
    }
}
