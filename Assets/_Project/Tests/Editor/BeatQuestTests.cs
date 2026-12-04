using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // The base camp quest (collect different species, report, portal opens) and the portal opening's timetable.
    public sealed class BeatQuestTests
    {
        [Test]
        public void ANewQuest_IsNotGivenYet_AndNothingIsDone()
        {
            var q = new BeatQuest(5);
            Assert.AreEqual(QuestStage.NotGiven, q.Stage);
            Assert.AreEqual(0, q.Captured);
            Assert.IsFalse(q.CanReport);
            Assert.IsFalse(q.PortalOpen);
        }

        [Test]
        public void Capturing_BeforeTheQuestIsAccepted_DoesNotMoveItOn()
        {
            var q = new BeatQuest(2);
            q.SetCaptured(2);
            Assert.AreEqual(QuestStage.NotGiven, q.Stage);
            q.Accept();
            Assert.AreEqual(QuestStage.Collecting, q.Stage);
        }

        [Test]
        public void TheLastSpecies_MakesItReadyToReport()
        {
            var q = new BeatQuest(3);
            q.Accept();
            q.SetCaptured(2);
            Assert.AreEqual(QuestStage.Collecting, q.Stage);
            q.SetCaptured(3);
            Assert.AreEqual(QuestStage.ReadyToReport, q.Stage);
            Assert.IsTrue(q.CanReport);
            Assert.IsFalse(q.PortalOpen, "the portal waits for the report");
        }

        [Test]
        public void Captured_NeverGoesBelowZeroOrPastWhatIsRequired()
        {
            var q = new BeatQuest(5);
            q.Accept();
            q.SetCaptured(9);
            Assert.AreEqual(5, q.Captured);
            q.SetCaptured(-1);
            Assert.AreEqual(0, q.Captured);
        }

        [Test]
        public void Report_OpensThePortal_OnlyFromReadyToReport()
        {
            var q = new BeatQuest(1);
            q.Report();
            Assert.AreEqual(QuestStage.NotGiven, q.Stage);
            q.Accept();
            q.Report();
            Assert.AreEqual(QuestStage.Collecting, q.Stage, "nothing to report yet");
            q.SetCaptured(1);
            q.Report();
            Assert.AreEqual(QuestStage.PortalOpen, q.Stage);
            Assert.IsTrue(q.PortalOpen);
            Assert.IsFalse(q.CanReport, "it is reported once");
        }

        [Test]
        public void Reset_GoesBackToTheStart()
        {
            var q = new BeatQuest(1);
            q.Accept(); q.SetCaptured(1); q.Report();
            q.Reset();
            Assert.AreEqual(QuestStage.NotGiven, q.Stage);
            Assert.AreEqual(0, q.Captured);
        }

        [Test]
        public void Objectives_TickOffOneByOne_AsTheQuestMovesOn()
        {
            var q = new BeatQuest(5);
            Assert.AreEqual(3, q.ObjectiveCount);
            q.Accept();
            q.SetCaptured(2);
            StringAssert.Contains("2/5", q.ObjectiveText(0));
            Assert.IsFalse(q.ObjectiveDone(0));
            q.SetCaptured(5);
            Assert.IsTrue(q.ObjectiveDone(0));
            Assert.IsFalse(q.ObjectiveDone(1), "not reported yet");
            q.Report();
            Assert.IsTrue(q.ObjectiveDone(1));
            Assert.IsFalse(q.ObjectiveDone(2), "walking into the portal ends the run, so it is never ticked");
        }

        // ---------- the portal opening ----------

        [Test]
        public void OpeningCamera_GoesInEasesOutAndComesBack()
        {
            Assert.AreEqual(0f, BeatPortalOpening.CameraWeight(0f), 1e-4f);
            float mid = BeatPortalOpening.CameraWeight(BeatPortalOpening.CameraMoveSec / 2f);
            Assert.AreEqual(0.5f, mid, 1e-3f, "smooth step is half way half way through");
            Assert.AreEqual(1f, BeatPortalOpening.CameraWeight(BeatPortalOpening.CameraMoveSec + 0.1f), 1e-4f);
            Assert.AreEqual(1f, BeatPortalOpening.CameraWeight(BeatPortalOpening.TotalSec - BeatPortalOpening.CameraMoveSec - 0.1f), 1e-4f);
            Assert.Less(BeatPortalOpening.CameraWeight(BeatPortalOpening.TotalSec - 0.2f), 0.2f);
            Assert.AreEqual(0f, BeatPortalOpening.CameraWeight(BeatPortalOpening.TotalSec), 1e-4f);
            Assert.AreEqual(0f, BeatPortalOpening.CameraWeight(BeatPortalOpening.TotalSec + 5f), 1e-4f);
        }

        [Test]
        public void PortalGlow_StaysOffUntilTheCameraIsThere_ThenRisesAndStays()
        {
            Assert.AreEqual(0f, BeatPortalOpening.Glow(0f), 1e-4f);
            Assert.AreEqual(0f, BeatPortalOpening.Glow(BeatPortalOpening.CameraMoveSec - 0.01f), 1e-4f);
            float half = BeatPortalOpening.Glow(BeatPortalOpening.CameraMoveSec + BeatPortalOpening.GlowRiseSec / 2f);
            Assert.AreEqual(0.5f, half, 1e-3f);
            Assert.AreEqual(1f, BeatPortalOpening.Glow(BeatPortalOpening.CameraMoveSec + BeatPortalOpening.GlowRiseSec), 1e-4f);
            Assert.AreEqual(1f, BeatPortalOpening.Glow(BeatPortalOpening.TotalSec + 5f), 1e-4f, "it stays lit once open");
        }

        [Test]
        public void PortalGlow_IsFullyLit_BeforeTheCameraStartsBackAndTheOpeningEnds()
        {
            float cameraStartsBack = BeatPortalOpening.TotalSec - BeatPortalOpening.CameraMoveSec;
            Assert.AreEqual(1f, BeatPortalOpening.Glow(cameraStartsBack), 1e-4f, "the player sees it fully lit before the camera leaves");
        }
    }
}
