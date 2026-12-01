using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    public sealed class BeatRetreatTests
    {
        // Pushes land on the monster's hit beats: the first beat of odd measures (8, 24, 40, ...), every two measures,
        // starting at least one whole measure after the battle begins.
        [Test]
        public void Begin_MidMeasure_FirstPushOnTheNextMonsterHitBeatAfterAWholeMeasure()
        {
            var r = new BeatRetreat(2f);
            r.Begin(3);                       // measure 0, beat 3: next measure starts at 8, the push slot after it is 24
            Assert.IsFalse(r.TickSchedule(16, blocked: false));
            Assert.IsFalse(r.TickSchedule(23, blocked: false));
            Assert.IsTrue(r.TickSchedule(24, blocked: false));
            Assert.AreEqual(BeatRetreat.StepM, r.PendingM, 1e-6);
        }

        [Test]
        public void Begin_InAnOddMeasure_StillWaitsForTheNextHitMeasure()
        {
            var r = new BeatRetreat(2f);
            r.Begin(9);                       // measure 1: next measure starts at 16, the slot after it is 24
            Assert.IsFalse(r.TickSchedule(23, false));
            Assert.IsTrue(r.TickSchedule(24, false));
        }

        [Test]
        public void PushSlots_AreTheMonstersHitBeats()
        {
            foreach (int slot in new[] { 24, 40, 56 })
            {
                Assert.AreEqual(0, BeatLogic.MeasureBeat(slot));
                Assert.IsTrue(BeatLogic.CanStartMonsterAttack(slot - BeatLogic.MeasureBeats), slot.ToString());
            }
        }

        [Test]
        public void TickSchedule_PushesEveryTwoMeasuresOnce()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            Assert.IsTrue(r.TickSchedule(24, false));
            Assert.IsFalse(r.TickSchedule(25, false));
            Assert.IsFalse(r.TickSchedule(39, false));
            Assert.IsTrue(r.TickSchedule(40, false));
            Assert.AreEqual(2 * BeatRetreat.StepM, r.PendingM, 1e-6);
        }

        [Test]
        public void TickSchedule_Blocked_SkipsSlotWithoutPushing()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            Assert.IsFalse(r.TickSchedule(24, blocked: true));
            Assert.AreEqual(0f, r.PendingM);
            Assert.IsFalse(r.TickSchedule(25, false));   // the skipped slot does not fire late
            Assert.IsTrue(r.TickSchedule(40, false));
        }

        [Test]
        public void TickSchedule_LateFrame_PushesOnlyOnce()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            Assert.IsTrue(r.TickSchedule(48, false));     // slots 24 and 40 both passed
            Assert.AreEqual(BeatRetreat.StepM, r.PendingM, 1e-6);
            Assert.IsTrue(r.TickSchedule(56, false));
        }

        [Test]
        public void TickSchedule_NotBegun_NeverPushes()
        {
            var r = new BeatRetreat(2f);
            Assert.IsFalse(r.Scheduled);
            Assert.IsFalse(r.TickSchedule(1000, false));
        }

        [Test]
        public void Step_WalksPendingDistanceAtSpeedThenStops()
        {
            var r = new BeatRetreat(2f);
            r.Push(1f);
            Assert.IsTrue(r.Moving);
            Assert.AreEqual(0.4f, r.Step(0.2f), 1e-6);
            Assert.AreEqual(0.6f, r.Step(1f), 1e-6);      // never past the pending distance
            Assert.IsFalse(r.Moving);
            Assert.AreEqual(0f, r.Step(0.1f));
        }

        [Test]
        public void Push_Twice_AddsUp()
        {
            var r = new BeatRetreat(2f);
            r.Push(BeatRetreat.StepM);
            r.Push(BeatRetreat.StepM);
            Assert.AreEqual(2 * BeatRetreat.StepM, r.PendingM, 1e-6);
        }

        [Test]
        public void Reset_ClearsScheduleAndPending()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            r.Push(1f);
            r.Reset();
            Assert.IsFalse(r.Scheduled);
            Assert.IsFalse(r.Moving);
            Assert.IsFalse(r.TickSchedule(24, false));
        }
    }
}
