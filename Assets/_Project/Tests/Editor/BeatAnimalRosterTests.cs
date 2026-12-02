using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.Tests.Editor
{
    // Every animal of the pack is in the battle scene and can fight, be captured and fight beside the player.
    public sealed class BeatAnimalRosterTests
    {
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";

        // The first five were there before; the rest follow in this order (a fight takes the next animal in the roster).
        private static readonly string[] Expected =
            { "bull", "deer", "stag", "alpaca", "horse", "cow", "donkey", "fox", "wolf", "husky", "shiba" };

        private Scene scene;
        private bool opened;
        private SerializedObject controller;

        [OneTimeSetUp]
        public void Open()
        {
            scene = SceneManager.GetSceneByPath(FieldScene);
            opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Additive);
            controller = new SerializedObject(scene.GetRootGameObjects()
                .Select(r => r.GetComponentInChildren<BeatBattleController>()).First(c => c != null));
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        private (BeatMonsterDef def, BeatCharacter body, BeatMonster ai)[] Roster()
        {
            var roster = controller.FindProperty("roster");
            return Enumerable.Range(0, roster.arraySize).Select(i =>
            {
                var e = roster.GetArrayElementAtIndex(i);
                return ((BeatMonsterDef)e.FindPropertyRelative("def").objectReferenceValue,
                    (BeatCharacter)e.FindPropertyRelative("body").objectReferenceValue,
                    (BeatMonster)e.FindPropertyRelative("ai").objectReferenceValue);
            }).ToArray();
        }

        [Test]
        public void Roster_HasEveryAnimalOnce_InOrder() =>
            CollectionAssert.AreEqual(Expected, Roster().Select(r => r.def.Id).ToArray());

        [Test]
        public void EveryAnimal_HasADexEntryAndStatsThatMakeSense()
        {
            foreach (var (def, _, _) in Roster())
            {
                Assert.IsNotEmpty(def.DisplayName, def.Id);
                Assert.IsNotEmpty(def.Description, def.Id);
                Assert.IsNotEmpty(def.Habitat, def.Id);
                Assert.IsNotEmpty(def.Traits, def.Id);
                Assert.Greater(def.MaxHp, 0, def.Id);
                Assert.Greater(def.Scale, 0f, def.Id);
                Assert.Greater(def.FanRangeM, def.ReachM, def.Id + ": the fan reaches past the circle");
                Assert.Greater(def.CompanionRangedReachM, def.CompanionReachM, def.Id + ": it shoots further than it swings");
            }
        }

        // The battle plays Idle, Walk, the swings, the hit reaction and Death from the shared controller; each animal has to
        // supply its own clips for them, and the slam clip is where the hit frame is put.
        [Test]
        public void EveryAnimal_HasItsClips_AndTheSlamClipForTheHitFrame()
        {
            foreach (var (def, body, _) in Roster())
            {
                var animator = body.GetComponent<Animator>();
                Assert.IsNotNull(animator.runtimeAnimatorController, def.Id + ": no controller");
                var clips = animator.runtimeAnimatorController.animationClips;
                Assert.IsTrue(clips.All(c => c != null), def.Id + ": a state has no clip");
                var names = clips.Select(c => c.name).ToList();
                foreach (var need in new[] { "Idle", "Walk", "Death", "Idle_HitReact1", "Gallop" })
                    CollectionAssert.Contains(names, need, def.Id);
                CollectionAssert.Contains(names, def.SlamClip, def.Id + ": slam clip");
                var slam = clips.First(c => c.name == def.SlamClip);
                Assert.Greater(slam.length, BeatMonster.SlamLeadSec, def.Id + ": the hit frame must fall inside the clip");
            }
        }

        [Test]
        public void EveryAnimal_HasTheComponentsTheBattleNeeds()
        {
            foreach (var (def, body, ai) in Roster())
            {
                Assert.IsNotNull(body, def.Id);
                Assert.IsNotNull(ai, def.Id);
                Assert.AreSame(body.gameObject, ai.gameObject, def.Id);
            }
        }

        [Test]
        public void Starters_AreAmongTheAnimals()
        {
            var ids = Roster().Select(r => r.def.Id).ToList();
            var starters = controller.FindProperty("starterIds");
            for (int i = 0; i < starters.arraySize; i++)
                CollectionAssert.Contains(ids, starters.GetArrayElementAtIndex(i).stringValue);
        }

        // The dex lists one row per animal; with eleven of them the rows must squeeze to fit, not run off the screen.
        [Test]
        public void DexRows_KeepTheirPitch_WhenTheyFit_AndShrinkWhenTheyDoNot()
        {
            Assert.AreEqual(44f, BeatLogic.DexRowPitch(5, 376f), 1e-4f);
            float pitch = BeatLogic.DexRowPitch(11, 376f);
            Assert.LessOrEqual(pitch * 11, 376f + 1e-3f);
            Assert.GreaterOrEqual(pitch, 30f, "still tall enough to click");
        }
    }
}
