using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // Starter animals and the auto-shooting player (docs/superpowers/specs/2026-12-01-starter-animals-design.md).
    public sealed class BeatStarterAnimalsTests
    {
        private const double BeatSec = 0.5, Lead = 0.1;

        [Test]
        public void SwingDue_WaitsForTheSlot_ThenFiresOnceAndMovesFourBeats()
        {
            int beat = 8;   // lands at 4.0 s, so it starts at 3.9 s
            Assert.IsFalse(BeatLogic.SwingDue(3.8, ref beat, BeatSec, 0, Lead));
            Assert.AreEqual(8, beat);
            Assert.IsTrue(BeatLogic.SwingDue(3.91, ref beat, BeatSec, 0, Lead));
            Assert.AreEqual(12, beat);
            Assert.IsFalse(BeatLogic.SwingDue(3.92, ref beat, BeatSec, 0, Lead));
        }

        [Test]
        public void SwingDue_SkipsMissedSlots_InsteadOfFiringOffTheBeat()
        {
            int beat = 0;
            Assert.IsFalse(BeatLogic.SwingDue(6.6, ref beat, BeatSec, 0, Lead));
            Assert.AreEqual(16, beat);
        }

        [Test]
        public void Player_ShootsInEveryModeButDefend()
        {
            Assert.IsTrue(BeatLogic.PlayerShoots(null));
            Assert.IsTrue(BeatLogic.PlayerShoots(CommandKind.Melee));
            Assert.IsTrue(BeatLogic.PlayerShoots(CommandKind.Ranged));
            Assert.IsFalse(BeatLogic.PlayerShoots(CommandKind.Defend));
        }

        [Test]
        public void PlayerShot_UsesTheRangedDamage() => Assert.AreEqual(3, BeatLogic.PlayerShotDamage);

        [Test]
        public void Stance_MeleeEngages_DefendHolds_EverythingElseStaysBeside()
        {
            Assert.AreEqual(CompanionStance.Beside, BeatLogic.StanceFor(null, canFight: true));
            Assert.AreEqual(CompanionStance.Engage, BeatLogic.StanceFor(CommandKind.Melee, canFight: true));
            Assert.AreEqual(CompanionStance.Beside, BeatLogic.StanceFor(CommandKind.Ranged, canFight: true));
            Assert.AreEqual(CompanionStance.Hold, BeatLogic.StanceFor(CommandKind.Defend, canFight: true));
            Assert.AreEqual(CompanionStance.Beside, BeatLogic.StanceFor(CommandKind.Melee, canFight: false));
        }

        [Test]
        public void Animals_AttackOnlyAfterAnAttackCommand()
        {
            Assert.IsFalse(BeatLogic.CompanionsAttack(null, canFight: true));
            Assert.IsTrue(BeatLogic.CompanionsAttack(CommandKind.Melee, canFight: true));
            Assert.IsTrue(BeatLogic.CompanionsAttack(CommandKind.Ranged, canFight: true));
            Assert.IsFalse(BeatLogic.CompanionsAttack(CommandKind.Defend, canFight: true));
            Assert.IsFalse(BeatLogic.CompanionsAttack(CommandKind.Ranged, canFight: false));
        }

        [Test]
        public void AnimalBesideThePlayer_ShootsWhenThePlayerCan_EvenPastItsOwnReach()
        {
            // The player at 9 m, the animal beside it 9.6 m from the monster with 7 m reach of its own.
            Assert.IsTrue(BeatLogic.CompanionCanShoot(9.6f, 7f, 9f, 9f, settled: true));
            Assert.IsFalse(BeatLogic.CompanionCanShoot(12f, 7f, 11f, 9f, settled: true));
        }

        [Test]
        public void AnimalStillWalkingBack_DoesNotShootYet() =>
            Assert.IsFalse(BeatLogic.CompanionCanShoot(5f, 7f, 8f, 9f, settled: false));

        [Test]
        public void PushBack_StopsAtTheLimit()
        {
            Assert.AreEqual(1f, BeatLogic.ClampPush(1f, 5f, 8.9f), 1e-4f);
            Assert.AreEqual(0.4f, BeatLogic.ClampPush(1f, 8.5f, 8.9f), 1e-4f);
            Assert.AreEqual(0f, BeatLogic.ClampPush(1f, 10f, 8.9f), 1e-4f);
        }
    }
}
