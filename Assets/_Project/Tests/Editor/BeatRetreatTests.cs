using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    public sealed class BeatRetreatTests
    {
        [Test]
        public void Begin_MidMeasure_FirstPushTwoMeasuresAfterNextMeasureStarts()
        {
            var r = new BeatRetreat(2f);
            r.Begin(3);                       // measure 0, beat 3: next measure starts at 8
            Assert.IsFalse(r.TickSchedule(15, blocked: false));
            Assert.IsTrue(r.TickSchedule(16, blocked: false));
            Assert.AreEqual(BeatRetreat.StepM, r.PendingM, 1e-6);
        }

        [Test]
        public void TickSchedule_PushesEveryTwoMeasuresOnce()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            Assert.IsTrue(r.TickSchedule(16, false));
            Assert.IsFalse(r.TickSchedule(17, false));
            Assert.IsFalse(r.TickSchedule(31, false));
            Assert.IsTrue(r.TickSchedule(32, false));
            Assert.AreEqual(2 * BeatRetreat.StepM, r.PendingM, 1e-6);
        }

        [Test]
        public void TickSchedule_Blocked_SkipsSlotWithoutPushing()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            Assert.IsFalse(r.TickSchedule(16, blocked: true));
            Assert.AreEqual(0f, r.PendingM);
            Assert.IsFalse(r.TickSchedule(17, false));   // the skipped slot does not fire late
            Assert.IsTrue(r.TickSchedule(32, false));
        }

        [Test]
        public void TickSchedule_LateFrame_PushesOnlyOnce()
        {
            var r = new BeatRetreat(2f);
            r.Begin(0);
            Assert.IsTrue(r.TickSchedule(40, false));     // slots 16 and 32 both passed
            Assert.AreEqual(BeatRetreat.StepM, r.PendingM, 1e-6);
            Assert.IsTrue(r.TickSchedule(48, false));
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
            Assert.IsFalse(r.TickSchedule(16, false));
        }
    }
}
