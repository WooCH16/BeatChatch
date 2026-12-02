using System.Collections.Generic;
using System.Linq;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The player is the archer: its own override of the shared character controller, with its own clips.
    public sealed class BeatArcherAssetTests
    {
        private const string Glb = "Assets/_Project/Art/Player/Archer/archer.glb";
        private const string Controller = "Assets/_Project/Animations/Controllers/Archer.overrideController";
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";

        // Shared-controller clip -> the archer's clip. The ball throw plays the Attack state.
        private static readonly Dictionary<string, string> Expected = new()
        {
            { "idle", "idle" }, { "walk", "walk" }, { "attack-melee-right", "throw" }, { "attack-melee-left", "idle" },
            { "holding-right-shoot", "shoot" }, { "fall", "hit" }, { "die", "die" }, { "sprint", "idle" },
            { "attack-kick-right", "idle" },   // the Circle state: a monster's wide attack, never played by the player
        };

        private static AnimatorOverrideController Load()
        {
            var ovr = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Controller);
            Assert.IsNotNull(ovr, Controller);
            return ovr;
        }

        [Test]
        public void Controller_PutsAnArcherClipInEverySharedState()
        {
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            Load().GetOverrides(pairs);
            Assert.AreEqual(Expected.Count, pairs.Count);
            foreach (var pair in pairs)
            {
                Assert.IsNotNull(pair.Value, $"no clip for '{pair.Key.name}'");
                Assert.AreEqual(Expected[pair.Key.name], pair.Value.name, pair.Key.name);
                Assert.AreEqual(Glb, AssetDatabase.GetAssetPath(pair.Value));
            }
        }

        [Test]
        public void ShotLeavesTheBow_AtTheReleaseFrame_InsideTheShootClip()
        {
            var shoot = Load().animationClips.FirstOrDefault(c => c.name == "shoot");
            Assert.IsNotNull(shoot);
            Assert.AreEqual(0.4f, BeatBattleController.PlayerShotHitSec, 1e-4f);   // frame 12 at 30 fps
            Assert.Greater(shoot.length, BeatBattleController.PlayerShotHitSec);
        }

        // The imported clips loop, so a death must be held before it wraps back to the standing first frame. The body is
        // ticked before the Animator each frame, as in the game.
        [Test]
        public void Death_LeavesHerDown_AndAResetStandsHerUpAgain()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
            try
            {
                if (!go.TryGetComponent<Animator>(out var animator)) animator = go.AddComponent<Animator>();
                animator.runtimeAnimatorController = Load();
                var body = go.AddComponent<BeatCharacter>();
                var head = go.GetComponentsInChildren<Transform>().First(t => t.name == "head");
                void Run(int frames)
                {
                    for (int i = 0; i < frames; i++) { body.Tick(1f / 60f); animator.Update(1f / 60f); }
                }
                animator.Update(0f);
                Run(10);
                body.Play("Death");
                Run(240);
                Assert.Less(head.position.y, 0.5f, "lying after the death clip");
                body.ResetPose();
                Run(30);
                Assert.Greater(head.position.y, 1.3f, "standing again");
                Assert.AreEqual(1f, animator.speed, "animating again");
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static void WithArcher(System.Action<GameObject, BeatCharacter> check)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
            try
            {
                if (!go.TryGetComponent<Animator>(out var animator)) animator = go.AddComponent<Animator>();
                animator.runtimeAnimatorController = Load();
                check(go, go.AddComponent<BeatCharacter>());
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static AnimationClip Clip(string name) => Load().animationClips.First(c => c.name == name);

        private static Transform Bone(GameObject go, string name) =>
            go.GetComponentsInChildren<Transform>().First(t => t.name == name);

        // When she dies she lies on the ground along her whole length, not hovering above it on the tip of her ponytail.
        [Test]
        public void DeathClip_LiesOnTheGround() => WithArcher((go, _) =>
        {
            var die = Clip("die");
            die.SampleAnimation(go, die.length);
            var skin = go.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First();
            var baked = new Mesh();
            skin.BakeMesh(baked, false);
            var weights = skin.sharedMesh.boneWeights;
            var verts = baked.vertices;
            Assert.AreEqual(weights.Length, verts.Length);
            var matrix = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            var lowest = new Dictionary<string, float>();
            for (int i = 0; i < verts.Length; i++)
            {
                string part = skin.bones[weights[i].boneIndex0].name;
                float y = matrix.MultiplyPoint3x4(verts[i]).y;
                lowest[part] = lowest.TryGetValue(part, out var low) ? Mathf.Min(low, y) : y;
            }
            Object.DestroyImmediate(baked);
            lowest.Remove("ponytail");
            float floor = lowest.Values.Min();
            Assert.AreEqual(0f, floor, 0.02f, "her body rests on the ground (the model is at ground level)");
            foreach (var part in new[] { "head", "chest", "spine", "hips", "thigh.L", "thigh.R", "shin.L", "shin.R", "foot.L", "foot.R" })
                Assert.Less(lowest[part] - floor, 0.10f, $"{part} hovers {lowest[part] - floor:F2} m above the ground");
        });

        // A foot on the floor must move back as fast as the body walks forward, or it slides.
        [Test]
        public void WalkClip_PlantedFootMovesAtTheWalkSpeed() => WithArcher((go, _) =>
        {
            var walk = Clip("walk");
            int steps = Mathf.RoundToInt(walk.length * 240f);
            float dt = walk.length / steps;
            const float walkMps = BeatMove.WalkClipMps;
            foreach (var name in new[] { "foot.L", "foot.R" })
            {
                var foot = Bone(go, name);
                var p = new Vector3[steps + 1];
                for (int i = 0; i <= steps; i++) { walk.SampleAnimation(go, i * dt); p[i] = foot.position; }
                float floor = p.Min(v => v.y);
                var speeds = new List<float>();
                for (int i = 0; i < steps; i++)
                    if (p[i].y < floor + 0.01f && p[i + 1].y < floor + 0.01f) speeds.Add((p[i].z - p[i + 1].z) / dt);
                speeds.Sort();
                Assert.Greater(speeds.Count, steps / 6, name + " is on the floor for a real part of the cycle");
                Assert.AreEqual(walkMps, speeds[speeds.Count / 10], walkMps * 0.15f, name + " slowest planted speed");
                Assert.AreEqual(walkMps, speeds[speeds.Count * 9 / 10], walkMps * 0.15f, name + " fastest planted speed");
            }
        });

        // The ball must not leave before the arm has swung, and it starts where the hand is.
        [Test]
        public void Throw_TheBallLeavesTheHand_WhenTheArmHasSwung() => WithArcher((go, _) =>
        {
            var clip = Clip("throw");
            float at = BeatBattleController.BallReleaseSec;
            Assert.Greater(at, 0f);
            Assert.Less(at, clip.length);
            var hand = Bone(go, "hand.R");
            clip.SampleAnimation(go, at - 0.1f);
            float woundUp = hand.position.z;
            clip.SampleAnimation(go, at);
            Assert.Greater(hand.position.z, woundUp + 0.3f, "the arm has come forward");
            Assert.Less(Vector3.Distance(hand.position, BeatBattleController.BallHandOffset), 0.15f, hand.position.ToString("F3"));
        });

        // A hit nudges the drawn model only: the body transform is the gameplay position.
        [Test]
        public void Flinch_NudgesTheModel_NotTheBody_AndSettlesBack() => WithArcher((go, body) =>
        {
            go.transform.SetPositionAndRotation(new Vector3(3f, 0f, 2f), Quaternion.Euler(0f, 90f, 0f));
            var model = go.transform.GetChild(0);
            Vector3 rest = model.localPosition, restWorld = model.position;
            body.Flinch(Vector3.right, 0.12f);
            body.Tick(0.06f);
            Assert.AreEqual(new Vector3(3f, 0f, 2f), go.transform.position);
            float pushed = model.position.x - restWorld.x;
            Assert.Greater(pushed, 0.05f, "pushed away from the blow");
            Assert.Less(pushed, 0.2f, "only slightly");
            Assert.AreEqual(0f, model.position.y - restWorld.y, 1e-4f);
            for (int i = 0; i < 30; i++) body.Tick(1f / 60f);
            Assert.Less(Vector3.Distance(rest, model.localPosition), 1e-5f, "back in place");
        });

        [Test]
        public void ResetPose_ClearsAFlinch() => WithArcher((go, body) =>
        {
            var model = go.transform.GetChild(0);
            Vector3 rest = model.localPosition;
            body.Flinch(Vector3.back, 0.12f);
            body.Tick(0.06f);
            Assert.Greater(Vector3.Distance(rest, model.localPosition), 0.05f);
            body.ResetPose();
            Assert.Less(Vector3.Distance(rest, model.localPosition), 1e-5f);
        });

        [Test]
        public void FieldScene_UsesTheArcher() =>
            CollectionAssert.Contains(AssetDatabase.GetDependencies(FieldScene, true), Glb);
    }
}
