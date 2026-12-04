using BeatCatch.Beat;
using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests.Editor
{
    // With no companion left standing the monster goes for the player: it walks toward them once they are further than
    // its attack range, stops when it is close enough, and only attacks (on the usual attack timing) once it has stopped.
    public sealed class BeatMonsterChaseTests
    {
        private readonly System.Collections.Generic.List<Object> made = new();
        private BeatGameConfig cfg;

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) if (o) Object.DestroyImmediate(o);
            made.Clear();
        }

        // A monster at the origin with the battle started; `chases` is whether no companion stands.
        private BeatMonster Monster(bool chases)
        {
            cfg = ScriptableObject.CreateInstance<BeatGameConfig>();
            var def = ScriptableObject.CreateInstance<BeatMonsterDef>();
            var bodyGo = new GameObject("body", typeof(Animator));
            var fxGo = new GameObject("fx");
            var monsterGo = new GameObject("monster");
            made.AddRange(new Object[] { cfg, def, bodyGo, fxGo, monsterGo });
            var monster = monsterGo.AddComponent<BeatMonster>();
            monster.Init(cfg, def, bodyGo.AddComponent<BeatCharacter>(), fxGo.AddComponent<BeatEffects>());
            monster.StartBattle();
            monster.ChasesPlayer = chases;
            return monster;
        }

        // Ticks every 20 ms from `from` for `sec` seconds with the player standing at `player`; returns the end time.
        private static double Run(BeatMonster m, Vector3 player, double from, double sec)
        {
            double t = from;
            for (; t <= from + sec; t += 0.02) m.Tick(t, player, player);
            return t;
        }

        [Test]
        public void WithNoCompanionStanding_ItWalksTowardAPlayerWhoIsFar_AtItsOwnSpeed()
        {
            var m = Monster(true);
            Run(m, new Vector3(10f, 0f, 0f), 0.0, 1.0);
            Assert.AreEqual(cfg.MonsterChaseSpeedMps, m.transform.position.x, 0.2f, "about one second of walking");
            Assert.AreEqual(0f, m.transform.position.z, 1e-3f);
            Assert.Greater(Vector3.Dot(m.transform.forward, Vector3.right), 0.99f, "it faces the player as it walks");
            Assert.IsFalse(m.Attacking, "it does not attack while it walks");
        }

        [Test]
        public void ItStopsOnceCloseEnough_WithoutOvershooting_AndStaysThereEvenIfThePlayerDriftsAway()
        {
            var m = Monster(true);
            var player = new Vector3(10f, 0f, 0f);
            double t = Run(m, player, 0.0, 4.0);
            float stopX = player.x - cfg.MonsterChaseStopM;
            Assert.AreEqual(stopX, m.transform.position.x, 1e-3f, "it stops at the stop distance");

            // Further than the stop distance but still inside its attack range: it does not start walking again.
            player = new Vector3(stopX + 4.2f, 0f, 0f);
            Run(m, player, t, 1.0);
            Assert.AreEqual(stopX, m.transform.position.x, 1e-3f);
        }

        [Test]
        public void AfterStopping_ItAttacksOnTheAttackTiming()
        {
            var m = Monster(true);
            var player = new Vector3(10f, 0f, 0f);
            Vector3 whereItAttacked = default;
            bool attacked = false;
            for (double t = 0; t < 20.0 && !attacked; t += 0.02)
            {
                m.Tick(t, player, player);
                if (m.Attacking) { attacked = true; whereItAttacked = m.transform.position; }
            }
            Assert.IsTrue(attacked, "it attacks again once it has stopped");
            Assert.AreEqual(player.x - cfg.MonsterChaseStopM, whereItAttacked.x, 1e-3f, "from where it stopped, not mid-walk");
        }

        [Test]
        public void ThePlayerWithinItsAttackRange_IsNotChased()
        {
            var m = Monster(true);
            Run(m, new Vector3(4.0f, 0f, 0f), 0.0, 0.5);
            Assert.AreEqual(0f, m.transform.position.x, 1e-3f);
        }

        // Plays the controller's part: the walk is undone (something is in the way) and the monster is told so.
        private static bool TickBlocked(BeatMonster m, double t, Vector3 player)
        {
            Vector3 before = m.transform.position;
            m.Tick(t, player, player);
            bool walked = m.Chasing;
            if (walked)
            {
                float intended = (m.transform.position - before).magnitude;
                m.transform.position = before;
                m.NoteChaseStep(intended, 0f);
            }
            return walked;
        }

        [Test]
        public void EndBattle_TakesTheFightOff_SoNothingIsLockedOnAnymore()
        {
            var m = Monster(true);
            Assert.IsTrue(m.BattleStarted);
            m.EndBattle();
            Assert.IsFalse(m.BattleStarted, "after the last capture the camera is the player's again");
            Run(m, new Vector3(10f, 0f, 0f), 0.0, 1.0);
            Assert.AreEqual(0f, m.transform.position.x, 1e-3f, "and a monster that is out of the fight does nothing");
        }

        [Test]
        public void IsBlocked_WhenItMovedLessThanAQuarterOfTheStepItMeant()
        {
            Assert.IsTrue(BeatMonster.IsBlocked(0.06f, 0f));
            Assert.IsTrue(BeatMonster.IsBlocked(0.06f, 0.014f));
            Assert.IsFalse(BeatMonster.IsBlocked(0.06f, 0.03f), "sliding along a wall still gets somewhere");
            Assert.IsFalse(BeatMonster.IsBlocked(0f, 0f), "no step meant, nothing blocked");
        }

        [Test]
        public void WalkingIntoSomethingForASecond_ItGivesUpWalkingAndAttacksFromWhereItStands()
        {
            var m = Monster(true);
            var player = new Vector3(10f, 0f, 0f);
            bool attacked = false;
            double walkedUntil = 0;
            for (double t = 0; t < 20.0 && !attacked; t += 0.02)
            {
                if (TickBlocked(m, t, player)) walkedUntil = t;
                attacked = m.Attacking;
            }
            Assert.IsTrue(attacked, "it does not walk against the obstacle for ever");
            Assert.AreEqual(BeatMonster.ChaseGiveUpSec, walkedUntil, 0.1, "it walked for about the give-up time");
            Assert.AreEqual(0f, m.transform.position.x, 1e-3f, "it never got anywhere");
        }

        [Test]
        public void WalkingThatGetsSomewhere_IsNotGivenUp()
        {
            var m = Monster(true);
            var player = new Vector3(10f, 0f, 0f);
            for (double t = 0; t < 1.5; t += 0.02)
            {
                Vector3 before = m.transform.position;
                m.Tick(t, player, player);
                if (m.Chasing) m.NoteChaseStep((m.transform.position - before).magnitude, (m.transform.position - before).magnitude * 0.5f);
            }
            Assert.IsTrue(m.Chasing, "half the step is still progress");
            Assert.Greater(m.transform.position.x, 3f);
        }

        [Test]
        public void AfterGivingUp_ItWalksAgainOnceThePlayerHasMovedOffToANewSpot()
        {
            var m = Monster(true);
            var player = new Vector3(10f, 0f, 0f);
            double t = 0;
            for (; t < 1.2; t += 0.02) TickBlocked(m, t, player);
            Assert.IsFalse(m.Chasing, "it gave up");
            player = new Vector3(14f, 0f, 0f);   // 4 m further: a new situation
            m.Tick(t, player, player);
            Assert.IsTrue(m.Chasing, "it tries walking again");
        }

        [Test]
        public void WhileACompanionStands_ItHoldsItsGround()
        {
            var m = Monster(false);
            Run(m, new Vector3(10f, 0f, 0f), 0.0, 3.0);
            Assert.AreEqual(0f, m.transform.position.x, 1e-3f);
        }

        [Test]
        public void WhileAttacksAreHeld_ItHoldsItsGround()
        {
            var m = Monster(true);
            m.AttacksHeld = true;
            Run(m, new Vector3(10f, 0f, 0f), 0.0, 3.0);
            Assert.AreEqual(0f, m.transform.position.x, 1e-3f);
        }
    }
}
