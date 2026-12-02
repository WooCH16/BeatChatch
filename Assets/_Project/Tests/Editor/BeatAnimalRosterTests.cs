using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.Tests.Editor
{
    // Every animal is in the battle scene and can fight, be captured and fight beside the player: the five made in Blender.
    public sealed class BeatAnimalRosterTests
    {
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";

        // Only the five made in Blender, weakest first: the roster order is the order of their HP.
        private static readonly string[] Expected = { "rabbit", "boar", "spiritdeer", "wolf", "bear" };

        // Seconds into the slam clip where the blow lands (read from each Blender animation's strike frame).
        private static readonly System.Collections.Generic.Dictionary<string, float> BlowAt = new()
        {
            { "wolf", 0.38f }, { "boar", 0.50f }, { "spiritdeer", 0.36f }, { "bear", 0.93f }, { "rabbit", 0.34f },
        };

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
                // The pack names them Idle, Walk, Death, Idle_HitReact1, Gallop; the Blender animals idle, walk, die, hit, run.
                foreach (var need in new[] { new[] { "Idle", "idle" }, new[] { "Walk", "walk" }, new[] { "Death", "die" },
                             new[] { "Idle_HitReact1", "hit" }, new[] { "Gallop", "run" } })
                    Assert.IsTrue(names.Any(n => need.Contains(n)), $"{def.Id}: none of {string.Join("/", need)} in {string.Join(",", names)}");
                CollectionAssert.Contains(names, def.SlamClip, def.Id + ": slam clip");
                var slam = clips.First(c => c.name == def.SlamClip);
                Assert.Greater(slam.length, def.SlamHitSec, def.Id + ": the hit frame must fall inside the clip");
            }
        }

        [Test]
        public void SlamHit_IsWhereEachAnimalsBlowLands()
        {
            foreach (var (def, _, _) in Roster())
                Assert.AreEqual(BlowAt.TryGetValue(def.Id, out float at) ? at : BeatMonster.SlamLeadSec, def.SlamHitSec, 1e-4f, def.Id);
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

        // The stronger the animal, the more HP: rabbit, boar, deer, wolf, bear.
        [Test]
        public void Hp_RisesAlongTheRoster_EachAnimalMoreThanTheLast()
        {
            var hp = Roster().Select(r => r.def.MaxHp).ToArray();
            for (int i = 1; i < hp.Length; i++)
                Assert.Greater(hp[i], hp[i - 1], $"{Expected[i]} ({hp[i]}) must have more HP than {Expected[i - 1]} ({hp[i - 1]})");
        }

        // A captured animal is drawn at a size that follows the player's: not tiny, and no taller than the player.
        [Test]
        public void Companions_AreAboutAsBigAsThePlayerAllows()
        {
            float factor = controller.FindProperty("companionScale").floatValue;
            foreach (var (def, _, _) in Roster())
            {
                Assert.Greater(def.HeightM, 0f, def.Id + ": its wild height is written by the setup");
                float scale = BeatLogic.CompanionScale(def.Scale, def.HeightM, factor, BeatBattleController.PlayerHeightM);
                float height = def.HeightM * scale / def.Scale;
                Assert.LessOrEqual(height, BeatBattleController.PlayerHeightM + 1e-3f, def.Id + ": taller than the player");
                Assert.GreaterOrEqual(height, BeatBattleController.PlayerHeightM * 0.5f, def.Id + ": still tiny next to the player");
            }
        }

        // The tutorial needs an animal to command, so the rabbit is the one companion every run starts with.
        [Test]
        public void TheRunStartsWithTheRabbitAsItsOnlyCompanion()
        {
            var starters = controller.FindProperty("starterIds");
            Assert.AreEqual(1, starters.arraySize);
            Assert.AreEqual("rabbit", starters.GetArrayElementAtIndex(0).stringValue);
        }

        [Test]
        public void TheRunEndsOnceEveryAnimalIsCaptured()
        {
            Assert.AreEqual(Expected.Length, controller.FindProperty("monstersBeforeFinish").intValue);
        }

        // The dex lists one row per animal; with many of them the rows must squeeze to fit, not run off the screen.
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
