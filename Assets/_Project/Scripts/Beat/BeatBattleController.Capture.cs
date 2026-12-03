using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Groggy, the capture ball, and the end of the run (finish line).
    public sealed partial class BeatBattleController
    {
        // HP at zero: the monster goes down and the player is prompted to throw a capture ball.
        private void EnterGroggy(double now)
        {
            Groggy = true;
            runner.CancelQueued();
            runner.ClearMode();
            monster.CancelAttack();
            monsterBody.Play("Hit");
            ShowToast("그로기!", now);
            tutorial.BecameGroggy();
        }

        private void TryThrowBall(double now)
        {
            if (!Groggy || CurrentPhase != Phase.Play) return;
            if (!capture.TryThrow(now, monsterT.position + Vector3.up * 1.2f, BallReleaseSec)) return;
            tutorial.BallThrown();
            monster.StartBattle();
            monster.CancelAttack();
            playerBody.Play("Attack");
        }

        private void TickBall(double now)
        {
            // The ball appears, and the monster is drawn into it, only when the arm lets go.
            Vector3 hand = playerT.TransformPoint(BallHandOffset);
            if (capture.TryRelease(now, hand))
            {
                ball = effects.CreateBall(0.18f, new Color(0.9f, 0.15f, 0.15f)).transform;
                ball.position = hand;
                monsterBody.ShowRenderers(false);
            }
            if (capture.Tick(now, out var p)) { ball.position = p; return; }
            if (!capture.Landed) return;
            effects.DestroyBall();
            ball = null;
            float chance = BeatCapture.Chance(config.CaptureMin, config.CaptureMax, MonsterHp, MonsterMaxHp);
            if (UnityEngine.Random.value < chance)
            {
                // A capture does not end the run: register it and bring in the next wild monster.
                LastCaptured = CurrentDef;
                BeatPokedex.Register(CurrentDef.Id);
                bool joined = !companionIds.Contains(CurrentDef.Id);
                AddCompanion(roster[Array.FindIndex(roster, s => s.Def == CurrentDef)]);
                ShowToast(joined ? $"포획 성공! {CurrentDef.DisplayName} 동료 합류" : $"포획 성공! {CurrentDef.DisplayName} 도감 등록", now);
                monster.CancelAttack();
                monstersCaptured++;
                gone[currentIndex] = true;   // out of the arena (its object is switched off when the next one is put on the field)
                if (BeatLogic.ShouldStartFinishRun(monstersCaptured, monstersBeforeFinish)) BeginFinishRun(now);
                else NextWildMonster(now);
                return;
            }
            // Still groggy: the monster stays down and the player can throw again after the cooldown.
            monsterBody.ShowRenderers(true);
            capture.Fail(now);
            ShowToast("포획 실패! 다시 던지세요", now);
        }

        // The last capture ends the hunt: no more wild monsters, and the (hidden) monster body stands at the portal.
        private void BeginFinishRun(double now)
        {
            finishRun = true;
            monster.EndBattle();   // the camera and the body were locked on the monster; the walk to the portal is free
            Groggy = false;
            MonsterHp = 0;
            MonsterHpShown = 0; MonsterHpLag = 0;
            runner.ClearMode();
            runner.CancelQueued();
            runner.ClearBuffer();
            ReviveParty();
            monsterBody.ShowRenderers(false);
            monsterT.position = portal;
            ShowToast("포털로 가세요! (왼쪽 위 화살표)", now);
        }

        private void EnterWin(double now)
        {
            CurrentPhase = Phase.Win;
            EndText = "클리어!";
            runner.ClearMode();
            runner.CancelQueued();
            playerBody.SetMoving(false);
            ShowToast("포털 도착!", now);
        }
    }
}
