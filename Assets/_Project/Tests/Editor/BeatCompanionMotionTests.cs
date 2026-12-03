using System;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Free companion movement (docs/superpowers/specs/2026-12-01-companion-freedom-design.md).
    public sealed class BeatCompanionMotionTests
    {
        private const float Dt = 1f / 60f;

        // Every random draw returns `value`: 0 = quickest to react but slowest to run.
        private static BeatCompanionMotion Fixed(float value) => new BeatCompanionMotion(() => value);

        private static Vector3 Run(BeatCompanionMotion m, Vector3 pos, Func<float, Vector3> slot, float seconds,
            Action<float, Vector3, Vector3> each = null)
        {
            for (int i = 1; i * Dt <= seconds + 1e-4f; i++)
            {
                float t = i * Dt;
                pos = m.Step(pos, slot(t), Dt);
                each?.Invoke(t, pos, slot(t));
            }
            return pos;
        }

        [Test]
        public void AShortStrafe_LeavesTheAnimalWhereItIs()
        {
            var m = Fixed(0.5f);
            var end = Run(m, Vector3.zero, t => new Vector3(0f, 0f, 2.9f * t), 0.5f);   // 1.45 m
            Assert.AreEqual(Vector3.zero, end);
            Assert.IsTrue(m.Settled);
        }

        [Test]
        public void WhenTheSlotLeaves_ItStartsAfterItsOwnReactionDelay()
        {
            var m = Fixed(0.5f);                                   // 0.4 s delay
            var far = new Vector3(5f, 0f, 0f);
            var waiting = Run(m, Vector3.zero, _ => far, 0.35f);
            Assert.AreEqual(Vector3.zero, waiting);
            Assert.IsFalse(m.Settled);
            var moved = Run(m, waiting, _ => far, 0.3f);
            Assert.Greater(moved.x, 0.3f);
        }

        [Test]
        public void ReturningFromFarAway_IsNotSettledUntilItArrives()
        {
            var m = Fixed(0.5f);
            var slot = new Vector3(6f, 0f, 0f);
            var halfWay = Run(m, Vector3.zero, _ => slot, 0.7f);
            Assert.IsFalse(m.Settled);
            var there = Run(m, halfWay, _ => slot, 2f);
            Assert.IsTrue(m.Settled);
            Assert.LessOrEqual(Vector3.Distance(there, slot), BeatCompanionMotion.ArriveM + 0.01f);
        }

        [Test]
        public void FollowingAWalkingPlayer_DoesNotStopAndGo()
        {
            var m = Fixed(0f);
            int flips = 0;
            bool wasMoving = false;
            var last = Vector3.zero;
            Run(m, Vector3.zero, t => new Vector3(2.9f * t, 0f, 0f), 10f, (t, pos, slot) =>
            {
                bool moving = (pos - last).sqrMagnitude > 1e-8f;
                if (moving != wasMoving) flips++;
                wasMoving = moving;
                last = pos;
            });
            Assert.AreEqual(1, flips, "starts once and keeps going");
        }

        [Test]
        public void TheSlowestAnimal_KeepsUpWithARunningPlayer()
        {
            var m = Fixed(0f);
            float worst = 0f;
            Run(m, Vector3.zero, t => new Vector3(5.8f * t, 0f, 0f), 10f, (t, pos, slot) =>
            {
                if (t > 3f) worst = Mathf.Max(worst, Vector3.Distance(pos, slot));
            });
            Assert.Less(worst, 3f);
        }

        [Test]
        public void Idle_StrollsButStaysNearItsPlace()
        {
            var random = new System.Random(7);
            var m = new BeatCompanionMotion(() => (float)random.NextDouble());
            float furthest = 0f;
            Run(m, Vector3.zero, _ => Vector3.zero, 60f, (t, pos, slot) => furthest = Mathf.Max(furthest, pos.magnitude));
            Assert.Greater(furthest, 0.2f, "it moves on its own");
            Assert.LessOrEqual(furthest, BeatCompanionMotion.WanderM + 0.01f);
        }

        [Test]
        public void BackOff_WaitsForTheSwingToEnd_AndIsBackBeforeTheNextOne()
        {
            // Swing ends at 1.00 s, the next starts at 1.55 s (a two-beat attacker).
            Assert.AreEqual(0f, BeatCompanionMotion.BackOffM(0.9, 1.0, 1.55), 1e-4f);
            Assert.AreEqual(BeatCompanionMotion.BackOffDistanceM, BeatCompanionMotion.BackOffM(1.27, 1.0, 1.55), 1e-4f);
            Assert.AreEqual(0f, BeatCompanionMotion.BackOffM(1.55, 1.0, 1.55), 1e-4f);
        }

        [Test]
        public void BackOff_NeverBeforeTheFirstSwing() =>
            Assert.AreEqual(0f, BeatCompanionMotion.BackOffM(5.0, -1.0, 7.0), 1e-4f);

        [Test]
        public void SideSteps_KeepTheDistance_AndStayWithinTheLimit()
        {
            var def = ScriptableObject.CreateInstance<BeatMonsterDef>();
            var animal = new BeatCompanion(null, def, 0f);
            var monster = new Vector3(10f, 0f, 0f);
            var first = new Vector3(7f, 0f, 0f);
            animal.EngageSpot(monster, first);
            for (int i = 0; i < 5; i++) animal.ShiftEngage(20f);
            var spot = animal.EngageSpot(monster, first);
            Assert.AreEqual(3f, Vector3.Distance(spot, monster), 1e-3f);
            Assert.AreEqual(BeatCompanion.MaxShiftDeg, Vector3.Angle(first - monster, spot - monster), 1e-2f);
            UnityEngine.Object.DestroyImmediate(def);
        }

        [Test]
        public void WhenThePlayerWalksIntoIt_ItMakesWayAtOnce()
        {
            var m = Fixed(0.5f);
            // The slot has only moved 2.3 m (inside the leash), but the player is now almost on top of the animal.
            var slot = new Vector3(0f, 0f, 2.3f);
            var player = new Vector3(0f, 0f, -0.1f);
            var pos = m.Step(Vector3.zero, slot, Dt, player);
            pos = m.Step(pos, slot, Dt, player);
            Assert.Greater(pos.z, 0.01f);
            Assert.IsFalse(m.Settled);
        }

        [Test]
        public void AStrollThatCannotArrive_GivesUp()
        {
            var random = new System.Random(7);
            var m = new BeatCompanionMotion(() => (float)random.NextDouble());
            var pos = Vector3.zero;
            int longest = 0, run = 0;
            bool wasStrolling = false;
            for (int i = 0; i < 3600; i++)                // a minute against a wall: the caller keeps it where it is
            {
                var wanted = m.Step(pos, Vector3.zero, Dt);
                bool strolling = (wanted - pos).sqrMagnitude > 1e-8f;
                run = strolling && wasStrolling ? run + 1 : strolling ? 1 : 0;
                wasStrolling = strolling;
                longest = Mathf.Max(longest, run);
            }
            Assert.Greater(longest, 0, "it tried");
            Assert.Less(longest * Dt, 2.5f);
        }

        [Test]
        public void SideStep_IsRefused_WhenItWouldCrowdANeighbour()
        {
            var def = ScriptableObject.CreateInstance<BeatMonsterDef>();
            var animal = new BeatCompanion(null, def, 0f);
            var monster = Vector3.zero;
            animal.EngageSpot(monster, new Vector3(3f, 0f, 0f));
            var neighbour = new[] { Quaternion.AngleAxis(30f, Vector3.up) * new Vector3(3f, 0f, 0f) };   // 1.55 m away
            animal.ShiftEngage(20f, neighbour, 1.2f);       // would end 0.52 m from it
            Assert.AreEqual(new Vector3(3f, 0f, 0f), animal.EngageSpot(monster, Vector3.zero));
            animal.ShiftEngage(-20f, neighbour, 1.2f);      // the other way is free
            Assert.AreEqual(20f, Vector3.Angle(new Vector3(3f, 0f, 0f), animal.EngageSpot(monster, Vector3.zero)), 1e-2f);
            UnityEngine.Object.DestroyImmediate(def);
        }

        // Stuck behind a wall or a tree, a unit that has been left far behind is brought to the player's side instead.
        [Test]
        public void ALeftBehindUnit_IsFetchedOnceItIsFurtherThanTheTeleportDistance()
        {
            var player = new Vector3(3f, 0f, 4f);
            float d = BeatCompanionMotion.TeleportM;
            Assert.IsFalse(BeatCompanionMotion.IsLostBehind(player + new Vector3(d - 0.5f, 0f, 0f), player), "just inside");
            Assert.IsTrue(BeatCompanionMotion.IsLostBehind(player + new Vector3(0f, 0f, -(d + 0.5f)), player), "just outside");
            Assert.IsTrue(BeatCompanionMotion.IsLostBehind(new Vector3(player.x + d + 1f, 40f, player.z), player), "height does not count");
            Assert.IsFalse(BeatCompanionMotion.IsLostBehind(new Vector3(player.x + 1f, 40f, player.z), player), "height does not count");
        }

        [Test]
        public void DuringASwing_AMeleeUnitMayStillCloseInUntilTheBlowLands()
        {
            // Knocked back mid-swing, it must get back to its spot or the blow misses.
            Assert.IsFalse(BeatCompanionMotion.HoldsStill(swinging: true, blowPending: true, engaged: true));
            Assert.IsTrue(BeatCompanionMotion.HoldsStill(swinging: true, blowPending: false, engaged: true));
            Assert.IsTrue(BeatCompanionMotion.HoldsStill(swinging: true, blowPending: true, engaged: false));   // a shot
            Assert.IsFalse(BeatCompanionMotion.HoldsStill(swinging: false, blowPending: false, engaged: true));
        }

        [Test]
        public void MeleeSpot_IsNeverBeyondTheAnimalsOwnReach()
        {
            // A third animal (a deer, 2.6 m reach) spread 2.4 m sideways would stand 3.26 m out and never connect.
            var pulled = BeatCompanion.WithinReach(new Vector3(2.21f, 0f, 2.4f), reachM: 2.6f, minM: 1f);
            Assert.AreEqual(2.9f, pulled.magnitude, 1e-3f);
            var near = new Vector3(2f, 0f, 1f);
            Assert.AreEqual(near, BeatCompanion.WithinReach(near, 2.6f, 1f));
        }

        [Test]
        public void Prey_StaysWhenAnotherAnimalIsOnlySlightlyNearer()
        {
            // The animal being hunted stepped back from 2.9 to 3.5 m; the other one stands at 3.4 m.
            var animals = new[] { new Vector3(3.5f, 0f, 0f), new Vector3(0f, 0f, 3.4f) };
            Assert.AreEqual(0, BeatMonster.PreyIndex(Vector3.zero, animals, 4.5f, current: 0, stickM: 1.2f));
            Assert.AreEqual(1, BeatMonster.PreyIndex(Vector3.zero, animals, 4.5f, current: -1, stickM: 1.2f));
        }

        [Test]
        public void Prey_ChangesWhenItLeavesRange_OrAnotherIsMuchNearer()
        {
            var gone = new[] { new Vector3(5f, 0f, 0f), new Vector3(0f, 0f, 4f) };
            Assert.AreEqual(1, BeatMonster.PreyIndex(Vector3.zero, gone, 4.5f, current: 0, stickM: 1.2f));
            var closer = new[] { new Vector3(4f, 0f, 0f), new Vector3(0f, 0f, 2f) };
            Assert.AreEqual(1, BeatMonster.PreyIndex(Vector3.zero, closer, 4.5f, current: 0, stickM: 1.2f));
        }
    }
}
