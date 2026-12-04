using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // Ported from beat-melee/logic.test.js. Expected values are copied unchanged.
    public sealed class BeatLogicTests
    {
        private const double Tol = 1e-9;

        [Test]
        public void Escape_WithNothingOpen_AsksToQuit()
        {
            Assert.AreEqual(EscapeAction.AskQuit, BeatLogic.Escape(quitOpen: false, windowOpen: false, dexOpen: false));
        }

        [Test]
        public void Escape_ClosesWhatIsOpen_BeforeItEverAsksToQuit()
        {
            Assert.AreEqual(EscapeAction.CloseWindow, BeatLogic.Escape(false, windowOpen: true, dexOpen: false));
            Assert.AreEqual(EscapeAction.CloseDex, BeatLogic.Escape(false, false, dexOpen: true));
        }

        [Test]
        public void Escape_OnTheQuitQuestion_CancelsIt()
        {
            Assert.AreEqual(EscapeAction.CancelQuit, BeatLogic.Escape(quitOpen: true, windowOpen: false, dexOpen: false));
            Assert.AreEqual(EscapeAction.CancelQuit, BeatLogic.Escape(true, true, true), "the question is on top of everything");
        }

        // A click opens the fight only on a monster that is still unprovoked, alive and standing, within shooting range.
        [TestCase(false, false, false, 5f, 9f, ExpectedResult = true)]
        [TestCase(false, false, false, 9f, 9f, ExpectedResult = true, TestName = "CanOpenFire_AtExactlyTheRange")]
        [TestCase(false, false, false, 9.1f, 9f, ExpectedResult = false, TestName = "CanOpenFire_JustOutOfRange")]
        [TestCase(true, false, false, 5f, 9f, ExpectedResult = false, TestName = "CanOpenFire_FightAlreadyStarted")]
        [TestCase(false, true, false, 5f, 9f, ExpectedResult = false, TestName = "CanOpenFire_MonsterIsDown_ClickThrowsTheBallInstead")]
        [TestCase(false, false, true, 5f, 9f, ExpectedResult = false, TestName = "CanOpenFire_HuntIsOver_OnlyThePortalIsLeft")]
        public bool CanOpenFire(bool battleStarted, bool groggy, bool finishRun, float distance, float range) =>
            BeatLogic.CanOpenFire(battleStarted, groggy, finishRun, distance, range);

        [Test]
        public void BeatSec_100Bpm_IsPointSixSeconds()
        {
            Assert.That(BeatLogic.BeatSec(100), Is.EqualTo(0.6).Within(Tol));
        }

        [Test]
        public void NearestBeat_0point69_IsBeat1At0point6()
        {
            var b = BeatLogic.NearestBeat(0.69, 100, 0);
            Assert.AreEqual(1, b.Index);
            Assert.That(b.Time, Is.EqualTo(0.6).Within(Tol));
        }

        [Test]
        public void NearestBeat_WithOffset_ShiftsBeatsToPointZeroFive()
        {
            var b = BeatLogic.NearestBeat(0.31, 100, 0.05);
            Assert.AreEqual(0, b.Index);
            Assert.That(b.Time, Is.EqualTo(0.05).Within(Tol));
        }

        private static readonly string[] Patterns = { "QQWW", "EERR", "QWER" };

        [Test]
        public void IsCommandPrefix_PartialTypedKeysStayValid()
        {
            Assert.IsTrue(BeatLogic.IsCommandPrefix("Q", Patterns));
            Assert.IsTrue(BeatLogic.IsCommandPrefix("QQW", Patterns));
            Assert.IsTrue(BeatLogic.IsCommandPrefix("QQWW", Patterns));
        }

        [Test]
        public void IsCommandPrefix_WrongKeyFailsImmediately()
        {
            Assert.IsFalse(BeatLogic.IsCommandPrefix("QQQ", Patterns));
            Assert.IsFalse(BeatLogic.IsCommandPrefix("R", Patterns));
            Assert.IsFalse(BeatLogic.IsCommandPrefix("QQWWW", Patterns));
        }

        // 100 BPM: beats at 0, 0.6, 1.2 ... ; window 0.1 s.
        [Test]
        public void HitsExpectedBeat_WithinWindowOfThatBeat_IsTrue()
        {
            Assert.IsTrue(BeatLogic.HitsExpectedBeat(1.27, 100, 0, 0.1, 2));
            Assert.IsTrue(BeatLogic.HitsExpectedBeat(1.12, 100, 0, 0.1, 2));
        }

        [Test]
        public void HitsExpectedBeat_OffBeatOrOtherBeat_IsFalse()
        {
            Assert.IsFalse(BeatLogic.HitsExpectedBeat(0.9, 100, 0, 0.1, 2));  // between beats
            Assert.IsFalse(BeatLogic.HitsExpectedBeat(1.2, 100, 0, 0.1, 1));  // right on beat 2, not 1
        }

        [Test]
        public void MissedBeat_AfterWindowClosed_IsTrue()
        {
            Assert.IsFalse(BeatLogic.MissedBeat(1.29, 100, 0, 0.1, 2));
            Assert.IsTrue(BeatLogic.MissedBeat(1.31, 100, 0, 0.1, 2));
        }

        // A measure is 8 beats: beats 0-3 are the game's call, 4-7 the player's input turn.
        [Test]
        public void MeasureBeat_WrapsEightBeats_AlsoForNegativeIndexes()
        {
            Assert.AreEqual(0, BeatLogic.MeasureBeat(0));
            Assert.AreEqual(3, BeatLogic.MeasureBeat(11));
            Assert.AreEqual(7, BeatLogic.MeasureBeat(-1));   // lead-in before beat 0
            Assert.AreEqual(0, BeatLogic.MeasureBeat(-8));
        }

        // The beat grid on screen: which beat of the measure is lit (the one nearest the clock) and how strongly it is
        // struck: 1 on the beat itself, 0 half a beat away. 120 BPM = 0.5 s per beat, offset 0.1 s.
        [Test]
        public void CellAt_OnTheBeat_IsThatBeatOfTheMeasure_AtFullStrength()
        {
            int cell = BeatLogic.CellAt(0.1 + 4 * 0.5, 120, 0.1, out float pulse);
            Assert.AreEqual(4, cell);
            Assert.AreEqual(1f, pulse, 1e-4f);
            Assert.AreEqual(3, BeatLogic.CellAt(0.1 + 11 * 0.5, 120, 0.1, out _), "beat 11 is beat 3 of the next measure");
        }

        [Test]
        public void CellAt_FadesWithTheDistanceFromTheBeat_AndMovesOnAtTheMidpoint()
        {
            int cell = BeatLogic.CellAt(0.1 + 4 * 0.5 + 0.1, 120, 0.1, out float pulse);   // 0.1 s late of 0.25 s
            Assert.AreEqual(4, cell);
            Assert.AreEqual(0.6f, pulse, 1e-4f);
            Assert.AreEqual(4, BeatLogic.CellAt(0.1 + 4 * 0.5 - 0.24, 120, 0.1, out float early), "still beat 4, a little early");
            Assert.AreEqual(0.04f, early, 1e-3f);
            Assert.AreEqual(5, BeatLogic.CellAt(0.1 + 4 * 0.5 + 0.26, 120, 0.1, out _), "past the midpoint it is beat 5");
        }

        [Test]
        public void CellAt_WorksInTheLeadIn_BeforeBeatZero()
        {
            Assert.AreEqual(7, BeatLogic.CellAt(0.1 - 0.5, 120, 0.1, out float pulse));   // beat -1
            Assert.AreEqual(1f, pulse, 1e-4f);
        }

        [Test]
        public void IsCallBeat_FirstFourBeatsOfTheMeasureOnly()
        {
            Assert.IsTrue(BeatLogic.IsCallBeat(8));
            Assert.IsTrue(BeatLogic.IsCallBeat(11));
            Assert.IsFalse(BeatLogic.IsCallBeat(12));
            Assert.IsFalse(BeatLogic.IsCallBeat(-1));
        }

        [Test]
        public void NextMeasureStart_IsTheFollowingMeasuresFirstBeat()
        {
            Assert.AreEqual(8, BeatLogic.NextMeasureStart(0));
            Assert.AreEqual(8, BeatLogic.NextMeasureStart(7));
            Assert.AreEqual(16, BeatLogic.NextMeasureStart(8));
            Assert.AreEqual(0, BeatLogic.NextMeasureStart(-1));
        }

        // Monster attacks: the telegraph starts with the game's first call drum (beat 0) of every other measure and
        // lands on the next measure's beat 0, so a defend typed in the same measure's input turn is up in time.
        [Test]
        public void CanStartMonsterAttack_OnlyTheFirstCallBeatOfEvenMeasures()
        {
            Assert.IsTrue(BeatLogic.CanStartMonsterAttack(0));    // measure 0, beat 0
            Assert.IsFalse(BeatLogic.CanStartMonsterAttack(6));
            Assert.IsFalse(BeatLogic.CanStartMonsterAttack(8));   // measure 1 is a rest measure
            Assert.IsTrue(BeatLogic.CanStartMonsterAttack(16));   // measure 2
            Assert.IsTrue(BeatLogic.CanStartMonsterAttack(-16));  // measure -2, still even
            Assert.IsFalse(BeatLogic.CanStartMonsterAttack(-8));  // measure -1
        }

        [Test]
        public void MonsterHitBeat_IsTheNextMeasuresFirstBeat_AfterTheInputTurnsLastKey()
        {
            Assert.AreEqual(8, BeatLogic.MonsterHitBeat(0));
            Assert.AreEqual(0, BeatLogic.MeasureBeat(BeatLogic.MonsterHitBeat(0)));
            // A defend finished on the 4th key (beat 7) is up before the hit.
            Assert.Less(BeatLogic.CommandLength * 2 - 1, BeatLogic.MonsterHitBeat(0));
        }

        // The run: after enough monsters are captured the party walks to the portal.
        [Test]
        public void ShouldStartFinishRun_OnceTheRequiredMonstersAreCaptured()
        {
            Assert.IsFalse(BeatLogic.ShouldStartFinishRun(0, 2));
            Assert.IsFalse(BeatLogic.ShouldStartFinishRun(1, 2));
            Assert.IsTrue(BeatLogic.ShouldStartFinishRun(2, 2));
            Assert.IsTrue(BeatLogic.ShouldStartFinishRun(3, 2));
        }

        // A companion swings on its own schedule: the first scheduled beat strictly after the current one.
        [Test]
        public void NextScheduledBeat_BeforeTheFirstSwing_IsTheFirstSwing()
        {
            Assert.AreEqual(20, BeatLogic.NextScheduledBeat(18, 20, 4));
        }

        [Test]
        public void NextScheduledBeat_AfterASwing_IsTheNextSlotOfItsInterval()
        {
            Assert.AreEqual(24, BeatLogic.NextScheduledBeat(20, 20, 4));   // just swung on 20
            Assert.AreEqual(24, BeatLogic.NextScheduledBeat(23, 20, 4));
            Assert.AreEqual(22, BeatLogic.NextScheduledBeat(20, 20, 2));   // a fast unit swings every 2 beats
        }

        [Test]
        public void NextScheduledBeat_AfterALongGap_SkipsMissedSlotsWithoutDoubleSwinging()
        {
            Assert.AreEqual(36, BeatLogic.NextScheduledBeat(33, 20, 4));
        }

        // Two-tier judgement: inside the perfect window a key is "정확", otherwise (still inside the beat window) "보통".
        [Test]
        public void IsPerfect_InsideThePerfectWindowOnly()
        {
            Assert.IsTrue(BeatLogic.IsPerfect(6.05, 6.0, 0.08));
            Assert.IsTrue(BeatLogic.IsPerfect(5.93, 6.0, 0.08));
            Assert.IsFalse(BeatLogic.IsPerfect(6.10, 6.0, 0.08));
            Assert.IsFalse(BeatLogic.IsPerfect(5.80, 6.0, 0.08));
        }

        [Test]
        public void NextCombo_AddsOne_OrTwoWhenAllFourKeysArePerfect()
        {
            Assert.AreEqual(1, BeatLogic.NextCombo(0, 0));
            Assert.AreEqual(4, BeatLogic.NextCombo(3, 3));
            Assert.AreEqual(5, BeatLogic.NextCombo(3, 4));
        }

        [Test]
        public void IsFever_FromSixCombo()
        {
            Assert.IsFalse(BeatLogic.IsFever(5));
            Assert.IsTrue(BeatLogic.IsFever(6));
            Assert.IsTrue(BeatLogic.IsFever(20));
        }

        // A command finished in measure M keeps the combo through the next input turn (measure M+1, beats 4-7);
        // if that turn ends with no command, the combo breaks when measure M+2 begins.
        [Test]
        public void ComboExpiresAtBeat_IsTheStartOfTheMeasureAfterNext()
        {
            Assert.AreEqual(16, BeatLogic.ComboExpiresAtBeat(0));
            Assert.AreEqual(40, BeatLogic.ComboExpiresAtBeat(3));
            // The 4th key of the next input turn (beat 15) still lands before it.
            Assert.Less(BeatLogic.MeasureBeats + 7, BeatLogic.ComboExpiresAtBeat(0));
        }

        [Test]
        public void ScaledDamage_PerfectKeysAndFeverRaiseTheBaseDamage()
        {
            Assert.AreEqual(5, BeatLogic.ScaledDamage(5, 0, 0));    // plain command
            Assert.AreEqual(7, BeatLogic.ScaledDamage(5, 0, 4));    // all four keys perfect: x1.4
            Assert.AreEqual(6, BeatLogic.ScaledDamage(5, 0, 1));    // 5.5 rounds up
            Assert.AreEqual(10, BeatLogic.ScaledDamage(5, 6, 0));   // fever: x2
            Assert.AreEqual(14, BeatLogic.ScaledDamage(5, 6, 4));   // fever and perfect
            Assert.AreEqual(3, BeatLogic.ScaledDamage(3, 0, 1));    // 3.3 stays 3
            Assert.AreEqual(4, BeatLogic.ScaledDamage(3, 0, 4));    // 4.2
            Assert.AreEqual(0, BeatLogic.ScaledDamage(0, 6, 4));    // no damage stays none
        }

        [Test]
        public void KeyNoteHz_RisesLeftToDown_AndStaysInTheMusicsAMinorPentatonic()
        {
            int[] pentatonic = { 9, 0, 2, 4, 7 };   // A C D E G as pitch classes
            for (int i = 0; i < BeatLogic.CommandLength; i++)
            {
                float hz = BeatMusic.KeyNoteHz(i);
                if (i > 0) Assert.Greater(hz, BeatMusic.KeyNoteHz(i - 1));
                int midi = UnityEngine.Mathf.RoundToInt(69f + 12f * UnityEngine.Mathf.Log(hz / 440f, 2f));
                CollectionAssert.Contains(pentatonic, ((midi % 12) + 12) % 12, $"key {i} at {hz} Hz");
            }
        }
    }
}
