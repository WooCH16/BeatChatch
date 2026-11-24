using System.Collections.Generic;
using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // 100 BPM: one beat is 0.6 s, so the first command beat (measure beat 4) is at 2.4 s.
    public sealed class BeatCommandRunnerTests
    {
        private BeatCommandRunner runner;
        private readonly List<string> executed = new();
        private int rejected, missed, broken;

        [SetUp]
        public void SetUp()
        {
            runner = new BeatCommandRunner(new BeatTiming(100, 0, 0.25, 0.08));
            executed.Clear();
            rejected = missed = broken = 0;
            runner.CommandExecuted += (c, beat, toast) => executed.Add($"{c.Kind}@{beat}:{toast}");
            runner.KeyRejected += () => rejected++;
            runner.BeatMissed += () => missed++;
            runner.ComboBroken += _ => broken++;
        }

        // Types ←↑→↓ (melee) on the four beats starting at `start`, `late` seconds after each beat.
        private PressResult TypeMelee(double start, double late = 0)
        {
            var r = PressResult.Rejected;
            for (int i = 0; i < 4; i++) r = runner.Press(i, start + i * 0.6 + late);
            return r;
        }

        [Test]
        public void Press_StartOffTheCommandBeat_IsRejected()
        {
            Assert.AreEqual(PressResult.Rejected, runner.Press(0, 0.6));
            Assert.AreEqual("", runner.Buffer);
        }

        // Moving is on WASD now: the old advance pattern ←←↑↑ is no command, so its second key is rejected.
        [Test]
        public void Press_OldAdvancePattern_IsNoCommand()
        {
            runner.Press(0, 2.4);
            Assert.AreEqual(PressResult.Rejected, runner.Press(0, 3.0));
            CollectionAssert.AreEquivalent(new[] { CommandKind.Melee, CommandKind.Ranged, CommandKind.Defend },
                System.Array.ConvertAll(BeatCommand.All, c => c.Kind));
        }

        [Test]
        public void Press_FourKeysOnBeats4To7_CompletesAndExecutesOnBeat7()
        {
            Assert.AreEqual(PressResult.Completed, TypeMelee(2.4, 0.1));
            runner.ExecuteDue(4.19);
            Assert.AreEqual(0, executed.Count);
            runner.ExecuteDue(4.2);
            Assert.AreEqual(1, executed.Count);
            StringAssert.StartsWith("Melee@7:", executed[0]);
            Assert.AreEqual(CommandKind.Melee, runner.Mode);
            Assert.AreEqual(5, runner.ModeDamage);
        }

        [Test]
        public void Press_AllPerfect_ToastSaysPerfectAndComboIsOne()
        {
            TypeMelee(2.4);
            runner.ExecuteDue(4.2);
            Assert.AreEqual("Melee@7:근접 공격 정확!", executed[0]);
            Assert.AreEqual(2, runner.Combo);   // a perfect command counts double (BeatLogic.NextCombo)
        }

        [Test]
        public void Press_WrongPrefix_IsRejectedAndBufferKept()
        {
            runner.Press(0, 2.4);
            Assert.AreEqual(PressResult.Rejected, runner.Press(3, 3.0));
            Assert.AreEqual("Q", runner.Buffer);
            Assert.AreEqual(1, rejected);
        }

        [Test]
        public void Tick_NextBeatPassesWithoutKey_RaisesBeatMissedAndClears()
        {
            runner.Press(0, 2.4);
            runner.Tick(3.0 + 0.26, false);
            Assert.AreEqual(1, missed);
            Assert.AreEqual("", runner.Buffer);
        }

        [Test]
        public void Tick_WhileBlocked_KeepsCombo()
        {
            TypeMelee(2.4, 0.1);
            Assert.AreEqual(1, runner.Combo);
            runner.Tick(20.0, true);
            Assert.AreEqual(1, runner.Combo);
            Assert.AreEqual(0, broken);
        }

        [Test]
        public void Tick_AfterLongGap_ExpiresComboOnce()
        {
            TypeMelee(2.4, 0.1);
            runner.Tick(20.0, false);
            runner.Tick(20.0, false);
            Assert.AreEqual(1, broken);
            Assert.AreEqual(0, runner.Combo);
        }

        [Test]
        public void Reset_ClearsBufferComboModeAndQueue()
        {
            TypeMelee(2.4, 0.1);
            runner.ExecuteDue(4.2);
            TypeMelee(7.2, 0.1);   // next measure's command beat: queued, not run yet
            runner.Press(0, 12.0);
            runner.Reset();
            Assert.AreEqual("", runner.Buffer);
            Assert.AreEqual(0, runner.Combo);
            Assert.IsNull(runner.Mode);
            Assert.IsFalse(runner.HasQueued);
        }
    }
}
