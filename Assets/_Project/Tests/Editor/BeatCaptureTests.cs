using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    public sealed class BeatCaptureTests
    {
        [Test]
        public void TryThrow_DuringCooldown_ReturnsFalse()
        {
            var c = new BeatCapture(0.6f, 1.5f);
            c.Fail(1.0);
            Assert.IsFalse(c.TryThrow(2.0, Vector3.right, 0f));
            Assert.IsTrue(c.TryThrow(2.6, Vector3.right, 0f));
        }

        [Test]
        public void Tick_AfterFlight_LandsOnce()
        {
            var c = new BeatCapture(0.6f, 1.5f);
            Assert.IsTrue(c.TryThrow(0, Vector3.right, 0f));
            Assert.IsTrue(c.TryRelease(0, Vector3.zero));
            Assert.IsTrue(c.Tick(0.3, out _));
            Assert.IsFalse(c.Landed);
            Assert.IsFalse(c.Tick(0.61, out _));   // 0.6 / 0.6f is just under 1 in float, as in the old code
            Assert.IsTrue(c.Landed);
            Assert.IsFalse(c.Active);
            Assert.IsFalse(c.Tick(0.7, out _));
            Assert.IsFalse(c.Landed);
        }

        // The arm winds up first: no ball in the air until the release, which happens once, from the hand.
        [Test]
        public void Windup_HoldsTheBall_ThenReleasesItOnceFromTheHand()
        {
            var c = new BeatCapture(0.6f, 1.5f);
            var hand = new Vector3(1f, 1.4f, 0f);
            Assert.IsTrue(c.TryThrow(0, Vector3.right * 9f, 0.3f));
            Assert.IsFalse(c.TryRelease(0.2, hand));
            Assert.IsFalse(c.Tick(0.2, out _));
            Assert.IsFalse(c.Landed);
            Assert.IsTrue(c.Active, "the throw already blocks input and a second throw");
            Assert.IsFalse(c.TryThrow(0.2, Vector3.right, 0.3f));
            Assert.IsTrue(c.TryRelease(0.32, hand));
            Assert.IsTrue(c.Tick(0.32, out var at));
            Assert.AreEqual(hand, at);
            Assert.IsFalse(c.TryRelease(0.4, hand));
            Assert.IsTrue(c.Tick(0.7, out _), "the whole flight is counted from the release");
            Assert.IsFalse(c.Tick(0.93, out _));
            Assert.IsTrue(c.Landed);
        }

        [Test]
        public void Reset_DropsAThrowStillWindingUp()
        {
            var c = new BeatCapture(0.6f, 1.5f);
            Assert.IsTrue(c.TryThrow(0, Vector3.right, 0.3f));
            c.Reset();
            Assert.IsFalse(c.Active);
            Assert.IsFalse(c.TryRelease(1.0, Vector3.zero));
        }

        [Test]
        public void Chance_AtZeroHp_IsMax()
        {
            Assert.AreEqual(0.9f, BeatCapture.Chance(0.05f, 0.9f, 0, 150), 1e-6f);
            Assert.AreEqual(0.05f, BeatCapture.Chance(0.05f, 0.9f, 150, 150), 1e-6f);
        }
    }
}
