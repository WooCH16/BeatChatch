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

        // A blow shoves the player back, but never out of shooting range of the monster (at the origin here).
        private const float Limit = 8.9f;

        [Test]
        public void Shove_WellInsideTheRange_IsFull() =>
            Assert.AreEqual(5.6f, BeatMove.Shove(new Vector3(5f, 0f, 0f), new Vector3(0.6f, 0f, 0f), Vector3.zero, Limit).x, 1e-4f);

        [Test]
        public void Shove_StopsAtTheShootingRange() =>
            Assert.AreEqual(Limit, BeatMove.Shove(new Vector3(8.5f, 0f, 0f), new Vector3(0.6f, 0f, 0f), Vector3.zero, Limit).x, 1e-4f);

        [Test]
        public void Shove_AlreadyBeyondTheRange_NeitherPushesFurtherNorPullsBack() =>
            Assert.AreEqual(10f, BeatMove.Shove(new Vector3(10f, 0f, 0f), new Vector3(0.6f, 0f, 0f), Vector3.zero, Limit).x, 1e-4f);

        [Test]
        public void Shove_Sideways_AtTheRange_StaysOnIt()
        {
            // A charge throws the player along its lane, not straight away from where the monster stood.
            var p = BeatMove.Shove(new Vector3(Limit, 0f, 0f), new Vector3(0f, 0f, 1f), Vector3.zero, Limit);
            Assert.AreEqual(Limit, p.magnitude, 1e-4f);
            Assert.Greater(p.z, 0.9f);
        }

        // The walk clip covers 2.9 m a second; running and being pushed back play it faster or slower to match.
        [Test]
        public void WalkAnimSpeed_MatchesTheClipToTheGroundSpeed()
        {
            Assert.AreEqual(1f, BeatMove.WalkAnimSpeed(2.9f), 1e-4f);
            Assert.AreEqual(2f, BeatMove.WalkAnimSpeed(5.8f), 1e-4f);
            Assert.AreEqual(2f / 2.9f, BeatMove.WalkAnimSpeed(2f), 1e-4f);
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
