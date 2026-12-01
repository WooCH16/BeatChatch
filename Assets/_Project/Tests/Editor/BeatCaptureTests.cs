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
            Assert.IsFalse(c.TryThrow(2.0, Vector3.zero, Vector3.right));
            Assert.IsTrue(c.TryThrow(2.6, Vector3.zero, Vector3.right));
        }

        [Test]
        public void Tick_AfterFlight_LandsOnce()
        {
            var c = new BeatCapture(0.6f, 1.5f);
            Assert.IsTrue(c.TryThrow(0, Vector3.zero, Vector3.right));
            Assert.IsTrue(c.Tick(0.3, out _));
            Assert.IsFalse(c.Landed);
            Assert.IsFalse(c.Tick(0.61, out _));   // 0.6 / 0.6f is just under 1 in float, as in the old code
            Assert.IsTrue(c.Landed);
            Assert.IsFalse(c.Active);
            Assert.IsFalse(c.Tick(0.7, out _));
            Assert.IsFalse(c.Landed);
        }

        [Test]
        public void Chance_AtZeroHp_IsMax()
        {
            Assert.AreEqual(0.9f, BeatCapture.Chance(0.05f, 0.9f, 0, 150), 1e-6f);
            Assert.AreEqual(0.05f, BeatCapture.Chance(0.05f, 0.9f, 150, 150), 1e-6f);
        }
    }
}
