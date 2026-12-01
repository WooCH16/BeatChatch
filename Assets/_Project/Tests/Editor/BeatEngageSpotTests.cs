using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // A melee-ordered animal picks its spot beside the monster once; the player walking around must not drag it along.
    public sealed class BeatEngageSpotTests
    {
        private static readonly Vector3 Monster = new Vector3(18f, 0f, 0f);
        private BeatMonsterDef def;
        private BeatCompanion animal;

        [SetUp]
        public void SetUp()
        {
            def = ScriptableObject.CreateInstance<BeatMonsterDef>();
            animal = new BeatCompanion(null, def, 0f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(def);

        [Test]
        public void EngageSpot_StaysWhereItWasFirstPicked()
        {
            var west = new Vector3(15f, 0f, 1f);
            Assert.AreEqual(west, animal.EngageSpot(Monster, west));
            Assert.AreEqual(west, animal.EngageSpot(Monster, new Vector3(18f, 0f, 3f)));
        }

        [Test]
        public void EngageSpot_IsPickedAgain_AfterLeavingTheFight()
        {
            animal.EngageSpot(Monster, new Vector3(15f, 0f, 1f));
            animal.LeaveEngage();
            var south = new Vector3(18f, 0f, 3f);
            Assert.AreEqual(south, animal.EngageSpot(Monster, south));
        }
    }
}
