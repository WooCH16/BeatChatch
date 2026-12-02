using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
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

        // The attacks each animal has, in the order it repeats them (as set by the user).
        private static readonly System.Collections.Generic.Dictionary<string, BeatMonster.AttackKind[]> AttacksOf = new()
        {
            { "rabbit", new[] { BeatMonster.AttackKind.Fan } },
            { "boar", new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Charge } },
            { "spiritdeer", new[] { BeatMonster.AttackKind.Circle, BeatMonster.AttackKind.Charge } },
            { "wolf", new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Charge, BeatMonster.AttackKind.Circle } },
            { "bear", new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Circle } },
        };

        // The Blender clip each fan and circle attack plays, and the second in it where the blow lands: the clip's
        // hit_frame at 30 fps, as the Blender scripts write it. Only the wolf's howl has no hit_frame (an estimate, from
        // the head's highest point). The deer's stomp has a second hoof strike at frame 30 that the game does not use.
        private static readonly System.Collections.Generic.Dictionary<(string id, BeatMonster.AttackKind kind), (string clip, float at)> Blows = new()
        {
            { ("rabbit", BeatMonster.AttackKind.Fan), ("stomp", 15 / 30f) },
            { ("boar", BeatMonster.AttackKind.Fan), ("gore", 14 / 30f) },
            { ("spiritdeer", BeatMonster.AttackKind.Circle), ("stomp", 16 / 30f) },
            { ("wolf", BeatMonster.AttackKind.Fan), ("bite", 13 / 30f) },
            { ("wolf", BeatMonster.AttackKind.Circle), ("howl", 1.50f) },
            { ("bear", BeatMonster.AttackKind.Fan), ("swipe", 17 / 30f) },
            { ("bear", BeatMonster.AttackKind.Circle), ("slam", 27 / 30f) },
        };

        // A captured animal fights with its own motions: the clip of its melee swing and of its ranged attack (the
        // throw, fling, bolt, blast and boulder made in Blender for the companions).
        private static readonly System.Collections.Generic.Dictionary<string, (string melee, string shot)> CompanionMoves = new()
        {
            { "rabbit", ("stomp", "throw") }, { "boar", ("gore", "dirt_fling") }, { "spiritdeer", ("gore", "antler_bolt") },
            { "wolf", ("bite", "howl_blast") }, { "bear", ("swipe", "boulder_throw") },
        };

        // The frame (at 30 fps, as written in the Blender scripts) where each companion's ranged clip lets the projectile go.
        private static readonly System.Collections.Generic.Dictionary<string, float> ShotReleaseSec = new()
        {
            { "rabbit", 10 / 30f }, { "boar", 17 / 30f }, { "spiritdeer", 16 / 30f }, { "wolf", 15 / 30f }, { "bear", 32 / 30f },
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
        // supply its own clips for them.
        [Test]
        public void EveryAnimal_HasItsClips()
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
            }
        }

        [Test]
        public void EveryAnimal_AttacksInItsOwnRotation()
        {
            foreach (var (def, _, _) in Roster())
                CollectionAssert.AreEqual(AttacksOf[def.Id], def.Attacks.ToArray(), def.Id);
        }

        // Each fan and circle attack plays one of the animal's own clips, with the blow inside it; a charge is the run.
        [Test]
        public void EveryAttack_PlaysItsOwnClip_AndTheBlowLandsInsideIt()
        {
            foreach (var (def, body, _) in Roster())
            {
                var clips = body.GetComponent<Animator>().runtimeAnimatorController.animationClips;
                foreach (var kind in def.Attacks.Where(k => k != BeatMonster.AttackKind.Charge).Distinct())
                {
                    var (clipName, at) = Blows[(def.Id, kind)];
                    Assert.AreEqual(clipName, def.ClipOf(kind), $"{def.Id} {kind}: clip");
                    Assert.AreEqual(at, def.HitSecOf(kind), 1e-4f, $"{def.Id} {kind}: blow");
                    var clip = clips.First(c => c.name == clipName);
                    Assert.Greater(clip.length, def.HitSecOf(kind), $"{def.Id} {kind}: the blow must fall inside the clip");
                    Assert.Greater(def.HitSecOf(kind), 0f, $"{def.Id} {kind}");
                }
            }
        }

        // The Circle state exists in the shared controller, and every animal's override fills the swing, shot, fan and
        // circle states with its own clips (a companion swings with its melee motion and shoots with its ranged one).
        [Test]
        public void Companions_UseTheirAnimalsOwnMotions_AndEveryStateHasAClip()
        {
            foreach (var (def, body, _) in Roster())
            {
                var ovr = (AnimatorOverrideController)body.GetComponent<Animator>().runtimeAnimatorController;
                Assert.IsTrue(((AnimatorController)ovr.runtimeAnimatorController).parameters.Any(p => p.name == "Circle"), "the shared controller has the Circle trigger");
                var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
                ovr.GetOverrides(pairs);
                string To(string from) => pairs.First(p => p.Key.name == from).Value.name;
                Assert.AreEqual(CompanionMoves[def.Id].melee, To("attack-melee-right"), def.Id + ": melee swing");
                Assert.AreEqual(CompanionMoves[def.Id].shot, To("holding-right-shoot"), def.Id + ": ranged shot");
                if (def.Attacks.Contains(BeatMonster.AttackKind.Fan)) Assert.AreEqual(def.ClipOf(BeatMonster.AttackKind.Fan), To("attack-melee-left"), def.Id + ": fan");
                if (def.Attacks.Contains(BeatMonster.AttackKind.Circle)) Assert.AreEqual(def.ClipOf(BeatMonster.AttackKind.Circle), To("attack-kick-right"), def.Id + ": circle");
                Assert.IsTrue(pairs.All(p => p.Value != null), def.Id + ": a state has no clip");
            }
        }

        // A companion's shot (the damage and the tracer) goes out at the release frame of its ranged clip.
        [Test]
        public void CompanionShots_GoOutAtTheirClipsReleaseFrame()
        {
            foreach (var (def, body, _) in Roster())
            {
                Assert.AreEqual(ShotReleaseSec[def.Id], def.CompanionShotHitSec, 1e-3f, def.Id);
                var clip = body.GetComponent<Animator>().runtimeAnimatorController.animationClips
                    .First(c => c.name == CompanionMoves[def.Id].shot);
                Assert.Greater(clip.length, def.CompanionShotHitSec, def.Id + ": the release falls inside the clip");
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

        // The stronger the animal, the more HP: rabbit, boar, deer, wolf, bear.
        [Test]
        public void Hp_RisesAlongTheRoster_EachAnimalMoreThanTheLast()
        {
            var hp = Roster().Select(r => r.def.MaxHp).ToArray();
            for (int i = 1; i < hp.Length; i++)
                Assert.Greater(hp[i], hp[i - 1], $"{Expected[i]} ({hp[i]}) must have more HP than {Expected[i - 1]} ({hp[i - 1]})");
        }

        // A captured animal is drawn at 60% of its wild size, so it stands beside the player and not at its knee;
        // the big ones (deer, bear) may end up taller than the player.
        [Test]
        public void Companions_AreNotTiny_ComparedWithTheirWildSize()
        {
            Assert.GreaterOrEqual(controller.FindProperty("companionScale").floatValue, 0.6f);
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
