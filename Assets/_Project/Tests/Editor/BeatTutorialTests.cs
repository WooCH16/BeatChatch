using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // First-fight tutorial: one step at a time, each cleared by doing what it asks.
    public sealed class BeatTutorialTests
    {
        private static BeatTutorial AtStep(BeatTutorial.Step step)
        {
            var t = new BeatTutorial(active: true);
            if (step > BeatTutorial.Step.Move) t.Moved(BeatTutorial.MoveToClearM);
            if (step > BeatTutorial.Step.Approach) t.BattleStarted();
            if (step > BeatTutorial.Step.Melee) t.CommandExecuted(CommandKind.Melee);
            if (step > BeatTutorial.Step.Ranged) t.CommandExecuted(CommandKind.Ranged);
            if (step > BeatTutorial.Step.Defend) t.MonsterAttackEnded();
            if (step > BeatTutorial.Step.Groggy) t.BecameGroggy();
            Assert.AreEqual(step, t.Current);
            return t;
        }

        [Test]
        public void Inactive_StartsDone_AndLetsTheMonsterAttack()
        {
            var t = new BeatTutorial(active: false);
            Assert.IsFalse(t.Active);
            Assert.IsTrue(t.MonsterMayAttack);
            Assert.AreEqual("", t.Text);
        }

        [Test]
        public void Move_ClearsOnlyAfterWalkingFarEnough()
        {
            var t = new BeatTutorial(active: true);
            t.Moved(BeatTutorial.MoveToClearM * 0.5f);
            Assert.AreEqual(BeatTutorial.Step.Move, t.Current);
            t.Moved(BeatTutorial.MoveToClearM * 0.5f);
            Assert.AreEqual(BeatTutorial.Step.Approach, t.Current);
        }

        [Test]
        public void Melee_IgnoresOtherCommands()
        {
            var t = AtStep(BeatTutorial.Step.Melee);
            t.CommandExecuted(CommandKind.Defend);
            t.CommandExecuted(CommandKind.Ranged);
            Assert.AreEqual(BeatTutorial.Step.Melee, t.Current);
            t.CommandExecuted(CommandKind.Melee);
            Assert.AreEqual(BeatTutorial.Step.Ranged, t.Current);
        }

        [Test]
        public void MonsterHoldsItsAttacks_UntilTheDefendStep()
        {
            Assert.IsFalse(AtStep(BeatTutorial.Step.Move).MonsterMayAttack);
            Assert.IsFalse(AtStep(BeatTutorial.Step.Approach).MonsterMayAttack);
            Assert.IsFalse(AtStep(BeatTutorial.Step.Melee).MonsterMayAttack);
            Assert.IsFalse(AtStep(BeatTutorial.Step.Ranged).MonsterMayAttack);
            Assert.IsTrue(AtStep(BeatTutorial.Step.Defend).MonsterMayAttack);
            Assert.IsTrue(AtStep(BeatTutorial.Step.Groggy).MonsterMayAttack);
        }

        [Test]
        public void MonsterAttackEnded_BeforeTheDefendStep_DoesNotSkipAhead()
        {
            var t = AtStep(BeatTutorial.Step.Melee);
            t.MonsterAttackEnded();
            Assert.AreEqual(BeatTutorial.Step.Melee, t.Current);
        }

        [Test]
        public void Groggy_FromAnEarlierStep_JumpsToCapture()
        {
            var t = AtStep(BeatTutorial.Step.Melee);
            t.BecameGroggy();
            Assert.AreEqual(BeatTutorial.Step.Capture, t.Current);
        }

        [Test]
        public void BallThrown_FinishesTheTutorial_AndRaisesCompletedOnce()
        {
            var t = AtStep(BeatTutorial.Step.Capture);
            int completed = 0;
            t.Completed += () => completed++;
            t.BallThrown();
            t.Skip();
            Assert.IsFalse(t.Active);
            Assert.AreEqual(1, completed);
        }

        [Test]
        public void Skip_FinishesFromAnyStep_AndRaisesCompleted()
        {
            var t = AtStep(BeatTutorial.Step.Approach);
            int completed = 0;
            t.Completed += () => completed++;
            t.Skip();
            Assert.AreEqual(BeatTutorial.Step.Done, t.Current);
            Assert.AreEqual(1, completed);
            Assert.AreEqual("", t.Text);
        }

        [Test]
        public void Text_ShowsTheArrowsOfTheCommandToType()
        {
            StringAssert.Contains("← ↑ → ↓", AtStep(BeatTutorial.Step.Melee).Text);
            StringAssert.Contains("↑ ↑ → →", AtStep(BeatTutorial.Step.Ranged).Text);
            StringAssert.Contains("→ → ↓ ↓", AtStep(BeatTutorial.Step.Defend).Text);
        }

        [Test]
        public void Text_SaysAClickOpensTheFight_AndTheRabbitFollowsCommands()
        {
            // The run starts with the rabbit as its one companion and five monsters standing in the field.
            var approach = AtStep(BeatTutorial.Step.Approach).Text;
            StringAssert.Contains("가까운 몬스터", approach);
            StringAssert.Contains("사거리", approach);
            StringAssert.Contains("좌클릭", approach);
            StringAssert.Contains("토끼", approach);
            StringAssert.Contains("동료 토끼", AtStep(BeatTutorial.Step.Melee).Text);
            StringAssert.Contains("동료 토끼", AtStep(BeatTutorial.Step.Ranged).Text);
        }

        [Test]
        public void Text_ExplainsHowAMonsterGoesGroggy_AndThrowsTheBallWithE()
        {
            StringAssert.Contains("체력", AtStep(BeatTutorial.Step.Groggy).Text);
            StringAssert.Contains("그로기", AtStep(BeatTutorial.Step.Groggy).Text);
            StringAssert.Contains("E키", AtStep(BeatTutorial.Step.Capture).Text);
        }

        [Test]
        public void ThreeFailedKeys_InACommandStep_AddTheHint_UntilTheStepChanges()
        {
            var t = AtStep(BeatTutorial.Step.Melee);
            t.CommandFailed();
            t.CommandFailed();
            StringAssert.DoesNotContain(BeatTutorial.HintText, t.Text);
            t.CommandFailed();
            StringAssert.Contains(BeatTutorial.HintText, t.Text);
            t.CommandExecuted(CommandKind.Melee);
            StringAssert.DoesNotContain(BeatTutorial.HintText, t.Text);
        }

        [Test]
        public void FailedKeys_OutsideACommandStep_AddNoHint()
        {
            var t = AtStep(BeatTutorial.Step.Move);
            for (int i = 0; i < 5; i++) t.CommandFailed();
            StringAssert.DoesNotContain(BeatTutorial.HintText, t.Text);
        }
    }
}
