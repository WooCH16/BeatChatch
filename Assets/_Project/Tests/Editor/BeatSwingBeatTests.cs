using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // Attack mode swings on measure beats 0 and 4: the first such beat from the one the command runs on (beat 7).
    public sealed class BeatSwingBeatTests
    {
        [Test]
        public void FirstSwingBeat_CommandOnBeat7_SwingsOnTheNextMeasuresFirstBeat()
        {
            Assert.AreEqual(8, BeatLogic.FirstSwingBeat(7));
            Assert.AreEqual(16, BeatLogic.FirstSwingBeat(15));
        }

        [Test]
        public void FirstSwingBeat_AlreadyOnBeat0Or4_SwingsThere()
        {
            Assert.AreEqual(16, BeatLogic.FirstSwingBeat(16));
            Assert.AreEqual(20, BeatLogic.FirstSwingBeat(20));
            Assert.AreEqual(20, BeatLogic.FirstSwingBeat(17));
        }

        [Test]
        public void FirstSwingBeat_LeadIn_NegativeBeats()
        {
            Assert.AreEqual(0, BeatLogic.FirstSwingBeat(-1));
            Assert.AreEqual(-4, BeatLogic.FirstSwingBeat(-5));
        }
    }
}
