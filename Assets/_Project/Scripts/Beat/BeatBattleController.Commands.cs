using System;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace BeatCatch.Beat
{
    // Beat commands and the player's attacks: typed keys, the queued command, attack mode and hits on the monster.
    public sealed partial class BeatBattleController
    {
        // Arrow keys typed one per beat. Each key must land on the next beat of the run. A beat that passes with no
        // key clears the typed keys; a wrong key or a stray off-beat press is just ignored (BeatCommandRunner.Press).
        // Once four keys match a pattern the command runs on the beat of the 4th key.
        private void HandleCommandKeys(int key, double keyInputTime, double now)
        {
            // Input is ignored while the monster is down or the ball flies, so the combo waits instead of breaking.
            bool blocked = Groggy || ballActive;
            runner.Tick(now, blocked);
            if (blocked) return;
            if (key < 0) return;
            // Judge at the moment the key went down, not at this frame's start: a slow frame would otherwise push it off the beat.
            double pressAge = Math.Clamp(InputState.currentTime - keyInputTime, 0.0, 0.1);
            runner.Press(key, now - pressAge);
        }

        // Every accepted key makes the party pop a little, on the beat; in fever they jump much bigger.
        private void PulseParty()
        {
            float amount = Fever ? 0.35f : 0.18f;
            playerBody.Pulse(amount);
            foreach (var u in companions) if (!u.Down) u.Body.Pulse(amount);
        }

        // Fires the queued command on its response beat (time-based, so pause and clock restarts stay correct).
        private void TickQueuedCommand(double now)
        {
            if (!runner.HasQueued) return;
            if (Groggy || CurrentPhase != Phase.Play) { runner.CancelQueued(); return; }
            runner.ExecuteDue(now);
        }

        // The player shoots by itself every 4 beats (measure beats 0 and 4) while the monster is in range, except while
        // guarding. The clip starts its shot-frame time early, so the shot leaves on the beat itself.
        private void TickAutoShot(double now)
        {
            // The schedule runs every frame, so becoming able to shoot between beats waits for the next slot.
            if (!BeatLogic.SwingDue(now, ref swingBeat, config.BeatSec, config.OffsetSec, PlayerShotHitSec)) return;
            // Before the fight is opened (by a click, TryOpenFire) the player does not shoot.
            if (!monster.BattleStarted) return;
            if (!BeatLogic.PlayerShoots(mode) || Groggy || ballActive || MonsterHp <= 0) return;
            if (MonsterDistance > config.RangedAttackRangeM) return;
            Shoot(now);
        }

        // A click on a monster that has not noticed the player yet: one shot, and the fight begins. Too far away, it only
        // says so.
        private void TryOpenFire(double now)
        {
            if (monster.BattleStarted || Groggy || finishRun) return;   // the fight is on, the monster is down (E throws) or the hunt is over
            if (!BeatLogic.CanOpenFire(monster.BattleStarted, Groggy, finishRun, MonsterDistance, config.RangedAttackRangeM))
            {
                ShowToast("더 가까이 가세요", now);
                return;
            }
            monster.StartBattle();
            Shoot(now);
        }

        private void Shoot(double now)
        {
            playerBody.Play("Shoot");
            shotPending = true;
            attackUntil = now + PlayerShotHitSec + 0.15;   // a hit reaction must not cut the draw before the release
        }

        private void OnCommandExecuted(BeatCommand command, int execBeat, string toast)
        {
            // The animals attack from the next measure beat 0 or 4, each then on its own schedule (plus its own lag).
            int first = BeatLogic.FirstSwingBeat(execBeat);
            foreach (var u in companions) u.NextSwingBeat = first;
            if (command.Kind == CommandKind.Defend) playerBody.Flash(new Color(0.3f, 0.8f, 1f), 0.25f);
            ShowToast(toast, clock.Now);
            tutorial.CommandExecuted(command.Kind);
        }

        // Shot frame of the player's shooting animation (event "playerShot").
        private void OnPlayerAnimEvent(BeatCharacter from, string key)
        {
            if (from != playerBody || key != "playerShot" || CurrentPhase != Phase.Play || !Started || Paused) return;
            if (!shotPending) return;
            shotPending = false;
            double now = clock.Now;
            if (MonsterHp <= 0) return;
            if (MonsterDistance <= config.RangedAttackRangeM)
            {
                effects.Tracer(playerT.position + Vector3.up * 1.4f, monsterT.position + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.3f));
                ApplyHitOnMonster(now, BeatLogic.PlayerShotDamage, playerT.position, byPlayer: true);
            }
            else
                ShowToast("빗나감", now);
        }

        // Only the player's blows shake the camera. Nothing staggers the monster: shots and companion blows never did.
        private void ApplyHitOnMonster(double now, int damage, Vector3 from, bool byPlayer)
        {
            // Every blow (player and companions) is scaled by the current command's perfect keys and by fever, at hit time.
            damage = BeatLogic.ScaledDamage(damage, runner.Combo, runner.ModePerfect);
            MonsterHp = Math.Max(0, MonsterHp - damage);
            monsterHitTaken = now;
            monsterBody.Flinch(monsterT.position - from, HitFlinchM);
            effects.HitSprite(monsterT.position);
            if (byPlayer)
            {
                ShakeCamera(now, PlayerHitShakeSec);
                ShowToast("HIT", now);
            }
            if (MonsterHp <= 0) EnterGroggy(now);
        }
    }
}
