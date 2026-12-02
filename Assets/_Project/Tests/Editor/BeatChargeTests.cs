using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Every monster's attacks run in one rotation of four: fan, wide circle, fan, charge. The charge hits everything in
    // a straight lane toward the player.
    public sealed class BeatChargeTests
    {
        [Test]
        public void AttackAt_RepeatsFanCircleFanCharge()
        {
            var expected = new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Circle, BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Charge };
            for (int i = 0; i < 12; i++)
                Assert.AreEqual(expected[i % 4], BeatMonster.AttackAt(i), "attack " + i);
        }

        [Test]
        public void AMonster_FollowsTheRotation_AndAFreshFightStartsItOver()
        {
            var m = Charger(null);
            var seen = new System.Collections.Generic.List<BeatMonster.AttackKind>();
            for (int i = 0; i < 5; i++) { m.BeginAttack(0.0, PlayerAt, 0); seen.Add(m.CurrentKind); }
            CollectionAssert.AreEqual(new[]
            {
                BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Circle, BeatMonster.AttackKind.Fan,
                BeatMonster.AttackKind.Charge, BeatMonster.AttackKind.Fan,
            }, seen);

            m.ResetFight();
            m.BeginAttack(0.0, PlayerAt, 0);
            Assert.AreEqual(BeatMonster.AttackKind.Fan, m.CurrentKind);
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

        // ---- A charge that meets something in the way stops short of it ----

        [Test]
        public void LaneLength_ClampsToTheOpenPart()
        {
            Assert.AreEqual(6f, BeatMonster.LaneLength(6f, 10f));
            Assert.AreEqual(10f, BeatMonster.LaneLength(12f, 10f));
            Assert.AreEqual(0f, BeatMonster.LaneLength(-1f, 10f));
        }

        private readonly System.Collections.Generic.List<Object> made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) if (o) Object.DestroyImmediate(o);
            made.Clear();
        }

        // A 10 m x 3 m charger standing at the origin with the battle started; its lane probe answers `open(origin, dir, max)`.
        private BeatMonster Charger(System.Func<Vector3, Vector3, float, float> open)
        {
            var cfg = ScriptableObject.CreateInstance<BeatGameConfig>();
            var def = ScriptableObject.CreateInstance<BeatMonsterDef>();
            var so = new UnityEditor.SerializedObject(def);
            so.FindProperty("chargeLengthM").floatValue = 10f;
            so.FindProperty("chargeWidthM").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var bodyGo = new GameObject("body", typeof(Animator));
            var fxGo = new GameObject("fx");
            var monsterGo = new GameObject("monster");
            made.AddRange(new Object[] { cfg, def, bodyGo, fxGo, monsterGo });
            var monster = monsterGo.AddComponent<BeatMonster>();
            monster.Init(cfg, def, bodyGo.AddComponent<BeatCharacter>(), fxGo.AddComponent<BeatEffects>());
            monster.SetLaneProbe(open);
            monster.StartBattle();
            return monster;
        }

        // Fan, circle, fan, then the charge; the player stands 8 m along +x.
        private static readonly Vector3 PlayerAt = new Vector3(8f, 0f, 0f);
        private static void BeginTheCharge(BeatMonster m)
        {
            for (int i = 0; i < 4; i++) m.BeginAttack(0.0, PlayerAt, 0);
            Assert.AreEqual(BeatMonster.AttackKind.Charge, m.CurrentKind);
        }

        // Runs the dash from the moment it starts to its end.
        private static void RunTheDash(BeatMonster m)
        {
            m.Tick(m.HitTime - 0.1, PlayerAt, PlayerAt);
            m.Tick(m.HitTime - 0.1 + BeatMonster.ChargeDashSec + 0.05, PlayerAt, PlayerAt);
        }

        [Test]
        public void ChargeLength_WithNothingInTheWay_IsTheFullLane()
        {
            var m = Charger(null);
            BeginTheCharge(m);
            Assert.AreEqual(10f, m.ChargeLengthM);
            Assert.IsTrue(m.InArea(new Vector3(9.5f, 0f, 0f)));
        }

        [Test]
        public void Charge_BlockedAtSix_HitsOnlyTheOpenPart_AndDashesOnlyThatFar()
        {
            var m = Charger((origin, dir, max) => Mathf.Min(6f, max));
            BeginTheCharge(m);
            Assert.AreEqual(6f, m.ChargeLengthM);
            Assert.IsTrue(m.InArea(new Vector3(5f, 0f, 0f)), "inside the open part");
            Assert.IsFalse(m.InArea(new Vector3(7f, 0f, 0f)), "past where it stops");
            RunTheDash(m);
            Assert.AreEqual(6f, m.transform.position.x, 1e-3f, "the dash ends at the obstacle, still within its dash time");
            Assert.AreEqual(0f, m.transform.position.z, 1e-3f);
        }

        [Test]
        public void ChargeLength_ZeroWhenBlockedAtTheStart()
        {
            var m = Charger((origin, dir, max) => 0f);
            BeginTheCharge(m);
            Assert.AreEqual(0f, m.ChargeLengthM);
            Assert.IsFalse(m.InArea(Vector3.zero), "a charge with no room hits nothing, not even what stands at its start");
            Assert.IsFalse(m.InArea(new Vector3(3f, 0f, 0f)));
            RunTheDash(m);
            Vector3 p = m.transform.position;
            Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z), $"position {p}");
            Assert.AreEqual(0f, p.magnitude, 1e-3f, "it stays where it was");
        }
    }
}
