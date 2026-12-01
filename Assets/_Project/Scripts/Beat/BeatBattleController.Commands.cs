using System;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace BeatCatch.Beat
{
    // Beat commands and the player's attacks: typed keys, the queued command, attack mode and hits on the monster.
    public sealed partial class BeatBattleController
    {
        // Arrow keys typed one per beat. Each key must land on the next beat of the run. A wrong key, or a beat
        // that passes with no key, fails the whole command; a stray off-beat press is just ignored.
        // Once four keys match a pattern the attack is played.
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

        // Melee / ranged mode: one swing or shot every 4 beats (measure beats 0 and 4) until the next command. The clip
        // starts its hit-frame time early, so the blow lands on the beat itself.
        private void TickMode(double now)
        {
            bool melee = mode == CommandKind.Melee;
            if (!(melee || mode == CommandKind.Ranged) || Groggy || ballActive || MonsterHp <= 0) return;
            double lead = melee ? playerHitSec : PlayerShotHitSec;
            if (now < config.OffsetSec + swingBeat * config.BeatSec - lead) return;
            while (now >= config.OffsetSec + swingBeat * config.BeatSec - lead) swingBeat += BeatLogic.CommandLength;
            monster.StartBattle();
            playerBody.Play(melee ? "Attack" : "Shoot");
            attackUntil = now + 0.45;
            pendingDamage = runner.ModeDamage;
        }

        private void OnCommandExecuted(BeatCommand command, int execBeat, string toast)
        {
            // Attack mode swings on the next measure beat 0 or 4, then every 4 beats; every companion starts its own
            // schedule there too (plus its own lag).
            swingBeat = BeatLogic.FirstSwingBeat(execBeat);
            foreach (var u in companions) u.NextSwingBeat = swingBeat;
            if (command.Kind == CommandKind.Defend) playerBody.Flash(new Color(0.3f, 0.8f, 1f), 0.25f);
            ShowToast(toast, clock.Now);
            tutorial.CommandExecuted(command.Kind);
        }

        // Hit frame of the player's attack animation (event "playerHit").
        private void OnPlayerAnimEvent(BeatCharacter from, string key)
        {
            if (from != playerBody || (key != "playerHit" && key != "playerShot") || CurrentPhase != Phase.Play || !Started || Paused) return;
            double now = clock.Now;
            if (MonsterHp <= 0) return;
            bool shot = key == "playerShot";
            if (BeatMonster.DistFlat(playerT.position, monsterT.position) <= (shot ? config.RangedAttackRangeM : config.AttackRangeM))
            {
                if (shot) effects.Tracer(playerT.position + Vector3.up * 1.2f, monsterT.position + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.3f));
                // A shot does not stagger the monster: that is what melee is for.
                ApplyHitOnMonster(now, pendingDamage, playerT.position, byPlayer: true, stagger: !shot);
            }
            else
                ShowToast("빗나감", now);
        }

        // `from` is where the blow came from (the player or a companion); only the player's blows shake the camera.
        private void ApplyHitOnMonster(double now, int damage, Vector3 from, bool byPlayer, bool stagger = true)
        {
            // Every blow (player and companions) is scaled by the current command's perfect keys and by fever, at hit time.
            damage = BeatLogic.ScaledDamage(damage, runner.Combo, runner.ModePerfect);
            MonsterHp = Math.Max(0, MonsterHp - damage);
            monsterHitTaken = now;
            monsterBody.Flash(Color.white, 0.15f);
            effects.HitSprite(monsterT.position);
            if (byPlayer)
            {
                ShakeCamera(now, PlayerHitShakeSec);
                ShowToast("HIT", now);
            }
            if (MonsterHp <= 0)
            {
                EnterGroggy(now);
                return;
            }
            // Only the player blows stagger it: a busy party would otherwise keep it from ever attacking on its beat.
            if (byPlayer && stagger && !monster.Attacking) monster.ApplyHitStun(now + 0.5);
        }
    }
}
