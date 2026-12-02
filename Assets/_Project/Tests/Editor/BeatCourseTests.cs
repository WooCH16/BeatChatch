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

        [Test]
        public void SiteIndex_WrapsAroundTheList()
        {
            Assert.AreEqual(0, BeatCourse.SiteIndex(0, 3));
            Assert.AreEqual(2, BeatCourse.SiteIndex(2, 3));
            Assert.AreEqual(0, BeatCourse.SiteIndex(3, 3));
            Assert.AreEqual(1, BeatCourse.SiteIndex(7, 3));
            Assert.Throws<ArgumentException>(() => BeatCourse.SiteIndex(0, 0));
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
