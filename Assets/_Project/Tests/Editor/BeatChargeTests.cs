using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The bull's charge: a third attack in its rotation, hitting everything in a straight lane toward the player.
    public sealed class BeatChargeTests
    {
        [Test]
        public void NextAttackKind_Charger_CyclesCircleChargeFan()
        {
            Assert.AreEqual(BeatMonster.AttackKind.Charge, BeatMonster.NextAttackKind(BeatMonster.AttackKind.Circle, canCharge: true));
            Assert.AreEqual(BeatMonster.AttackKind.Fan, BeatMonster.NextAttackKind(BeatMonster.AttackKind.Charge, canCharge: true));
            Assert.AreEqual(BeatMonster.AttackKind.Circle, BeatMonster.NextAttackKind(BeatMonster.AttackKind.Fan, canCharge: true));
        }

        [Test]
        public void NextAttackKind_OthersStillAlternateCircleAndFan()
        {
            Assert.AreEqual(BeatMonster.AttackKind.Fan, BeatMonster.NextAttackKind(BeatMonster.AttackKind.Circle, canCharge: false));
            Assert.AreEqual(BeatMonster.AttackKind.Circle, BeatMonster.NextAttackKind(BeatMonster.AttackKind.Fan, canCharge: false));
        }

        // Lane from the origin along +X, 10 m long and 3 m wide (1.5 m either side).
        private static bool InLane(float x, float z) =>
            BeatMonster.InChargeLane(Vector3.zero, Vector3.right, 10f, 1.5f, new Vector3(x, 0f, z));

        [Test]
        public void InChargeLane_InsideTheStrip_IsHit()
        {
            Assert.IsTrue(InLane(3f, 0f));
            Assert.IsTrue(InLane(9.9f, 1.4f));
            Assert.IsTrue(InLane(0.1f, -1.4f));
        }

        [Test]
        public void InChargeLane_BesideBehindOrPastTheEnd_IsMissed()
        {
            Assert.IsFalse(InLane(3f, 1.6f));    // stepped aside
            Assert.IsFalse(InLane(-0.5f, 0f));   // behind the bull
            Assert.IsFalse(InLane(10.5f, 0f));   // past the end of the charge
        }
    }
}
