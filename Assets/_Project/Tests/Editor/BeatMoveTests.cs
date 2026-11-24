using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // WASD movement: W/S along the line to the monster, A/D sideways, Shift runs. The road keeps the player on the floor.
    public sealed class BeatMoveTests
    {
        private const float Walk = 3f, Run = 6f, Dt = 0.5f;
        private static readonly Vector3 ToMonster = new(10f, 0f, 0f);   // the monster is straight ahead on +X

        private static Vector3 Step(Vector2 input, bool run = false) => BeatMove.Step(input, ToMonster, run, Walk, Run, Dt);

        [Test]
        public void Step_W_WalksTowardTheMonster()
        {
            var s = Step(new Vector2(0f, 1f));
            Assert.That(s.x, Is.EqualTo(1.5f).Within(1e-4));
            Assert.That(s.z, Is.EqualTo(0f).Within(1e-4));
        }

        [Test]
        public void Step_S_WalksAwayFromTheMonster()
        {
            Assert.That(Step(new Vector2(0f, -1f)).x, Is.EqualTo(-1.5f).Within(1e-4));
        }

        [Test]
        public void Step_D_StepsToTheRightOfFacing()
        {
            // Facing +X, right is -Z in Unity's left-handed space.
            var s = Step(new Vector2(1f, 0f));
            Assert.That(s.x, Is.EqualTo(0f).Within(1e-4));
            Assert.That(s.z, Is.EqualTo(-1.5f).Within(1e-4));
        }

        [Test]
        public void Step_Shift_RunsAtRunSpeed()
        {
            Assert.That(Step(new Vector2(0f, 1f), run: true).x, Is.EqualTo(3f).Within(1e-4));
        }

        [Test]
        public void Step_Diagonal_IsNotFasterThanStraight()
        {
            Assert.That(Step(new Vector2(1f, 1f)).magnitude, Is.EqualTo(1.5f).Within(1e-4));
        }

        [Test]
        public void Step_NoInput_DoesNotMove()
        {
            Assert.AreEqual(Vector3.zero, Step(Vector2.zero));
        }

        [Test]
        public void Step_MonsterOnTopOfThePlayer_StillMovesAlongTheRoad()
        {
            var s = BeatMove.Step(new Vector2(0f, 1f), Vector3.zero, false, Walk, Run, Dt);
            Assert.That(s.x, Is.EqualTo(1.5f).Within(1e-4));
        }

        [Test]
        public void IsBackward_OnlyWhenSIsHeld()
        {
            Assert.IsTrue(BeatMove.IsBackward(new Vector2(0f, -1f)));
            Assert.IsFalse(BeatMove.IsBackward(new Vector2(1f, 0f)));
            Assert.IsFalse(BeatMove.IsBackward(new Vector2(0f, 1f)));
        }

        [Test]
        public void ClampToRoad_KeepsThePlayerInsideTheEdgesAndEnds()
        {
            var p = BeatMove.ClampToRoad(new Vector3(-30f, 0.5f, 20f), -19f, 90f, 10f);
            Assert.AreEqual(new Vector3(-19f, 0.5f, 10f), p);
            Assert.AreEqual(new Vector3(5f, 0f, -3f), BeatMove.ClampToRoad(new Vector3(5f, 0f, -3f), -19f, 90f, 10f));
        }
    }
}
