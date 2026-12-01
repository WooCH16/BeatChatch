using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // Hit feel: the player's blow landing shakes the camera for 0.2 s, then it stops.
    public sealed class BeatHitShakeTests
    {
        [Test]
        public void PlayerHitShake_LastsPointTwoSeconds()
        {
            Assert.AreEqual(0.2, BeatBattleController.PlayerHitShakeSec, 1e-9);
        }

        [Test]
        public void Shake_MovesTheCameraUntilItsTimeIsUp()
        {
            var cam = new GameObject("ShakeTestCam").transform;
            try
            {
                var follow = new BeatFollowCamera();
                follow.Shake(10.0, BeatBattleController.PlayerHitShakeSec);
                bool movedInside = false;
                for (int i = 0; i < 20 && !movedInside; i++)   // random offset: one of 20 tries is non-zero
                {
                    cam.position = Vector3.zero;
                    follow.ApplyShake(cam, 10.19);
                    movedInside = cam.position != Vector3.zero;
                }
                cam.position = Vector3.zero;
                follow.ApplyShake(cam, 10.21);
                Assert.IsTrue(movedInside, "shakes inside 0.2 s");
                Assert.AreEqual(Vector3.zero, cam.position, "still after 0.2 s");
            }
            finally { Object.DestroyImmediate(cam.gameObject); }
        }
    }
}
