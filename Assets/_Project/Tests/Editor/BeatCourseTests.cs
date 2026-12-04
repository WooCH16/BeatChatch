using System;
using System.Collections.Generic;
using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The run's route: which spawn point comes first, which one the n-th fight happens at, and when the portal is reached.
    public sealed class BeatCourseTests
    {
        [Test]
        public void ByDistanceFrom_SortsByFlatDistance()
        {
            var sites = new List<Vector3> { new(30f, 5f, 0f), new(10f, 0f, 0f), new(20f, 9f, 0f) };
            var sorted = BeatCourse.ByDistanceFrom(Vector3.zero, sites);
            Assert.AreEqual(new[] { 10f, 20f, 30f }, new[] { sorted[0].x, sorted[1].x, sorted[2].x }, "the height does not count");
        }

        [Test]
        public void ByDistanceFrom_KeepsTheInputOrderForTies_AndLeavesTheInputAlone()
        {
            var sites = new List<Vector3> { new(0f, 0f, 5f), new(5f, 0f, 0f), new(-5f, 0f, 0f) };
            var sorted = BeatCourse.ByDistanceFrom(Vector3.zero, sites);
            Assert.AreEqual(sites, sorted, "all 5 m away: unchanged order");
            Assert.AreNotSame(sites, sorted);
        }

        // Several monsters stand in the field at once; the one the player is nearest is the one on the field.
        private static readonly Vector3[] Spots = { new(0f, 0f, 20f), new(0f, 0f, 40f), new(0f, 0f, 60f) };
        private static readonly bool[] NoneGone = { false, false, false };

        [Test]
        public void NearestIndex_PicksTheNearest_ByFlatDistance()
        {
            var spots = new[] { new Vector3(0f, 50f, 20f), new Vector3(0f, 0f, 15f) };   // the first is higher but flat-farther
            Assert.AreEqual(1, BeatCourse.NearestIndex(Vector3.zero, spots, new[] { false, false }, -1, 0f));
        }

        [Test]
        public void NearestIndex_SkipsTheGone_AndIsMinusOneWhenNoneIsLeft()
        {
            Assert.AreEqual(1, BeatCourse.NearestIndex(Vector3.zero, Spots, new[] { true, false, false }, -1, 0f));
            Assert.AreEqual(-1, BeatCourse.NearestIndex(Vector3.zero, Spots, new[] { true, true, true }, -1, 0f));
        }

        [Test]
        public void NearestIndex_KeepsTheCurrentOne_UntilAnotherIsClearlyNearer()
        {
            var spots = new[] { new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, 9.5f) };
            var none = new[] { false, false };
            Assert.AreEqual(0, BeatCourse.NearestIndex(Vector3.zero, spots, none, 0, 1f), "only 0.5 m nearer: no switch");
            Assert.AreEqual(1, BeatCourse.NearestIndex(Vector3.zero, spots, none, 0, 0.25f), "0.5 m nearer is more than 0.25 m");
        }

        [Test]
        public void NearestIndex_LeavesAGoneCurrentOne_NoMatterTheMargin()
        {
            var spots = new[] { new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, 30f) };
            Assert.AreEqual(1, BeatCourse.NearestIndex(Vector3.zero, spots, new[] { true, false }, 0, 100f));
        }

        // A captured animal comes back at its own site once its time is up, but never in front of the player.
        [Test]
        public void CanRespawn_NeedsTheTimeToBeUp()
        {
            var far = new Vector3(0f, 0f, 50f);
            Assert.IsFalse(BeatCourse.CanRespawn(59.9, 60.0, Vector3.zero, far, 12f), "0.1 s early");
            Assert.IsTrue(BeatCourse.CanRespawn(60.0, 60.0, Vector3.zero, far, 12f), "exactly on time");
            Assert.IsTrue(BeatCourse.CanRespawn(200.0, 60.0, Vector3.zero, far, 12f), "late is fine");
        }

        [Test]
        public void CanRespawn_WaitsWhileThePlayerStandsNearTheSite_ByFlatDistance()
        {
            var site = new Vector3(0f, 0f, 10f);
            Assert.IsFalse(BeatCourse.CanRespawn(100.0, 60.0, Vector3.zero, site, 12f), "10 m away is too close");
            Assert.IsTrue(BeatCourse.CanRespawn(100.0, 60.0, Vector3.zero, new Vector3(0f, 0f, 12f), 12f), "12 m is clear enough");
            Assert.IsFalse(BeatCourse.CanRespawn(100.0, 60.0, Vector3.zero, new Vector3(0f, 40f, 5f), 12f), "the height does not count");
        }

        [Test]
        public void SiteIndex_WrapsAroundTheList()
        {
            Assert.AreEqual(0, BeatCourse.SiteIndex(0, 3));
            Assert.AreEqual(2, BeatCourse.SiteIndex(2, 3));
            Assert.AreEqual(0, BeatCourse.SiteIndex(3, 3));
            Assert.AreEqual(1, BeatCourse.SiteIndex(7, 3));
            Assert.Throws<ArgumentException>(() => BeatCourse.SiteIndex(0, 0));
        }

        // Each animal waits at the marker named for its kind (Spawn_Bear holds the bear, Spawn_Deer the spirit deer); an
        // animal with no marker of its kind takes the nearest marker nobody else is named for.
        [Test]
        public void AssignSites_PutsEachAnimalAtTheMarkerNamedForIt()
        {
            var animals = new[] { "rabbit", "boar", "spiritdeer", "wolf", "bear" };
            var sites = new[] { "Bear", "Boar", "Wolf", "Deer", "Forest", "Ore" };   // nearest the start first
            CollectionAssert.AreEqual(new[] { 4, 1, 3, 2, 0 }, BeatCourse.AssignSites(animals, sites));
        }

        [Test]
        public void AssignSites_AnAnimalWithoutAMarkerTakesTheNearestMarkerThatIsNamedForNobody()
        {
            var animals = new[] { "rabbit", "bear" };
            // Bear's marker is taken by the bear; Deer is named for nobody here, so the rabbit stands at the first free one.
            CollectionAssert.AreEqual(new[] { 1, 0 }, BeatCourse.AssignSites(animals, new[] { "Bear", "Deer" }));
            // Two animals without a marker each get their own, in order.
            CollectionAssert.AreEqual(new[] { 0, 1 }, BeatCourse.AssignSites(new[] { "rabbit", "mouse" }, new[] { "Forest", "Ore" }));
        }

        [Test]
        public void AssignSites_WithoutMarkerNames_KeepsTheOldOrder()
        {
            var animals = new[] { "rabbit", "boar", "wolf" };
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, BeatCourse.AssignSites(animals, new[] { "", "", "", "" }));
        }

        [Test]
        public void AssignSites_WithMoreAnimalsThanMarkers_TheLastOnesComeRound()
        {
            var animals = new[] { "boar", "wolf", "bear" };
            CollectionAssert.AreEqual(new[] { 0, 1, 0 }, BeatCourse.AssignSites(animals, new[] { "Boar", "Wolf" }));
        }

        // With a free camera W no longer points at the portal, so the HUD says which way it lies as seen from the camera.
        [TestCase(0f, 10f, "↑")]
        [TestCase(10f, 10f, "↗")]
        [TestCase(10f, 0f, "→")]
        [TestCase(10f, -10f, "↘")]
        [TestCase(0f, -10f, "↓")]
        [TestCase(-10f, -10f, "↙")]
        [TestCase(-10f, 0f, "←")]
        [TestCase(-10f, 10f, "↖")]
        public void Arrow_PointsWhereTheTargetLies_SeenFromTheCamera(float x, float z, string arrow) =>
            Assert.AreEqual(arrow, BeatCourse.Arrow(Vector3.zero, new Vector3(x, 3f, z), Vector3.forward), "camera looking along +Z");

        [Test]
        public void Arrow_TurnsWithTheCamera_AndHasNothingToSayOnTopOfTheTarget()
        {
            // Looking along +X, the right-hand side is -Z, so a target at +Z is on the left.
            Assert.AreEqual("←", BeatCourse.Arrow(Vector3.zero, new Vector3(0f, 0f, 10f), Vector3.right));
            Assert.AreEqual("·", BeatCourse.Arrow(new Vector3(4f, 0f, 4f), new Vector3(4f, 9f, 4f), Vector3.forward));
        }

        [Test]
        public void HasReached_IsFlatDistance()
        {
            Assert.IsTrue(BeatLogic.HasReached(Vector3.zero, new Vector3(2.9f, 50f, 0f), BeatCourse.PortalReachM));
            Assert.IsFalse(BeatLogic.HasReached(Vector3.zero, new Vector3(3.1f, 0f, 0f), BeatCourse.PortalReachM));
            Assert.AreEqual(3f, BeatCourse.PortalReachM);
        }
    }
}
