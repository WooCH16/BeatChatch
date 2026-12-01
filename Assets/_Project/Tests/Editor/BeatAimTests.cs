using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Fan and charge aim at the player while the telegraph fills, then lock shortly before the blow so it can be dodged.
    public sealed class BeatAimTests
    {
        private static readonly Vector3 Monster = Vector3.zero;
        private static readonly Vector3 Locked = Vector3.right;

        [Test]
        public void AimDir_BeforeTheLock_FollowsThePlayer()
        {
            var dir = BeatMonster.AimDir(Locked, Monster, new Vector3(0f, 0f, -5f), now: 9.7, hitTime: 10.0, lockSec: 0.2);
            Assert.That(Vector3.Distance(dir, Vector3.back), Is.LessThan(1e-4f));
        }

        [Test]
        public void AimDir_InsideTheLock_KeepsItsDirection()
        {
            var dir = BeatMonster.AimDir(Locked, Monster, new Vector3(0f, 0f, -5f), now: 9.85, hitTime: 10.0, lockSec: 0.2);
            Assert.AreEqual(Locked, dir);
        }

        [Test]
        public void AimDir_PlayerOnTopOfTheMonster_KeepsItsDirection()
        {
            Assert.AreEqual(Locked, BeatMonster.AimDir(Locked, Monster, Monster, now: 5.0, hitTime: 10.0, lockSec: 0.2));
        }

        [Test]
        public void ConfigAsset_LocksTheAimPointTwoSecondsBeforeTheBlow()
        {
            var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<BeatGameConfig>("Assets/_Project/Data/Definitions/BeatGameConfig.asset");
            Assert.AreEqual(0.2f, cfg.AttackLockSec, 1e-6f);
        }
    }
}
