using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // The camera is free: it sits behind the player along its own heading, which only the look input (or Face) changes.
    public sealed class BeatFollowCameraTests
    {
        private GameObject go;
        private Transform cam;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("cam", typeof(Camera));
            cam = go.transform;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        [Test]
        public void Face_PutsTheCameraBehindThePlayerLookingThatWay()
        {
            var follow = new BeatFollowCamera();
            follow.Face(new Vector3(0f, 7f, 5f));   // height does not count
            follow.Apply(cam, new Vector3(10f, 0f, 10f), Vector2.zero, 1f);
            Assert.AreEqual(0f, Vector3.Angle(follow.Forward, Vector3.forward), 0.01f);
            Assert.AreEqual(10f, cam.position.x, 1e-3f);
            Assert.AreEqual(10f - 6f, cam.position.z, 1e-3f, "six metres behind");
            Assert.AreEqual(0f, Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), Vector3.forward), 1f, "looks the same way");
        }

        [Test]
        public void TheHeadingStaysPut_UntilTheLookInputTurnsIt()
        {
            var follow = new BeatFollowCamera();
            follow.Face(Vector3.right);
            follow.Apply(cam, Vector3.zero, Vector2.zero, 1f);
            follow.Apply(cam, new Vector3(30f, 0f, -20f), Vector2.zero, 1f);   // the player walked off; nothing else to look at
            Assert.AreEqual(0f, Vector3.Angle(follow.Forward, Vector3.right), 0.01f);

            follow.Apply(cam, Vector3.zero, new Vector2(100f, 0f), 1f);   // 100 px * 0.006 rad
            Assert.AreEqual(0.6f * Mathf.Rad2Deg, Vector3.Angle(follow.Forward, Vector3.right), 0.01f);
        }

        // Once a fight is open the camera just looks at the monster: the mouse no longer turns it sideways.
        [Test]
        public void LockOn_LooksAtTheTarget_AndIgnoresSidewaysLook()
        {
            var follow = new BeatFollowCamera();
            var target = new Vector3(20f, 0f, 20f);
            follow.Apply(cam, Vector3.zero, new Vector2(500f, 0f), 1f, target);
            Assert.AreEqual(0f, Vector3.Angle(follow.Forward, new Vector3(1f, 0f, 1f)), 0.01f);

            follow.Apply(cam, new Vector3(10f, 0f, 0f), new Vector2(-300f, 0f), 1f, target);   // the player moved; still on the monster
            Assert.AreEqual(0f, Vector3.Angle(follow.Forward, target - new Vector3(10f, 0f, 0f)), 0.01f);
        }

        [Test]
        public void LockOn_StillLetsTheLookInputRaiseTheCamera()
        {
            var follow = new BeatFollowCamera();
            follow.Apply(cam, Vector3.zero, new Vector2(0f, -100f), 1f, new Vector3(0f, 0f, 10f));
            Assert.Greater(follow.Height, 3.2f);
        }

        [Test]
        public void AfterTheLockEnds_TheHeadingStaysWhereItWasAndTheMouseTurnsItAgain()
        {
            var follow = new BeatFollowCamera();
            follow.Apply(cam, Vector3.zero, Vector2.zero, 1f, Vector3.right * 10f);
            follow.Apply(cam, Vector3.zero, Vector2.zero, 1f);
            Assert.AreEqual(0f, Vector3.Angle(follow.Forward, Vector3.right), 0.01f);
            follow.Apply(cam, Vector3.zero, new Vector2(100f, 0f), 1f);
            Assert.AreEqual(0.6f * Mathf.Rad2Deg, Vector3.Angle(follow.Forward, Vector3.right), 0.01f);
        }

        [Test]
        public void LookDown_RaisesTheCamera_WithinItsLimits()
        {
            var follow = new BeatFollowCamera();
            follow.Apply(cam, Vector3.zero, new Vector2(0f, -10000f), 1f);
            Assert.AreEqual(8f, follow.Height, 1e-4f);
            follow.Apply(cam, Vector3.zero, new Vector2(0f, 10000f), 1f);
            Assert.AreEqual(0.8f, follow.Height, 1e-4f);
        }
    }
}
