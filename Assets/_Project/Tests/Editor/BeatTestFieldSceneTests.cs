using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.Tests.Editor
{
    // The flat test field (BeatCatch > Beat Melee > Build Test Field): all five animals stand in it, in the roster's order
    // of strength, and the run starts with the rabbit as its one companion.
    public sealed class BeatTestFieldSceneTests
    {
        private const string TestScene = "Assets/_Project/Scenes/Test/BeatTestField.unity";
        private Scene scene;
        private bool opened;
        private SerializedObject controller;
        private Vector3[] sites;

        [OneTimeSetUp]
        public void Open()
        {
            scene = SceneManager.GetSceneByPath(TestScene);
            opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Additive);
            controller = new SerializedObject(scene.GetRootGameObjects()
                .Select(r => r.GetComponentInChildren<BeatBattleController>()).First(c => c != null));
            var list = controller.FindProperty("encounterSites");
            sites = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).vector3Value).ToArray();
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        [Test]
        public void EveryAnimalHasASiteOfItsOwn_ApartFromTheOthers()
        {
            int animals = controller.FindProperty("roster").arraySize;
            Assert.AreEqual(5, animals);
            Assert.AreEqual(animals, sites.Length, "one site per animal");
            for (int i = 0; i < sites.Length; i++)
                for (int j = i + 1; j < sites.Length; j++)
                    Assert.GreaterOrEqual(BeatMonster.DistFlat(sites[i], sites[j]), 8f, $"sites {i} and {j} are too close for two fights");
        }

        [Test]
        public void TheRunStartsWithTheRabbit_AndEndsAfterTheFifthCapture()
        {
            var starters = controller.FindProperty("starterIds");
            Assert.AreEqual(1, starters.arraySize);
            Assert.AreEqual("rabbit", starters.GetArrayElementAtIndex(0).stringValue);
            Assert.AreEqual(5, controller.FindProperty("monstersBeforeFinish").intValue);
        }

        [Test]
        public void TheFieldIsFlat_AndEverySiteIsOnIt()
        {
            var ground = controller.FindProperty("groundColliders");
            Assert.AreEqual(1, ground.arraySize);
            var collider = (Collider)ground.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.IsNotNull(collider);
            Assert.AreEqual(0, controller.FindProperty("blockerColliders").arraySize);
            foreach (var site in sites.Append(controller.FindProperty("playerStart").vector3Value).Append(controller.FindProperty("portal").vector3Value))
                Assert.IsTrue(collider.bounds.Contains(new Vector3(site.x, collider.bounds.center.y, site.z)), $"{site} is off the ground");
        }

        [Test]
        public void TheIslandIsNotInTheTestField()
        {
            Assert.IsNull(scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Island"));
        }
    }
}
