using System.Collections.Generic;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Who the wild monster goes for: the nearest animal within attack range, else the player; a charge always goes for
    // the player.
    public sealed class BeatTargetTests
    {
        private const float Range = 4.5f;
        private static readonly Vector3 Monster = Vector3.zero;
        private static readonly Vector3 Player = new Vector3(-2f, 0f, 0f);

        [Test]
        public void Prey_IsTheNearestAnimalInRange_EvenWhenThePlayerIsCloser()
        {
            var animals = new List<Vector3> { new Vector3(-4f, 0f, 2f), new Vector3(0f, 0f, 4f) };
            Assert.AreEqual(new Vector3(0f, 0f, 4f), BeatMonster.PreyPosition(Monster, Player, animals, Range));
        }

        [Test]
        public void Prey_IsThePlayer_OnceNoAnimalIsStanding() =>
            Assert.AreEqual(Player, BeatMonster.PreyPosition(Monster, Player, new List<Vector3>(), Range));

        [Test]
        public void Prey_IsThePlayer_WhenNoAnimalIsWithinAttackRange()
        {
            var animals = new List<Vector3> { new Vector3(-9f, 0f, 2f), new Vector3(0f, 0f, 6f) };
            Assert.AreEqual(Player, BeatMonster.PreyPosition(Monster, Player, animals, Range));
        }

        [Test]
        public void Charge_AimsAtThePlayer_OtherAttacksAtThePrey()
        {
            var prey = new Vector3(0f, 0f, 3f);
            Assert.AreEqual(Player, BeatMonster.AimTarget(BeatMonster.AttackKind.Charge, prey, Player));
            Assert.AreEqual(prey, BeatMonster.AimTarget(BeatMonster.AttackKind.Circle, prey, Player));
            Assert.AreEqual(prey, BeatMonster.AimTarget(BeatMonster.AttackKind.Fan, prey, Player));
        }
    }
}
